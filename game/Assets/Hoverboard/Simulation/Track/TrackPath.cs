using System;
using System.Collections.Generic;
using System.Numerics;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// A centreline spline: centripetal Catmull-Rom through the control points,
    /// resampled at even arc-length steps.
    /// </summary>
    public sealed class TrackPath
    {
        const int MinSubdivisions = 16;
        const int SubdivisionsPerSample = 8;

        readonly Vector3[] _positions;
        readonly Vector3[] _tangents;
        readonly float[] _halfWidths;
        readonly float[] _curvatures;
        readonly float _step;

        public float Length { get; }
        public bool Closed { get; }

        public TrackPath(IReadOnlyList<Vector3> controlPoints, IReadOnlyList<float> halfWidths,
            bool closed, float sampleSpacing = 1f)
        {
            if (controlPoints == null) throw new ArgumentNullException(nameof(controlPoints));
            if (halfWidths == null) throw new ArgumentNullException(nameof(halfWidths));
            var count = controlPoints.Count;
            if (count < (closed ? 3 : 2))
                throw new ArgumentException("Too few control points.", nameof(controlPoints));
            if (halfWidths.Count != count)
                throw new ArgumentException("One half width per control point.", nameof(halfWidths));
            if (!(sampleSpacing > 0f))
                throw new ArgumentOutOfRangeException(nameof(sampleSpacing));

            Closed = closed;

            var dense = new List<Vector3>();
            var denseWidths = new List<float>();
            var distances = new List<float>();
            Tessellate(controlPoints, halfWidths, closed, sampleSpacing, dense, denseWidths, distances);
            Length = distances[distances.Count - 1];

            var intervals = Math.Max(1, (int)MathF.Ceiling(Length / sampleSpacing));
            _step = Length / intervals;
            // A closed path's last sample is its first one, so it isn't stored twice.
            var samples = closed ? intervals : intervals + 1;
            _positions = new Vector3[samples];
            _halfWidths = new float[samples];
            var j = 0;
            for (var i = 0; i < samples; i++)
            {
                var s = i * _step;
                while (j < distances.Count - 2 && distances[j + 1] < s) j++;
                var span = distances[j + 1] - distances[j];
                var t = span > 0f ? Math.Clamp((s - distances[j]) / span, 0f, 1f) : 0f;
                _positions[i] = Vector3.Lerp(dense[j], dense[j + 1], t);
                _halfWidths[i] = denseWidths[j] + (denseWidths[j + 1] - denseWidths[j]) * t;
            }

            _tangents = new Vector3[samples];
            for (var i = 0; i < samples; i++)
                _tangents[i] = Vector3.Normalize(_positions[Next(i)] - _positions[Previous(i)]);

            _curvatures = new float[samples];
            for (var i = 0; i < samples; i++)
            {
                var previous = Previous(i);
                var next = Next(i);
                var distance = _step * (previous == i || next == i ? 1 : 2);
                var turn = (_tangents[next] - _tangents[previous]) / distance;
                _curvatures[i] = Vector3.Dot(turn, RightOf(_tangents[i], out _));
            }
        }

        /// <summary>The frame at distance s. A closed path wraps s; an open one clamps it.</summary>
        public TrackFrame Sample(float s)
        {
            s = Closed ? Wrap(s) : Math.Clamp(s, 0f, Length);
            var lastStart = Closed ? _positions.Length - 1 : _positions.Length - 2;
            var i = Math.Min((int)(s / _step), lastStart);
            var next = Next(i);
            var t = Math.Clamp(s / _step - i, 0f, 1f);

            var forward = Vector3.Normalize(Vector3.Lerp(_tangents[i], _tangents[next], t));
            var right = RightOf(forward, out var up);
            return new TrackFrame(
                Vector3.Lerp(_positions[i], _positions[next], t),
                forward, right, up,
                _curvatures[i] + (_curvatures[next] - _curvatures[i]) * t,
                _halfWidths[i] + (_halfWidths[next] - _halfWidths[i]) * t);
        }

        /// <summary>Brings any distance into [0, Length).</summary>
        internal float Wrap(float s)
        {
            var wrapped = s % Length;
            if (wrapped < 0f) wrapped += Length;
            // Adding Length to a tiny negative remainder can round up to Length itself.
            return wrapped < Length ? wrapped : 0f;
        }

        int Next(int i)
        {
            if (i + 1 < _positions.Length) return i + 1;
            return Closed ? 0 : i;
        }

        int Previous(int i)
        {
            if (i > 0) return i - 1;
            return Closed ? _positions.Length - 1 : i;
        }

        // World up, made perpendicular to forward: there is no banking.
        static Vector3 RightOf(Vector3 forward, out Vector3 up)
        {
            up = Vector3.Normalize(Vector3.UnitY - forward * Vector3.Dot(Vector3.UnitY, forward));
            return Vector3.Normalize(Vector3.Cross(up, forward));
        }

        static void Tessellate(IReadOnlyList<Vector3> points, IReadOnlyList<float> halfWidths,
            bool closed, float sampleSpacing,
            List<Vector3> dense, List<float> denseWidths, List<float> distances)
        {
            var count = points.Count;
            var segments = closed ? count : count - 1;
            var total = 0f;
            dense.Add(points[0]);
            denseWidths.Add(halfWidths[0]);
            distances.Add(0f);

            for (var i = 0; i < segments; i++)
            {
                var p1 = points[i];
                var p2 = points[(i + 1) % count];
                var chord = Vector3.Distance(p1, p2);
                if (!(chord > 0f))
                    throw new ArgumentException($"Control point {i} repeats the next one.", nameof(points));

                // Past the ends of an open path, mirror the neighbour through the end point.
                var p0 = closed || i > 0 ? points[(i - 1 + count) % count] : 2f * p1 - p2;
                var p3 = closed || i + 2 < count ? points[(i + 2) % count] : 2f * p2 - p1;

                var subdivisions = Math.Max(MinSubdivisions,
                    (int)MathF.Ceiling(chord / sampleSpacing * SubdivisionsPerSample));
                var startWidth = halfWidths[i];
                var endWidth = halfWidths[(i + 1) % count];
                var segmentStart = dense.Count;
                var segmentStartDistance = total;

                for (var k = 1; k <= subdivisions; k++)
                {
                    var point = CatmullRom(p0, p1, p2, p3, (float)k / subdivisions);
                    total += Vector3.Distance(dense[dense.Count - 1], point);
                    dense.Add(point);
                    distances.Add(total);
                }

                // Widths are linear in distance travelled, not in the spline parameter.
                var segmentLength = total - segmentStartDistance;
                for (var k = segmentStart; k < dense.Count; k++)
                {
                    var fraction = (distances[k] - segmentStartDistance) / segmentLength;
                    denseWidths.Add(startWidth + (endWidth - startWidth) * fraction);
                }
            }
        }

        // Centripetal Catmull-Rom (Barry-Goldman form) between p1 and p2; u runs 0..1.
        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            var t1 = MathF.Sqrt(Vector3.Distance(p0, p1));
            var t2 = t1 + MathF.Sqrt(Vector3.Distance(p1, p2));
            var t3 = t2 + MathF.Sqrt(Vector3.Distance(p2, p3));
            var t = t1 + (t2 - t1) * u;

            var a1 = Blend(p0, p1, 0f, t1, t);
            var a2 = Blend(p1, p2, t1, t2, t);
            var a3 = Blend(p2, p3, t2, t3, t);
            var b1 = Blend(a1, a2, 0f, t2, t);
            var b2 = Blend(a2, a3, t1, t3, t);
            return Blend(b1, b2, t1, t2, t);
        }

        static Vector3 Blend(Vector3 a, Vector3 b, float ta, float tb, float t)
        {
            return a * ((tb - t) / (tb - ta)) + b * ((t - ta) / (tb - ta));
        }
    }
}
