using GlideZero.Game.Art;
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
        /// <summary>Hotter than the red behind it, or the lines are lost in it.</summary>
        static readonly Color LineRed = new Color32(0xFF, 0x86, 0x70, 0xFF);
        static readonly Color StripDark = new Color(0.32f, 0.04f, 0.04f);
        static readonly Color RailGrey = new Color(0.62f, 0.64f, 0.7f);
        const float CurtainAlpha = 0.36f;
        // The beams in the curtain, as shares of its height, and how thick they are.
        static readonly float[] BeamsAt = { 0.12f, 0.33f, 0.55f, 0.76f, 0.98f };
        const float BeamThickness = 0.14f;
        const float EndThickness = 0.24f;
        const float BeamGlow = 1.7f;
        const float LineGlow = 1.9f;
        // Bright paint on what stands here lights up at night.
        const float PaintGlow = 0.8f;
        const string PostId = "prop-city-post";
        const string BarrierId = "prop-city-slider";
        // To be seen from the race camera, forty metres off.
        const float PostScale = 1.3f;
        /// <summary>Between a wall's back and a post.</summary>
        const float PostGap = 0.1f;

        TrackObstacle _obstacle;
        Vector3 _middle;
        Vector3 _right;
        Material _dark;
        Material _bright;

        /// <summary>Its place in TrackDefinition.Obstacles.</summary>
        internal int Index { get; private set; }
        /// <summary>The barrier itself, or the beam's curtain.</summary>
        internal GameObject Body { get; private set; }
        /// <summary>A beam's bright lines, from side to side and up both ends; null for a barrier.</summary>
        internal GameObject Lights { get; private set; }
        /// <summary>What a beam comes from, behind the wall at its own side; null for a barrier.</summary>
        internal GameObject Post { get; private set; }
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
            internal readonly Material Lines;
            internal readonly Material Barrier;
            internal readonly Material Rail;
            internal readonly Material Post;

            internal Paints(GeneratedAssets assets)
            {
                var curtain = BeamRed;
                curtain.a = CurtainAlpha;
                Curtain = assets.Own(ViewMaterials.TwoSided(ViewMaterials.Translucent("GateCurtain", curtain)));
                Dark = assets.Own(ViewMaterials.Unlit("GateStrip", StripDark));
                Bright = assets.Own(ViewMaterials.Unlit("GateStripLit", ViewMaterials.Brighten(BeamRed, BeamGlow)));
                Lines = assets.Own(ViewMaterials.Unlit("GateLines", ViewMaterials.Brighten(LineRed, LineGlow)));
                Barrier = Lit(BarrierId);
                Post = Lit(PostId);
                Rail = assets.Own(ViewMaterials.Unlit("BarrierRail", RailGrey));

                Material Lit(string id)
                {
                    var source = ArtLibrary.Load().Prop(id).Model.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                    var paint = assets.Own(ViewMaterials.NeonPaint(source, PaintGlow));
                    paint.SetFloat("_OutlinePixels", OutlinePixels);
                    return paint;
                }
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
            if (laser)
            {
                Body = AddMesh(transform, "Curtain", assets, paints.Curtain, mesh => mesh.Box(Vector3.zero, Quaternion.identity,
                    new Vector3(2f * o.HalfWidth, o.Height, 2f * o.HalfLength)));
                Lights = AddMesh(Body.transform, "Beams", assets, paints.Lines, mesh =>
                {
                    foreach (var at in BeamsAt)
                        mesh.Box(Vector3.up * (at * o.Height - BeamThickness * 0.5f), Quaternion.identity,
                            new Vector3(2f * o.HalfWidth, BeamThickness, BeamThickness));
                    // Its ends, so that the open side is plain to see.
                    foreach (var end in new[] { -1f, 1f })
                        mesh.Box(Vector3.right * (end * (o.HalfWidth - EndThickness * 0.5f)), Quaternion.identity,
                            new Vector3(EndThickness, o.Height, EndThickness));
                });
                Post = AddPost(track, paints.Post);
            }
            else
            {
                Body = Group(transform, "Barrier").gameObject;
                ObstacleView.Fitted(Body.transform, BarrierId, paints.Barrier,
                    new Vector3(2f * o.HalfWidth, o.Height, 2f * o.HalfLength));
            }

            var halfLength = laser ? o.HalfLength : RailHalfLength;
            var reach = o.HalfWidth + o.Travel;
            Mark = AddMesh(transform, laser ? "Strip" : "Rail", assets, laser ? paints.Dark : paints.Rail,
                mesh => mesh.Quad(new Vector3(-reach, MarkLift, -halfLength), new Vector3(reach, MarkLift, -halfLength),
                    new Vector3(-reach, MarkLift, halfLength), new Vector3(reach, MarkLift, halfLength)))
                .GetComponent<MeshRenderer>();
            Mark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!laser) return;
            foreach (var light in Body.GetComponentsInChildren<MeshRenderer>())
                light.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        GameObject AddPost(TrackDefinition track, Material paint)
        {
            var side = Mathf.Sign(_obstacle.Lateral);
            var post = Group(transform, "Post");
            // Its lamp to the road.
            post.rotation = Quaternion.LookRotation(_right * -side);
            var model = Instantiate(ArtLibrary.Load().Prop(PostId).Model, post, false);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>()) part.sharedMaterial = paint;
            post.localScale = Vector3.one * PostScale;
            var front = PostScale * ObstacleView.BoxOf(post, model).max.z;
            var at = _middle + _right * (side * (track.Main.Sample(_obstacle.S).HalfWidth + TrackWalls.Thickness + PostGap + front));
            at.y = GroundBuilder.HeightAt(track, at.x, at.z);
            post.position = at;
            return post.gameObject;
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
