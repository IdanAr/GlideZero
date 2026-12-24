using GlideZero.Game.Art;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// The chosen rider on the chosen board, turning on a stand far above the world, drawn
    /// into a picture for the loadout screen. With a trick set, the trick again and again.
    /// </summary>
    public sealed class RiderPreview : MonoBehaviour
    {
        const float TurnDegrees = 28f;
        const float FrontDegrees = 150f;
        const float TrickSeconds = 1.1f;
        const float RestSeconds = 0.7f;
        const float JumpHeight = 0.7f;
        // The stage on the screen has this shape.
        const int Width = 1080;
        const int Height = 1560;
        static readonly Vector3 Place = new Vector3(0f, 900f, 0f);

        ArtLibrary _art;
        TrickCatalog _tricks;
        Light _sun;
        Transform _turntable;
        Camera _camera;
        float _trickClock;
        int _trick = -1;

        internal RenderTexture Picture { get; private set; }
        internal RiderModel Model { get; private set; }
        internal (string board, int outfit, int colours) Wearing { get; private set; }
        /// <summary>Whose outfits: the street track has riders of its own.</summary>
        internal RidingRules Rules { get; private set; }

        /// <summary>The trick to show, or -1 to stand there.</summary>
        internal int Trick
        {
            get => _trick;
            set
            {
                if (value != _trick) _trickClock = 0f;
                _trick = value;
            }
        }

        /// <summary>Faces the player and cheers, for the winner of a race.</summary>
        internal bool Cheering { get; set; }

        /// <summary>Inactive: activate it while its screen is up.</summary>
        internal static RiderPreview Create(Transform parent, ArtLibrary art, TrickCatalog tricks, Light sun)
        {
            var holder = new GameObject("RiderPreview");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            holder.transform.position = Place;
            var preview = holder.AddComponent<RiderPreview>();
            preview.Build(art, tricks, sun);
            return preview;
        }

        void Build(ArtLibrary art, TrickCatalog tricks, Light sun)
        {
            _art = art;
            _tricks = tricks;
            _sun = sun;
            var assets = gameObject.AddComponent<GeneratedAssets>();
            Picture = assets.Own(new RenderTexture(Width, Height, 24) { name = "RiderPreview", antiAliasing = 4 });

            var camera = _camera = new GameObject("PreviewCamera").AddComponent<Camera>();
            camera.transform.SetParent(transform, false);
            camera.transform.localPosition = new Vector3(0f, 2.2f, -7f);
            camera.transform.LookAt(Place + new Vector3(0f, 1.05f, 0f));
            camera.fieldOfView = 28f;
            camera.farClipPlane = 30f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            // The tests run without a graphics card, where no picture can be made.
            camera.enabled = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (camera.enabled) camera.targetTexture = Picture;

            AddDisc(assets, "Stand", "#FFC21F", 1f, 0f, 0.14f);
            AddDisc(assets, "StandEdge", "#FF5FA8", 1.14f, -0.14f, 0.2f);

            _turntable = new GameObject("Turntable").transform;
            _turntable.SetParent(transform, false);
            _turntable.localRotation = Quaternion.Euler(0f, FrontDegrees, 0f);
        }

        /// <summary>Unity's own cylinder has 20 sides, which show this close.</summary>
        void AddDisc(GeneratedAssets assets, string discName, string colour, float radius, float top, float thick)
        {
            const int sides = 72;
            var points = new Vector3[sides * 3 + 1];
            var normals = new Vector3[points.Length];
            var corners = new int[sides * 9];
            points[sides * 3] = new Vector3(0f, top, 0f);
            normals[sides * 3] = Vector3.up;
            for (var i = 0; i < sides; i++)
            {
                var angle = i * 2f * Mathf.PI / sides;
                var outwards = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                points[i] = points[sides + i] = outwards * radius + Vector3.up * top;
                points[2 * sides + i] = outwards * radius + Vector3.up * (top - thick);
                normals[i] = Vector3.up;
                normals[sides + i] = normals[2 * sides + i] = outwards;
                var next = (i + 1) % sides;
                new[]
                {
                    sides * 3, next, i,
                    sides + i, sides + next, 2 * sides + i,
                    sides + next, 2 * sides + next, 2 * sides + i
                }.CopyTo(corners, i * 9);
            }
            var disc = new GameObject(discName);
            disc.transform.SetParent(transform, false);
            disc.AddComponent<MeshFilter>().sharedMesh =
                assets.Own(new Mesh { name = discName, vertices = points, normals = normals, triangles = corners });
            disc.AddComponent<MeshRenderer>().sharedMaterial =
                assets.Own(ViewMaterials.Toon(discName, ViewMaterials.Hex(colour)));
        }

        internal void Wear(string boardId, int outfit, int colours, RidingRules rules)
        {
            var wanted = (boardId, outfit, colours);
            if (Model != null && Wearing == wanted && Rules == rules) return;
            Rules = rules;
            Wearing = wanted;
            if (Model != null) DestroyImmediate(Model.gameObject);
            Model = RiderModel.Create(_turntable, _art, outfit, boardId, rules, colours);
            Pose(0f);
        }

        void OnEnable()
        {
            // The last race leaves its own light behind, and the next one sets its own.
            if (_sun == null) return;
            _sun.color = ViewMaterials.Hex("#FFF4E0");
            _sun.intensity = 1.3f;
            _sun.transform.rotation = Quaternion.Euler(42f, 32f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ViewMaterials.Hex("#8C9AB4");
        }

        void OnDestroy()
        {
            // Before the picture goes.
            if (_camera != null) _camera.targetTexture = null;
        }

        void Update()
        {
            if (Model == null) return;
            if (Cheering) _turntable.localRotation = Quaternion.Euler(0f, FrontDegrees, 0f);
            else _turntable.Rotate(0f, TurnDegrees * Time.unscaledDeltaTime, 0f);
            Pose(Time.unscaledDeltaTime);
        }

        void Pose(float dt)
        {
            var pose = new RiderPose(Cheering ? RiderClip.Cheer : RiderClip.MenuIdle, 0f, 0f, true);
            var jump = 0f;
            if (_trick >= 0 && RiderPoseMath.TryClipOf(_tricks[_trick].Id, out var clip))
            {
                _trickClock = (_trickClock + dt) % (TrickSeconds + RestSeconds);
                var through = _trickClock / TrickSeconds;
                if (through < 1f)
                {
                    pose = new RiderPose(clip, through, 0f, false);
                    jump = Mathf.Sin(through * Mathf.PI) * JumpHeight;
                }
            }
            Model.transform.localPosition = new Vector3(0f, RiderView.DeckHeight + jump, 0f);
            Model.Show(in pose, dt);
        }
    }
}
