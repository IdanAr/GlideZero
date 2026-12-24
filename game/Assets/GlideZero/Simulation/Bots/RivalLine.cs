using System;
using System.Numerics;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The line round a street track: as smooth as the road allows, through the best gap of
    /// every row of obstacles that stand still; what moves is for the rider to dodge. Worked out
    /// once, when a race is set up.
    /// </summary>
    public sealed class RivalLine
    {
        const float Spacing = 3f;
        /// <summary>Metres the line keeps off walls and obstacles, past the rider's own half width.</summary>
        const float Clearance = 0.9f;
        /// <summary>Metres before and after an obstacle that the line is already past it.</summary>
        const float RowReach = 3f;
        /// <summary>It is smoothed at this many points' spacing first, then at half that, down to 1.</summary>
        const int CoarsestStride = 8;
        /// <summary>At most this many passes at each spacing; it stops once no point moves by Settled metres.</summary>
        const int MaxPasses = 1500;
        const float Settled = 0.0002f;
        /// <summary>Each pass moves a point this many times as far as asked, which settles far sooner. Below 2.</summary>
        const float Overshoot = 1.85f;
        /// <summary>How much the line prefers to be short over being smooth.</summary>
        const float ShortShare = 0.02f;
        const int MaxEdges = 16;
        /// <summary>Metres kept off a shortcut's opening, which a rider at its inner edge rides into,</summary>
        const float OpeningClearance = 1.2f;
        /// <summary>from this many metres before it.</summary>
        const float OpeningLead = 12f;

        readonly TrackPath _path;
        readonly float _step;
        readonly float[] _lateral;
        readonly float[] _curvature;
        readonly float[] _low;
        readonly float[] _high;

        public RivalLine(TrackDefinition track, TuningSet t)
        {
            _path = track.Main;
            var count = Math.Max(4, (int)MathF.Round(_path.Length / Spacing / CoarsestStride)) * CoarsestStride;
            _step = _path.Length / count;
            _lateral = new float[count];
            _curvature = new float[count];
            _low = new float[count];
            _high = new float[count];

            var frames = new TrackFrame[count];
            var keep = t.RiderHalfWidth + Clearance;
            for (var i = 0; i < count; i++)
            {
                frames[i] = _path.Sample(i * _step);
                _high[i] = frames[i].HalfWidth - keep;
                _low[i] = -_high[i];
            }

            // First with an empty road, then through the gap nearest to that line in each row.
            Smooth(frames);
            for (var i = 0; i < count; i++)
            {
                NarrowToAGap(track, i, frames[i].HalfWidth, keep);
                foreach (var shortcut in track.Shortcuts) KeepOut(shortcut, i);
            }
            for (var i = 0; i < count; i++) _lateral[i] = Math.Clamp(_lateral[i], _low[i], _high[i]);
            Smooth(frames);
            Measure(frames);
        }

        public float Lateral(float s) => At(_lateral, s);

        /// <summary>1/m, positive to the right, of the line itself.</summary>
        public float Curvature(float s) => At(_curvature, s);

        /// <summary>The slope of the line against the road: metres across for each metre along.</summary>
        public float Slope(float s) => (At(_lateral, s + _step) - At(_lateral, s - _step)) / (2f * _step);

        /// <summary>How far to either side a rider may be there, for the walls and the chosen gap.</summary>
        public float Low(float s) => Nearest(_low, s);

        public float High(float s) => Nearest(_high, s);

        float Nearest(float[] values, float s) => values[(int)MathF.Round(_path.Wrap(s) / _step) % values.Length];

        float At(float[] values, float s)
        {
            var at = _path.Wrap(s) / _step;
            var i = Math.Min((int)at, values.Length - 1);
            var next = (i + 1) % values.Length;
            return values[i] + (values[next] - values[i]) * (at - i);
        }

        static Vector3 Point(TrackFrame[] frames, float[] lateral, int i)
        {
            i = (i + frames.Length) % frames.Length;
            return frames[i].Position + frames[i].Right * lateral[i];
        }

        /// <summary>Moves each point across the road to where its neighbours bend the least.</summary>
        void Smooth(TrackFrame[] frames)
        {
            for (var stride = CoarsestStride; stride >= 1; stride /= 2)
            {
                var passes = 0;
                while (passes++ < MaxPasses && SmoothOnce(frames, stride) > Settled)
                {
                }
                if (stride > 1) Interpolate(stride);
            }
        }

        /// <summary>The points between two that were smoothed go evenly between them.</summary>
        void Interpolate(int stride)
        {
            for (var i = 0; i < _lateral.Length; i += stride)
            {
                var from = _lateral[i];
                var to = _lateral[(i + stride) % _lateral.Length];
                for (var k = 1; k < stride; k++)
                    _lateral[i + k] = Math.Clamp(from + (to - from) * k / stride, _low[i + k], _high[i + k]);
            }
        }

        /// <returns>The furthest any point moved, in metres.</returns>
        float SmoothOnce(TrackFrame[] frames, int stride)
        {
            var most = 0f;
            for (var i = 0; i < frames.Length; i += stride)
            {
                var near = Point(frames, _lateral, i - stride) + Point(frames, _lateral, i + stride);
                var far = Point(frames, _lateral, i - 2 * stride) + Point(frames, _lateral, i + 2 * stride);
                var smooth = (near * 4f - far) / 6f;
                var goal = smooth * (1f - ShortShare) + near * (0.5f * ShortShare);
                var lateral = Vector3.Dot(goal - frames[i].Position, frames[i].Right);
                var from = _lateral[i];
                _lateral[i] = Math.Clamp(from + (lateral - from) * Overshoot, _low[i], _high[i]);
                most = MathF.Max(most, MathF.Abs(_lateral[i] - from));
            }
            return most;
        }

        void NarrowToAGap(TrackDefinition track, int i, float halfWidth, float keep)
        {
            var s = i * _step;
            Span<float> edges = stackalloc float[MaxEdges];
            var n = 0;
            for (var k = 0; k < track.Obstacles.Count && n + 1 < MaxEdges; k++)
            {
                var o = track.Obstacles[k];
                if (o.IsTimed) continue;
                if (MathF.Abs(track.AlongFrom(o.S, s)) > o.HalfLength + RowReach) continue;
                // Kept in order across the road.
                var at = n;
                while (at > 0 && edges[at - 2] > o.Lateral - o.HalfWidth)
                {
                    edges[at] = edges[at - 2];
                    edges[at + 1] = edges[at - 1];
                    at -= 2;
                }
                edges[at] = o.Lateral - o.HalfWidth;
                edges[at + 1] = o.Lateral + o.HalfWidth;
                n += 2;
            }
            if (n == 0) return;

            var from = -halfWidth;
            var best = float.MaxValue;
            var line = _lateral[i];
            for (var k = 0; k <= n; k += 2)
            {
                var to = k < n ? edges[k] : halfWidth;
                var low = from + keep;
                var high = to - keep;
                var away = MathF.Max(MathF.Max(low - line, line - high), 0f);
                if (high >= low && away < best)
                {
                    best = away;
                    _low[i] = low;
                    _high[i] = high;
                }
                if (k < n) from = MathF.Max(from, edges[k + 1]);
            }
        }

        /// <summary>Keeps the points beside a shortcut's opening off it.</summary>
        void KeepOut(Shortcut shortcut, int i)
        {
            var edge = float.MaxValue;
            for (var d = -_step * 0.5f; d <= OpeningLead; d += Shortcut.OpeningStep)
            {
                var s = _path.Wrap(i * _step + d);
                if (shortcut.InOpening(s)) edge = MathF.Min(edge, shortcut.InnerEdge(s) - OpeningClearance);
            }
            if (edge == float.MaxValue) return;
            if (shortcut.Side > 0f) _high[i] = MathF.Max(_low[i], MathF.Min(_high[i], edge));
            else _low[i] = MathF.Min(_high[i], MathF.Max(_low[i], -edge));
        }

        void Measure(TrackFrame[] frames)
        {
            for (var i = 0; i < frames.Length; i++)
            {
                var before = Point(frames, _lateral, i) - Point(frames, _lateral, i - 1);
                var after = Point(frames, _lateral, i + 1) - Point(frames, _lateral, i);
                var turn = MathF.Atan2(before.Z * after.X - before.X * after.Z, before.X * after.X + before.Z * after.Z);
                _curvature[i] = turn / ((before.Length() + after.Length()) * 0.5f);
            }
        }
    }
}
