using System.Collections.Generic;
using Hoverboard.Game.Art;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Draws a track's props, all of one model in an area at a time. A prop whose model isn't
    /// made yet is a grey box of its size.
    /// </summary>
    sealed class SceneryView : MonoBehaviour
    {
        // Small enough that what is behind the camera isn't drawn.
        const float AreaMetres = 70f;
        const int MostAtOnce = 500;
        // The same on every visit: a player learns a track by its landmarks.
        public const uint Seed = 1;
        // Under the road's edges and the riders, which matter more.
        const float NightGlow = 1.4f;

        sealed class Batch
        {
            public Mesh Mesh;
            public RenderParams Params;
            public readonly List<Matrix4x4> Places = new List<Matrix4x4>();
            public Matrix4x4[] Matrices;
        }

        readonly List<Batch> _batches = new List<Batch>();
        bool _instancing;

        public int Planned { get; private set; }
        public int Drawn { get; private set; }

        public static SceneryView Build(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var view = TrackShapes.Group(parent, "Scenery").gameObject.AddComponent<SceneryView>();
            view.Fill(assets, track, look);
            return view;
        }

        void Fill(GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            _instancing = SystemInfo.supportsInstancing;
            var library = ArtLibrary.Load();
            var theme = SceneryThemes.Of(track);

            var plan = SceneryPlanner.Plan(track, theme, id => SizeOf(library, theme, id), Seed);
            Planned = plan.Count;
            var batches = new Dictionary<(Mesh, Material, int, int), Batch>();
            var materials = new Dictionary<Material, Material>();
            var box = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (var prop in plan)
            {
                var place = Matrix4x4.TRS(prop.Position, Quaternion.Euler(0f, prop.YawDeg, 0f), Vector3.one * prop.Scale);
                var made = library != null ? library.Prop(prop.PropId) : null;
                if (made != null && made.Model != null)
                {
                    var root = made.Model.transform.worldToLocalMatrix;
                    foreach (var filter in made.Model.GetComponentsInChildren<MeshFilter>())
                        Add(filter.sharedMesh, Instanced(filter.GetComponent<MeshRenderer>().sharedMaterial, theme.Prop(prop.PropId)),
                            place * root * filter.transform.localToWorldMatrix, prop.Position);
                }
                else
                {
                    var (radius, height) = SizeOf(library, theme, prop.PropId);
                    // The largest square inside the circle the prop needs.
                    var size = new Vector3(radius * 1.41f, height, radius * 1.41f);
                    Add(box, Instanced(look.StandIn, null),
                        place * Matrix4x4.TRS(Vector3.up * (height * 0.5f), Quaternion.identity, size), prop.Position);
                }
                Drawn++;
            }

            Material Instanced(Material source, ThemeProp of)
            {
                if (materials.TryGetValue(source, out var copy)) return copy;
                copy = assets.Own(look.IsNight && of != null ? AtNight(source, of) : new Material(source));
                copy.enableInstancing = true;
                materials.Add(source, copy);
                return copy;
            }

            void Add(Mesh mesh, Material material, Matrix4x4 place, Vector3 at)
            {
                var key = (mesh, material, Mathf.FloorToInt(at.x / AreaMetres), Mathf.FloorToInt(at.z / AreaMetres));
                if (!batches.TryGetValue(key, out var batch))
                {
                    batch = new Batch { Mesh = mesh };
                    batch.Params = new RenderParams(material)
                    {
                        shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
                        receiveShadows = true
                    };
                    batches.Add(key, batch);
                    _batches.Add(batch);
                }
                batch.Places.Add(place);
            }

            foreach (var batch in _batches)
            {
                batch.Matrices = batch.Places.ToArray();
                var bounds = Around(batch.Mesh.bounds, batch.Matrices[0]);
                foreach (var place in batch.Matrices) bounds.Encapsulate(Around(batch.Mesh.bounds, place));
                batch.Params.worldBounds = bounds;
            }
        }

        /// <summary>The model's own size, or the theme's guess until it is made.</summary>
        public static (float radius, float height) SizeOf(ArtLibrary library, SceneryTheme theme, string id)
        {
            var made = library != null ? library.Prop(id) : null;
            return made != null ? (made.Radius, made.Height) : (theme.Prop(id).Radius, theme.Prop(id).Height);
        }

        /// <summary>What was made for the night lights up. What comes from the day turns blue and dark.</summary>
        public static Material AtNight(Material source, ThemeProp prop)
        {
            if (!prop.FromTheDay) return ViewMaterials.NeonPaint(source, NightGlow);
            var material = new Material(source);
            material.color = ViewMaterials.Hex("#8E86D8");
            return material;
        }

        static Bounds Around(Bounds mesh, Matrix4x4 place) =>
            new Bounds(place.MultiplyPoint3x4(mesh.center), Vector3.one * (2f * place.MultiplyVector(mesh.extents).magnitude));

        void LateUpdate()
        {
            if (!_instancing) return;
            foreach (var batch in _batches)
                for (var sub = 0; sub < batch.Mesh.subMeshCount; sub++)
                    for (var from = 0; from < batch.Matrices.Length; from += MostAtOnce)
                        Graphics.RenderMeshInstanced(batch.Params, batch.Mesh, sub, batch.Matrices,
                            Mathf.Min(MostAtOnce, batch.Matrices.Length - from), from);
        }
    }
}
