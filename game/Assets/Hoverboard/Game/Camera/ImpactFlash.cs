using System.Collections.Generic;
using Hoverboard.Game.Views;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Cameras
{
    /// <summary>
    /// The picture going pale for a few frames when somebody falls, with speed lines in from
    /// its edges. It is gentle on the eyes: short, thin, never twice within a second, and it
    /// only ever makes the picture lighter. The race goes on under it.
    /// </summary>
    public sealed class ImpactFlash : MonoBehaviour
    {
        internal const float Seconds = 0.12f;
        internal const float Between = 1f;
        /// <summary>How solid each layer is at first. Where they lie over each other they hide under 0.4.</summary>
        const float WashAlpha = 0.07f;
        const float LinesAlpha = 0.34f;
        const float Ahead = 1f;
        const int Lines = 34;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Camera _camera;
        Transform _root;
        Material _wash;
        Material _lines;
        float _from = float.NegativeInfinity;

        public bool Showing => _root.gameObject.activeSelf;

        /// <summary>The share of the picture's own light that is hidden where the flash is thickest.</summary>
        public float Cover { get; private set; }

        internal static ImpactFlash Attach(Camera camera)
        {
            var holder = new GameObject("ImpactFlash");
            holder.transform.SetParent(camera.transform, false);
            var flash = holder.AddComponent<ImpactFlash>();
            flash.Build(camera);
            return flash;
        }

        void Build(Camera camera)
        {
            _camera = camera;
            var assets = gameObject.AddComponent<GeneratedAssets>();
            _wash = Layer(assets, "FlashWash", 0);
            _lines = Layer(assets, "FlashLines", 1);
            _root = new GameObject("Layers").transform;
            _root.SetParent(transform, false);
            _root.localPosition = new Vector3(0f, 0f, Ahead);
            EffectShapes.Show("Wash", _root, assets.Own(Wash()), _wash);
            EffectShapes.Show("Lines", _root, assets.Own(SpeedLines()), _lines);
            _root.gameObject.SetActive(false);
        }

        static Material Layer(GeneratedAssets assets, string name, int above)
        {
            var material = assets.Own(ViewMaterials.TwoSided(ViewMaterials.Translucent(name, Color.white)));
            // Over everything see-through in the world.
            material.renderQueue = (int)RenderQueue.Transparent + 500 + above;
            return material;
        }

        /// <summary>False, and nothing shown, within a second of the last one.</summary>
        public bool TryShow(float now)
        {
            if (now - _from < Between) return false;
            _from = now;
            _root.gameObject.SetActive(true);
            Draw(now);
            return true;
        }

        /// <summary>Call every frame, after the camera has its view.</summary>
        internal void Draw(float now)
        {
            if (!Showing) return;
            var left = 1f - (now - _from) / Seconds;
            // The last sliver could not be seen anyway.
            if (left <= 0.001f)
            {
                Hide();
                return;
            }
            var wash = WashAlpha * left;
            var lines = LinesAlpha * left;
            Cover = 1f - (1f - wash) * (1f - lines);
            _wash.SetColor(BaseColorId, new Color(1f, 1f, 1f, wash));
            _lines.SetColor(BaseColorId, new Color(1f, 1f, 1f, lines));
            var high = Ahead * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad / 2f);
            _root.localScale = new Vector3(high * _camera.aspect, high, 1f);
        }

        /// <summary>Nothing left, and the next may come at once: a new race.</summary>
        public void Clear()
        {
            _from = float.NegativeInfinity;
            Hide();
        }

        void Hide()
        {
            Cover = 0f;
            _root.gameObject.SetActive(false);
        }

        // Both in the camera's own space, where the picture's edges are at 1 and -1.
        static Mesh Wash() => new Mesh
        {
            name = "FlashWash",
            vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, 1f), new Vector3(1f, -1f) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };

        /// <summary>Thin spikes from outside the picture towards its middle, which they leave clear.</summary>
        static Mesh SpeedLines()
        {
            const float outside = 1.6f;
            var points = new List<Vector3>();
            var corners = new List<int>();
            for (var i = 0; i < Lines; i++)
            {
                var chance = (i * 0.618034f) % 1f;
                var turn = (i + 0.7f * chance) * 2f * Mathf.PI / Lines;
                var half = Mathf.Lerp(0.012f, 0.045f, (i * 0.381966f) % 1f);
                var tip = Mathf.Lerp(0.55f, 0.95f, chance);
                points.Add(At(turn, tip));
                points.Add(At(turn - half, outside));
                points.Add(At(turn + half, outside));
                corners.AddRange(new[] { 3 * i, 3 * i + 1, 3 * i + 2 });
            }
            var mesh = new Mesh { name = "FlashLines" };
            mesh.SetVertices(points);
            mesh.SetTriangles(corners, 0);
            return mesh;
        }

        static Vector3 At(float turn, float far) => new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0f) * far;
    }
}
