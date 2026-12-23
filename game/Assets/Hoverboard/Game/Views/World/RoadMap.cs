using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Answers how far any place is from the roads, fast enough to ask for a whole landscape.
    /// Kept for each track's path, since every restart asks the same.
    /// </summary>
    sealed class RoadMap
    {
        const float Spacing = 1f;
        const int RunLength = 24;

        static readonly ConditionalWeakTable<TrackPath, RoadMap> Known = new ConditionalWeakTable<TrackPath, RoadMap>();

        public readonly struct Place
        {
            /// <summary>Metres outside the road's edge; below zero on the road.</summary>
            public readonly float Beyond;
            public readonly float S;
            /// <summary>The road's height at S.</summary>
            public readonly float Height;
            /// <summary>-1 left of the road, 1 right of it.</summary>
            public readonly float Side;

            public Place(float beyond, float s, float height, float side)
            {
                Beyond = beyond;
                S = s;
                Height = height;
                Side = side;
            }
        }

        public sealed class Road
        {
            readonly Vector3[] _points;
            readonly Vector3[] _forwards;
            readonly float[] _halfWidths;
            readonly Vector2[] _runCentres;
            readonly float[] _runReaches;
            readonly float _step;

            public float LowestPoint { get; }
            public Rect Area { get; }

            public Road(TrackPath path)
            {
                var count = Mathf.CeilToInt(path.Length / Spacing) + 1;
                _step = path.Length / (count - 1);
                _points = new Vector3[count];
                _forwards = new Vector3[count];
                _halfWidths = new float[count];
                LowestPoint = float.MaxValue;
                var min = new Vector2(float.MaxValue, float.MaxValue);
                var max = -min;
                for (var i = 0; i < count; i++)
                {
                    var frame = path.Sample(i * _step);
                    _points[i] = SimToUnity.ToUnity(frame.Position);
                    _forwards[i] = SimToUnity.ToUnity(frame.Forward);
                    _halfWidths[i] = frame.HalfWidth;
                    LowestPoint = Mathf.Min(LowestPoint, _points[i].y);
                    min = Vector2.Min(min, Flat(_points[i]));
                    max = Vector2.Max(max, Flat(_points[i]));
                }
                Area = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

                // Rings round each run of points, so that far runs are passed over at once.
                var runs = (count + RunLength - 1) / RunLength;
                _runCentres = new Vector2[runs];
                _runReaches = new float[runs];
                for (var r = 0; r < runs; r++)
                {
                    var last = Mathf.Min(count, (r + 1) * RunLength);
                    _runCentres[r] = Flat(_points[(r * RunLength + last - 1) / 2]);
                    for (var i = r * RunLength; i < last; i++)
                        _runReaches[r] = Mathf.Max(_runReaches[r], Vector2.Distance(_runCentres[r], Flat(_points[i])));
                }
            }

            public Place Nearest(float x, float z)
            {
                var at = new Vector2(x, z);
                var best = float.MaxValue;
                var bestSquared = float.MaxValue;
                var nearest = 0;
                for (var r = 0; r < _runCentres.Length; r++)
                {
                    if (Vector2.Distance(at, _runCentres[r]) - _runReaches[r] >= best) continue;
                    var last = Mathf.Min(_points.Length, (r + 1) * RunLength);
                    for (var i = r * RunLength; i < last; i++)
                    {
                        var dx = _points[i].x - x;
                        var dz = _points[i].z - z;
                        var squared = dx * dx + dz * dz;
                        if (squared >= bestSquared) continue;
                        bestSquared = squared;
                        nearest = i;
                    }
                    best = Mathf.Sqrt(bestSquared);
                }

                var point = _points[nearest];
                var forward = _forwards[nearest];
                var along = Mathf.Clamp((x - point.x) * forward.x + (z - point.z) * forward.z, -_step, _step);
                var side = (x - point.x) * forward.z - (z - point.z) * forward.x;
                return new Place(best - _halfWidths[nearest], nearest * _step + along, point.y + along * forward.y,
                    side < 0f ? -1f : 1f);
            }
        }

        public Road Main { get; }
        public Road[] Shortcuts { get; }

        RoadMap(TrackDefinition track)
        {
            Main = new Road(track.Main);
            Shortcuts = new Road[track.Shortcuts.Count];
            for (var i = 0; i < Shortcuts.Length; i++) Shortcuts[i] = new Road(track.Shortcuts[i].Path);
        }

        public static RoadMap Of(TrackDefinition track)
        {
            if (Known.TryGetValue(track.Main, out var known)) return known;
            known = new RoadMap(track);
            Known.Add(track.Main, known);
            return known;
        }

        /// <summary>Metres to the nearest edge of any road, shortcuts included.</summary>
        public float Beyond(float x, float z)
        {
            var beyond = Main.Nearest(x, z).Beyond;
            foreach (var road in Shortcuts) beyond = Mathf.Min(beyond, road.Nearest(x, z).Beyond);
            return beyond;
        }

        static Vector2 Flat(Vector3 point) => new Vector2(point.x, point.z);
    }
}
