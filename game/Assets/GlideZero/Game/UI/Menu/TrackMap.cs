using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>A track from above, fitted into a box: north is up, and it is as wide as it is long.</summary>
    public sealed class TrackPlan
    {
        const float Step = 4f;
        const float Margin = 14f;
        const float LeastRoad = 9f;

        readonly Vector2 _middle;
        readonly Vector2 _half;

        /// <summary>Layout units a metre.</summary>
        public float Scale { get; }
        public float RoadWidth { get; }
        /// <summary>The middle of the road, from the start line round.</summary>
        public IReadOnlyList<Vector2> Road { get; }
        public IReadOnlyList<IReadOnlyList<Vector2>> Shortcuts { get; }
        /// <summary>Across the road, at the start line and at each jump.</summary>
        public (Vector2 from, Vector2 to) Start { get; }
        public IReadOnlyList<(Vector2 from, Vector2 to)> Jumps { get; }
        public IReadOnlyList<(Vector2 at, ObstacleKind kind)> Hazards { get; }

        public TrackPlan(TrackDefinition track, Vector2 size)
        {
            var road = Along(track.Main, 0f);
            var ways = track.Shortcuts.Select(way => Along(way.Path, way.Path.Length)).ToArray();
            var all = road.Concat(ways.SelectMany(way => way)).Select(Flat).ToArray();
            var least = all.Aggregate(Vector2.Min);
            var most = all.Aggregate(Vector2.Max);
            var wide = 2f * track.Main.Sample(0f).HalfWidth;
            var room = size - 2f * Margin * Vector2.one;
            _middle = (least + most) / 2f;
            _half = size / 2f;
            Scale = Mathf.Min(room.x / (most.x - least.x + wide), room.y / (most.y - least.y + wide));
            RoadWidth = Mathf.Max(LeastRoad, wide * Scale);

            Road = road.Select(OnMap).ToArray();
            Shortcuts = ways.Select(way => (IReadOnlyList<Vector2>)way.Select(OnMap).ToArray()).ToArray();
            Start = Across(track.Main.Sample(0f));
            Jumps = track.Ramps.Select(ramp => Across(track.Main.Sample(ramp.SLip))).ToArray();
            Hazards = track.Obstacles.Select(obstacle =>
            {
                var frame = track.Main.Sample(obstacle.S);
                return (OnMap(frame.Position + frame.Right * obstacle.Lateral), obstacle.Kind);
            }).ToArray();
        }

        static List<System.Numerics.Vector3> Along(TrackPath path, float last)
        {
            var points = new List<System.Numerics.Vector3>();
            for (var s = 0f; s < path.Length; s += Step) points.Add(path.Sample(s).Position);
            if (last > 0f) points.Add(path.Sample(last).Position);
            return points;
        }

        static Vector2 Flat(System.Numerics.Vector3 at)
        {
            var world = SimToUnity.ToUnity(at);
            return new Vector2(world.x, world.z);
        }

        Vector2 OnMap(System.Numerics.Vector3 at)
        {
            var from = (Flat(at) - _middle) * Scale;
            return _half + new Vector2(from.x, -from.y);
        }

        (Vector2, Vector2) Across(TrackFrame frame) =>
            (OnMap(frame.Position - frame.Right * frame.HalfWidth), OnMap(frame.Position + frame.Right * frame.HalfWidth));
    }

    /// <summary>The map of the chosen track, in the menu.</summary>
    sealed class TrackMap : VisualElement
    {
        static readonly Color Edge = new Color32(0xE6, 0x4A, 0x3C, 0xFF);
        static readonly Color Asphalt = new Color32(0x6E, 0x72, 0x7C, 0xFF);
        static readonly Color Way = new Color32(0x4F, 0xC3, 0xA1, 0xFF);
        static readonly Color Jump = new Color32(0xFF, 0xC4, 0x2E, 0xFF);
        static readonly Color Slippery = new Color32(0x7C, 0xC4, 0xF2, 0xFF);

        readonly Vector2 _size;
        TrackPlan _plan;

        public TrackMap(float width, float height)
        {
            pickingMode = PickingMode.Ignore;
            _size = new Vector2(width, height);
            style.width = width;
            style.height = height;
            generateVisualContent += Draw;
        }

        public void Show(TrackDefinition track)
        {
            _plan = new TrackPlan(track, _size);
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            if (_plan == null) return;
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            foreach (var way in _plan.Shortcuts) Line(painter, way, Way, 0.5f * _plan.RoadWidth, false);
            Line(painter, _plan.Road, Edge, _plan.RoadWidth + 3f, true);
            Line(painter, _plan.Road, Asphalt, _plan.RoadWidth, true);
            Line(painter, new[] { _plan.Start.from, _plan.Start.to }, Color.white, 4f, false);
            foreach (var jump in _plan.Jumps) Line(painter, new[] { jump.from, jump.to }, Jump, 6f, false);
            foreach (var (at, kind) in _plan.Hazards)
            {
                var flat = kind == ObstacleKind.Puddle || kind == ObstacleKind.Ice;
                painter.fillColor = flat ? Slippery : Edge;
                painter.BeginPath();
                painter.Arc(at, flat ? 3.5f : 2.2f, 0f, 360f);
                painter.Fill();
            }
        }

        static void Line(Painter2D painter, IReadOnlyList<Vector2> points, Color colour, float width, bool closed)
        {
            painter.strokeColor = colour;
            painter.lineWidth = width;
            painter.BeginPath();
            painter.MoveTo(points[0]);
            for (var i = 1; i < points.Count; i++) painter.LineTo(points[i]);
            if (closed) painter.ClosePath();
            painter.Stroke();
        }
    }
}
