using System;
using System.Collections.Generic;
using GlideZero.Game.Art;
using GlideZero.Simulation;
using UnityEngine;
using static GlideZero.Game.Views.TrackShapes;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// One thing on the road, exactly as large as the rules say. A tipped barrel is thrown over
    /// the barrier, lies there, and drops back into its place when it stands again.
    /// </summary>
    sealed class ObstacleView : MonoBehaviour
    {
        const float FlySeconds = 0.6f;
        const float FlyHeight = 2.6f;
        const float DropSeconds = 0.25f;
        const float DropHeight = 1.4f;
        /// <summary>Once over, and a quarter more to lie down.</summary>
        const float FlyTurn = 450f;
        // From the road's edge to where a barrel comes to rest: over the barrier.
        const float LandingBeyond = 2.4f;
        const float LandingAhead = 2f;
        const float LandingApart = 2.6f;
        const float LandingRadius = 1.2f;

        // Over the road and its start line, and under the glow of a boost pad.
        const float FlatLift = 0.035f;
        const int FlatSides = 48;
        const int FlatRings = 4;
        /// <summary>How much the edge of a puddle comes in between its longest and widest points.</summary>
        const float FlatWobble = 0.14f;

        // Things to steer round are drawn with a heavier line than the scenery.
        const float OutlinePixels = 3f;

        Vector3 _place;
        Quaternion _facing;
        Vector3 _landing;
        Vector3 _axis;
        float _height;
        float _radius;
        bool _tipped;
        float _clock = float.MaxValue;

        /// <summary>What draws it, if it follows the race clock; null for anything else.</summary>
        internal HazardView Hazard { get; private set; }

        /// <summary>The model for something that stands on the road.</summary>
        internal static string PropFor(ObstacleKind kind) =>
            kind == ObstacleKind.Barrel ? "prop-alley-barrel"
            : kind == ObstacleKind.TyreStack ? "prop-alley-tyres"
            : kind == ObstacleKind.ConcreteBlock ? "prop-alley-block"
            : throw new ArgumentException($"{kind} doesn't stand up.", nameof(kind));

        internal static ObstacleView[] Build(Transform parent, GeneratedAssets assets, TrackDefinition track)
        {
            var views = new ObstacleView[track.Obstacles.Count];
            var landings = LandingPlaces(track);
            var materials = new Dictionary<ObstacleKind, Material>();
            HazardView.Paints paints = null;
            for (var i = 0; i < views.Length; i++)
            {
                var obstacle = track.Obstacles[i];
                var group = Group(parent, obstacle.Kind.ToString() + i);
                var view = views[i] = group.gameObject.AddComponent<ObstacleView>();
                view.Place(track, in obstacle, landings[i]);
                if (obstacle.IsTimed)
                    view.Hazard = HazardView.Add(group, assets, track, i, paints ??= new HazardView.Paints(assets));
                else if (obstacle.IsFlat) Flat(group, assets, track, in obstacle, i, Paint);
                else Stand(group, in obstacle, i, Paint);
            }
            return views;

            Material Paint(ObstacleKind kind)
            {
                if (materials.TryGetValue(kind, out var known)) return known;
                var library = ArtLibrary.Load();
                Material made;
                if (kind == ObstacleKind.Puddle || kind == ObstacleKind.Ice)
                    made = ViewMaterials.Toon(kind.ToString(), Color.white,
                        map: library.Texture(kind == ObstacleKind.Ice ? "ice" : "puddle"));
                else
                {
                    var source = library.Prop(PropFor(kind)).Model.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                    made = new Material(source);
                    made.SetFloat("_OutlinePixels", OutlinePixels);
                }
                materials.Add(kind, assets.Own(made));
                return made;
            }
        }

        /// <summary>The ground that tipped barrels come to lie on, seen from above.</summary>
        public static IEnumerable<(Vector2 at, float radius)> Landings(TrackDefinition track)
        {
            var places = LandingPlaces(track);
            for (var i = 0; i < places.Length; i++)
                if (track.Obstacles[i].Kind == ObstacleKind.Barrel)
                    yield return (new Vector2(places[i].x, places[i].z), LandingRadius);
        }

        /// <summary>For each obstacle; only a barrel's is used. No two lie in the same place.</summary>
        static Vector3[] LandingPlaces(TrackDefinition track)
        {
            var places = new Vector3[track.Obstacles.Count];
            var taken = new List<(float s, float side)>();
            for (var i = 0; i < places.Length; i++)
            {
                var o = track.Obstacles[i];
                if (o.Kind != ObstacleKind.Barrel) continue;
                // Over the nearer barrier. One in the middle goes left or right by turns.
                var side = Mathf.Abs(o.Lateral) > 0.1f ? Mathf.Sign(o.Lateral) : i % 2 == 0 ? 1f : -1f;
                var s = o.S + LandingAhead;
                while (taken.Exists(other => other.side == side && Mathf.Abs(other.s - s) < LandingApart)) s += LandingApart;
                taken.Add((s, side));
                var at = Point(track.Main, s, side * (track.Main.Sample(s).HalfWidth + LandingBeyond));
                at.y = GroundBuilder.HeightAt(track, at.x, at.z);
                places[i] = at;
            }
            return places;
        }

        void Place(TrackDefinition track, in TrackObstacle o, Vector3 landing)
        {
            _place = Point(track.Main, o.S, o.Lateral);
            _facing = Facing(track.Main, o.S);
            _axis = _facing * Vector3.right;
            _landing = landing;
            _height = o.Height;
            _radius = o.HalfWidth;
            transform.SetPositionAndRotation(_place, _facing);
        }

        static void Stand(Transform parent, in TrackObstacle o, int index, Func<ObstacleKind, Material> paint)
        {
            var turn = Group(parent, "Turn");
            // So that two in a row aren't seen from the same side. A block has only one way to lie.
            if (o.Kind != ObstacleKind.ConcreteBlock) turn.localRotation = Quaternion.Euler(0f, index * 67f, 0f);
            Fitted(turn, PropFor(o.Kind), paint(o.Kind), new Vector3(2f * o.HalfWidth, o.Height, 2f * o.HalfLength));
        }

        /// <summary>A model stretched to exactly this size, standing on the parent's own place.</summary>
        internal static void Fitted(Transform parent, string propId, Material paint, Vector3 size)
        {
            var fit = Group(parent, "Fit");
            var model = Instantiate(ArtLibrary.Load().Prop(propId).Model, fit, false);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>()) part.sharedMaterial = paint;

            var box = BoxOf(fit, model);
            var scale = new Vector3(size.x / box.size.x, size.y / box.size.y, size.z / box.size.z);
            fit.localScale = scale;
            fit.localPosition = -Vector3.Scale(scale, new Vector3(box.center.x, box.min.y, box.center.z));
        }

        /// <summary>The box round a model, by its meshes' own boxes: a build can't read their points.</summary>
        internal static Bounds BoxOf(Transform within, GameObject model)
        {
            var box = new Bounds();
            var first = true;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                var place = within.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                var own = filter.sharedMesh.bounds;
                for (var corner = 0; corner < 8; corner++)
                {
                    var at = place.MultiplyPoint3x4(own.center + Vector3.Scale(own.extents,
                        new Vector3((corner & 1) * 2 - 1, (corner >> 1 & 1) * 2 - 1, (corner >> 2) * 2 - 1)));
                    if (first) box = new Bounds(at, Vector3.zero);
                    first = false;
                    box.Encapsulate(at);
                }
            }
            return box;
        }

        /// <summary>An oval that follows the road, its edge a little uneven.</summary>
        static void Flat(Transform parent, GeneratedAssets assets, TrackDefinition track, in TrackObstacle obstacle, int index,
            Func<ObstacleKind, Material> paint)
        {
            var o = obstacle;
            var shape = AddMesh(parent, "Surface", assets, paint(o.Kind), mesh =>
            {
                Vector3 At(float along, float across) => parent.InverseTransformPoint(
                    Point(track.Main, o.S + along * o.HalfLength, o.Lateral + across * o.HalfWidth) + Vector3.up * FlatLift);

                mesh.Vertices.Add(At(0f, 0f));
                mesh.Uvs.Add(new Vector2(0.5f, 0.5f));
                for (var ring = 1; ring <= FlatRings; ring++)
                    for (var side = 0; side < FlatSides; side++)
                    {
                        var angle = side * 2f * Mathf.PI / FlatSides;
                        // Nothing at the four far points, so it is as large as the rules say.
                        var uneven = Mathf.Sin(2f * angle) * Mathf.Sin(2f * angle) * (0.5f + 0.5f * Mathf.Sin(5f * angle + index));
                        var out01 = (float)ring / FlatRings;
                        var reach = out01 * (1f - FlatWobble * uneven);
                        mesh.Vertices.Add(At(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach));
                        mesh.Uvs.Add(new Vector2(0.5f + 0.5f * Mathf.Sin(angle) * out01, 0.5f + 0.5f * Mathf.Cos(angle) * out01));
                    }
                for (var side = 0; side < FlatSides; side++)
                {
                    var next = (side + 1) % FlatSides;
                    mesh.Triangles.AddRange(new[] { 0, 1 + side, 1 + next });
                    for (var ring = 0; ring < FlatRings - 1; ring++)
                    {
                        var inner = 1 + ring * FlatSides;
                        var outer = inner + FlatSides;
                        mesh.Triangles.AddRange(new[]
                            { inner + side, outer + side, outer + next, inner + side, outer + next, inner + next });
                    }
                }
            });
            shape.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Say it every tick: only a change does anything.</summary>
        internal void SetTipped(bool tipped)
        {
            if (tipped == _tipped) return;
            _tipped = tipped;
            _clock = 0f;
        }

        internal void Animate(float deltaTime)
        {
            var whole = _tipped ? FlySeconds : DropSeconds;
            if (_clock >= whole) return;
            _clock += deltaTime;
            var through = Mathf.Clamp01(_clock / whole);
            if (!_tipped)
            {
                var up = (1f - through * through) * DropHeight;
                transform.SetPositionAndRotation(_place + Vector3.up * up, _facing);
                return;
            }

            // The middle of the barrel flies, and the barrel turns about it.
            var from = _place + Vector3.up * (_height * 0.5f);
            var to = _landing + Vector3.up * _radius;
            var middle = Vector3.Lerp(from, to, through) + Vector3.up * (4f * FlyHeight * through * (1f - through));
            var rotation = Quaternion.AngleAxis(FlyTurn * through, _axis) * _facing;
            transform.SetPositionAndRotation(middle - rotation * Vector3.up * (_height * 0.5f), rotation);
        }
    }
}
