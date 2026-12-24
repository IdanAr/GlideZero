using GlideZero.Simulation;
using UnityEngine;
using static GlideZero.Game.Views.TrackShapes;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// One gate beam or sliding barrier, drawn from the race clock as the rules have it. What it
    /// does next is always on the road: a beam's strip brightens before the beam comes on, and a
    /// barrier runs on a rail as long as its way.
    /// </summary>
    sealed class HazardView : MonoBehaviour
    {
        /// <summary>How long before a beam its strip brightens.</summary>
        const float WarnSeconds = 0.5f;
        // Over the road, as puddles are.
        const float MarkLift = 0.035f;
        const float RailHalfLength = 0.15f;
        const float OutlinePixels = 3f;

        /// <summary>Nothing else in the city is this red.</summary>
        static readonly Color BeamRed = new Color32(0xFF, 0x2B, 0x2B, 0xFF);
        static readonly Color StripDark = new Color(0.32f, 0.04f, 0.04f);
        static readonly Color BarrierAmber = new Color32(0xFF, 0xB0, 0x20, 0xFF);
        static readonly Color RailGrey = new Color(0.62f, 0.64f, 0.7f);
        const float CurtainAlpha = 0.55f;

        TrackObstacle _obstacle;
        Vector3 _middle;
        Vector3 _right;
        Material _dark;
        Material _bright;

        /// <summary>Its place in TrackDefinition.Obstacles.</summary>
        internal int Index { get; private set; }
        /// <summary>The barrier itself, or the beam's curtain.</summary>
        internal GameObject Body { get; private set; }
        /// <summary>What is always on the road: the beam's strip, or the barrier's rail.</summary>
        internal MeshRenderer Mark { get; private set; }
        /// <summary>Whether the strip says that the beam is on or about to be.</summary>
        internal bool Lit { get; private set; }

        /// <summary>The materials that all of a track's hazards share.</summary>
        internal sealed class Paints
        {
            internal readonly Material Curtain;
            internal readonly Material Dark;
            internal readonly Material Bright;
            internal readonly Material Barrier;
            internal readonly Material Rail;

            internal Paints(GeneratedAssets assets)
            {
                var curtain = BeamRed;
                curtain.a = CurtainAlpha;
                Curtain = assets.Own(ViewMaterials.TwoSided(ViewMaterials.Translucent("GateCurtain", curtain)));
                Dark = assets.Own(ViewMaterials.Unlit("GateStrip", StripDark));
                Bright = assets.Own(ViewMaterials.Unlit("GateStripLit", BeamRed));
                Barrier = assets.Own(ViewMaterials.Toon("Barrier", BarrierAmber, outlinePixels: OutlinePixels));
                Rail = assets.Own(ViewMaterials.Unlit("BarrierRail", RailGrey));
            }
        }

        internal static HazardView Add(Transform group, GeneratedAssets assets, TrackDefinition track, int index, Paints paints)
        {
            var view = group.gameObject.AddComponent<HazardView>();
            view.Fill(assets, track, index, paints);
            view.Show(0f);
            return view;
        }

        void Fill(GeneratedAssets assets, TrackDefinition track, int index, Paints paints)
        {
            Index = index;
            _obstacle = track.Obstacles[index];
            var o = _obstacle;
            var frame = track.Main.Sample(o.S);
            _middle = SimToUnity.ToUnity(frame.Position);
            _right = SimToUnity.ToUnity(frame.Right);
            _dark = paints.Dark;
            _bright = paints.Bright;

            var laser = o.Kind == ObstacleKind.Laser;
            Body = AddMesh(transform, laser ? "Curtain" : "Barrier", assets, laser ? paints.Curtain : paints.Barrier,
                mesh => mesh.Box(Vector3.zero, Quaternion.identity,
                    new Vector3(2f * o.HalfWidth, o.Height, 2f * o.HalfLength)));
            if (!laser) OutlineMesh.WriteSmoothNormals(Body.GetComponent<MeshFilter>().sharedMesh);

            var halfLength = laser ? o.HalfLength : RailHalfLength;
            var reach = o.HalfWidth + o.Travel;
            Mark = AddMesh(transform, laser ? "Strip" : "Rail", assets, laser ? paints.Dark : paints.Rail,
                mesh => mesh.Quad(new Vector3(-reach, MarkLift, -halfLength), new Vector3(reach, MarkLift, -halfLength),
                    new Vector3(-reach, MarkLift, halfLength), new Vector3(reach, MarkLift, halfLength)))
                .GetComponent<MeshRenderer>();
            foreach (var flat in laser ? new[] { Mark, Body.GetComponent<MeshRenderer>() } : new[] { Mark })
                flat.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>As the rules have it at that time.</summary>
        internal void Show(float raceSeconds)
        {
            if (_obstacle.Kind == ObstacleKind.Laser)
            {
                var on = _obstacle.IsOn(raceSeconds);
                if (Body.activeSelf != on) Body.SetActive(on);
                var lit = _obstacle.SecondsUntilOn(raceSeconds) < WarnSeconds;
                if (lit == Lit) return;
                Lit = lit;
                Mark.sharedMaterial = lit ? _bright : _dark;
                return;
            }
            Body.transform.position = _middle + _right * _obstacle.At(raceSeconds).Lateral;
        }
    }
}
