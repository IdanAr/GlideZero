using GlideZero.Game.Art;
using GlideZero.Game.Persistence;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// The equipped rider far above the world, drawn into a picture for the menus. They stand
    /// with the board at their side. For a trick they step on, do it and stand there again.
    /// </summary>
    public sealed class MenuStage : MonoBehaviour
    {
        const int PictureSize = 1440;
        /// <summary>Where the camera looks: a little to the side of the rider, where the board is.</summary>
        static readonly Vector3 Middle = new Vector3(0.32f, 0.91f, 0f);
        static readonly Vector3 CameraFrom = new Vector3(-0.85f, 0.3f, 4.9f);
        const float ViewDegrees = 24f;
        /// <summary>Wider for the winner on their board, and wider still for a trick, which swings the board far out.</summary>
        const float CheerDegrees = 29f;
        const float TrickDegrees = 39.2f;
        /// <summary>Where a trick is done: about where the board stood, so that it swings as far to one side as to the other.</summary>
        const float TrickX = 0.51f;

        const float StepOnSeconds = 0.45f;
        const float SettleSeconds = 0.3f;
        const float TrickSeconds = 1.1f;
        const float OnBoard = StepOnSeconds + SettleSeconds;
        const float StepOff = OnBoard + TrickSeconds + SettleSeconds;
        const float AllSeconds = StepOff + StepOnSeconds;
        const float HopHeight = 0.25f;
        const float JumpHeight = 0.2f;
        const float Hover = 0.12f;
        /// <summary>So that the front of somebody who rides sideways is seen too.</summary>
        const float RidingDegrees = -62f;
        const float ChangeSeconds = 0.3f;
        /// <summary>Metres a second, gently coming and going.</summary>
        const float Breeze = 5f;

        static readonly Vector3 Place = new Vector3(0f, 900f, 0f);

        ArtLibrary _art;
        TrickCatalog _tricks;
        Light _sun;
        Camera _camera;
        float _clock;
        float _trickClock;

        internal RenderTexture Picture { get; private set; }
        internal RiderModel Model { get; private set; }
        internal (string board, RiderLook look, RidingRules rules) Wearing { get; private set; }
        /// <summary>The trick being shown, or -1.</summary>
        internal int Trick { get; private set; } = -1;
        internal bool Standing => Trick < 0;
        internal float Floor => transform.position.y;

        /// <summary>For the winner of a race.</summary>
        internal bool Cheering { get; set; }

        /// <summary>Inactive: activate it while a screen shows it.</summary>
        internal static MenuStage Create(Transform parent, ArtLibrary art, TrickCatalog tricks, Light sun)
        {
            var holder = new GameObject("MenuStage");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            holder.transform.position = Place;
            var stage = holder.AddComponent<MenuStage>();
            stage.Build(art, tricks, sun);
            return stage;
        }

        void Build(ArtLibrary art, TrickCatalog tricks, Light sun)
        {
            _art = art;
            _tricks = tricks;
            _sun = sun;
            var assets = gameObject.AddComponent<GeneratedAssets>();
            Picture = assets.Own(new RenderTexture(PictureSize, PictureSize, 24) { name = "MenuStage", antiAliasing = 4 });

            _camera = new GameObject("StageCamera").AddComponent<Camera>();
            _camera.transform.SetParent(transform, false);
            _camera.transform.localPosition = Middle + CameraFrom;
            _camera.transform.LookAt(transform.TransformPoint(Middle));
            _camera.fieldOfView = ViewDegrees;
            _camera.farClipPlane = 30f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            // The tests run without a graphics card, where no picture can be made.
            _camera.enabled = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (_camera.enabled) _camera.targetTexture = Picture;

            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ViewMaterials.Destroy(shadow.GetComponent<Collider>());
            shadow.name = "Shadow";
            shadow.transform.SetParent(transform, false);
            shadow.transform.localPosition = new Vector3(0.25f, -0.01f, 0.02f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(2.1f, 1.1f, 1f);
            var soft = ViewMaterials.Translucent("StageShadow", new Color(0f, 0f, 0f, 0.6f));
            soft.mainTexture = assets.Own(SoftSpot());
            shadow.GetComponent<Renderer>().sharedMaterial = assets.Own(soft);
        }

        static Texture2D SoftSpot()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                var x = (i % size + 0.5f) / size * 2f - 1f;
                var y = (i / size + 0.5f) / size * 2f - 1f;
                var near = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                pixels[i] = new Color32(255, 255, 255, (byte)(255f * near * near * (3f - 2f * near)));
            }
            var spot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "SoftSpot", wrapMode = TextureWrapMode.Clamp };
            spot.SetPixels32(pixels);
            spot.Apply(false, true);
            return spot;
        }

        /// <summary>Exactly what is equipped.</summary>
        public void Wear(EquippedSet set) => Wear(set.Board.Id, set.Look, RidingRules.Street);

        internal void Wear(string boardId, RiderLook look, RidingRules rules)
        {
            var wanted = (boardId, look, rules);
            if (Model != null && Wearing == wanted) return;
            Wearing = wanted;
            if (Model != null) DestroyImmediate(Model.gameObject);
            Model = RiderModel.Create(transform, _art, look, boardId, rules);
            Model.FadeSeconds = ChangeSeconds;
            Trick = -1;
            Step(0f);
        }

        /// <summary>Shows a trick once. One that is being shown gives way to it.</summary>
        public void ShowTrick(int trick)
        {
            var ridden = Trick >= 0 && _trickClock >= StepOnSeconds && _trickClock <= StepOff;
            _trickClock = ridden ? StepOnSeconds : Trick >= 0 ? Mathf.Min(_trickClock, AllSeconds - _trickClock) : 0f;
            Trick = trick;
        }

        /// <summary>Back to standing there, at once.</summary>
        public void StopTrick()
        {
            if (Trick < 0) return;
            Trick = -1;
            Step(0f);
        }

        void OnEnable()
        {
            // The last race leaves its own light behind, and the next one sets its own.
            if (_sun == null) return;
            _sun.color = ViewMaterials.Hex("#FFF4E0");
            _sun.intensity = 1.3f;
            _sun.transform.rotation = Quaternion.Euler(40f, 205f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ViewMaterials.Hex("#8C9AB4");
        }

        void Update()
        {
            if (Model != null) Step(Time.unscaledDeltaTime);
        }

        internal void Step(float dt)
        {
            _clock += dt;
            if (Trick >= 0)
            {
                _trickClock += dt;
                if (_trickClock >= AllSeconds) Trick = -1;
            }
            // 0 stands beside the board, 1 is on it.
            var on = Trick < 0 ? 0f : Mathf.Clamp01(Mathf.Min(_trickClock, AllSeconds - _trickClock) / StepOnSeconds);
            var hop = Mathf.Sin(on * Mathf.PI) * HopHeight;
            if (!Model.CanHold || Cheering) (on, hop) = (1f, 0f);
            on = Mathf.SmoothStep(0f, 1f, on);

            var pose = new RiderPose(on < 0.4f ? RiderClip.Stand : Trick >= 0 ? RiderClip.Ride : RiderClip.MenuIdle, 0f, 0f, true);
            if (Cheering) pose = new RiderPose(RiderClip.Cheer, 0f, 0f, true);
            var through = (_trickClock - OnBoard) / TrickSeconds;
            if (Trick >= 0 && through > 0f && through < 1f && RiderPoseMath.TryClipOf(_tricks[Trick].Id, out var clip))
            {
                pose = new RiderPose(clip, through, 0f, false);
                hop = Mathf.Sin(through * Mathf.PI) * JumpHeight;
            }

            // Away before the board is: the longest one swings out while the rider steps on.
            _camera.fieldOfView = Mathf.Lerp(ViewDegrees, Trick >= 0 ? TrickDegrees : CheerDegrees, 1f - (1f - on) * (1f - on) * (1f - on));
            Model.transform.localPosition = new Vector3(on * (Trick >= 0 ? TrickX : Middle.x), on * Hover + hop, 0f);
            Model.transform.localRotation = Quaternion.Euler(0f, on * RidingDegrees, 0f);
            Model.Hold(1f - on);
            Model.Breeze = new Vector3(0.8f, 0.1f, -0.5f) * (Breeze * (0.6f + 0.4f * Mathf.Sin(_clock * 0.9f)));
            Model.Show(in pose, dt);
        }

        void OnDestroy()
        {
            // Before the picture goes.
            if (_camera != null) _camera.targetTexture = null;
        }
    }
}
