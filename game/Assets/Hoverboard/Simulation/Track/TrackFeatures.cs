using System;
using System.Numerics;

namespace Hoverboard.Simulation
{
    /// <summary>A jump wedge on the main path, rising from SStart to its lip at SLip.</summary>
    public readonly struct Ramp
    {
        public float SStart { get; }
        public float SLip { get; }
        public float LaunchAngleDeg { get; }
        public float LipHeight => (SLip - SStart) * MathF.Tan(LaunchAngleDeg * MathF.PI / 180f);

        public Ramp(float sStart, float sLip, float launchAngleDeg)
        {
            SStart = sStart;
            SLip = sLip;
            LaunchAngleDeg = launchAngleDeg;
        }
    }

    public readonly struct BoostPad
    {
        public float S { get; }
        public float Length { get; }
        public float LateralMin { get; }
        public float LateralMax { get; }

        public BoostPad(float s, float length, float lateralMin, float lateralMax)
        {
            S = s;
            Length = length;
            LateralMin = lateralMin;
            LateralMax = lateralMax;
        }
    }

    public readonly struct ItemBoxSlot
    {
        public float S { get; }
        public float Lateral { get; }

        public ItemBoxSlot(float s, float lateral)
        {
            S = s;
            Lateral = lateral;
        }
    }

    /// <summary>
    /// A straight side path leaving the main path at EntryS and rejoining it at ExitS.
    /// Its gate is on one side of the main path. The opening is the stretch of that side
    /// where the shortcut's road crosses the main path's edge: there is no wall there, and a
    /// rider who reaches the inner edge of the opening rides onto the shortcut. The view
    /// opens the wall over the same stretch.
    /// </summary>
    public sealed class Shortcut
    {
        /// <summary>Metres between the samples of the opening and of its inner edge.</summary>
        public const float OpeningStep = 0.25f;
        /// <summary>How far past the shortcut's road a wall must stand.</summary>
        public const float MouthClearance = 0.1f;
        /// <summary>
        /// How far inside the shortcut's road a rider who enters lands, and how far inside the
        /// main path's edge the inner edge stays at most: the shipped rider half width.
        /// </summary>
        public const float OpeningMargin = 0.5f;
        const float SearchBehind = 10f;
        const float SearchAhead = 60f;
        const float FallbackHalfLength = 1f;
        const float Parallel = 1e-5f;

        readonly float _lapLength;
        readonly float[] _innerEdge;
        readonly Vector3 _start;
        readonly Vector3 _forward;
        readonly Vector3 _right;

        public TrackPath Path { get; }
        public float EntryS { get; }
        public float ExitS { get; }
        public float GateLateralMin { get; }
        public float GateLateralMax { get; }
        public bool HasWalls { get; }

        /// <summary>+1 when the gate is right of the main centreline, -1 when it is left.</summary>
        public float Side { get; }
        /// <summary>Main-path distance where the opening starts, in [0, lap length).</summary>
        public float OpeningStartS { get; }
        public float OpeningLength { get; }

        public Shortcut(TrackPath main, TrackPath path, float entryS, float exitS,
            float gateLateralMin, float gateLateralMax, bool hasWalls)
        {
            if (main == null) throw new ArgumentNullException(nameof(main));
            Path = path ?? throw new ArgumentNullException(nameof(path));
            EntryS = entryS;
            ExitS = exitS;
            GateLateralMin = gateLateralMin;
            GateLateralMax = gateLateralMax;
            HasWalls = hasWalls;
            Side = gateLateralMin + gateLateralMax < 0f ? -1f : 1f;
            _lapLength = main.Length;

            var start = path.Sample(0f);
            _start = start.Position;
            _forward = start.Forward;
            _right = start.Right;

            var (from, to) = FindOpening(main);
            OpeningStartS = main.Closed ? main.Wrap(from) : from;
            OpeningLength = to - from;
            _innerEdge = new float[(int)MathF.Round(OpeningLength / OpeningStep) + 1];
            for (var k = 0; k < _innerEdge.Length; k++)
                _innerEdge[k] = InnerEdgeAt(main, from + k * OpeningStep);
        }

        /// <summary>True when main-path distance s is within the opening.</summary>
        public bool InOpening(float s) => Along(s) <= OpeningLength;

        /// <summary>
        /// How far toward the gate's side (Side × lateral) a main-path rider at s must be to enter.
        /// Only meaningful within the opening. It never goes below the gate's own inner edge, and
        /// a rider who enters there lands at least <see cref="OpeningMargin"/> inside the road.
        /// </summary>
        public float InnerEdge(float s)
        {
            var f = Math.Clamp(Along(s), 0f, OpeningLength) / OpeningStep;
            var i = Math.Min((int)f, _innerEdge.Length - 1);
            var next = Math.Min(i + 1, _innerEdge.Length - 1);
            return _innerEdge[i] + (_innerEdge[next] - _innerEdge[i]) * (f - i);
        }

        /// <summary>A world position as distance along the shortcut and signed offset right of it.</summary>
        public (float s, float lateral) Project(Vector3 world)
        {
            var offset = world - _start;
            return (Math.Clamp(Vector3.Dot(offset, _forward), 0f, Path.Length), Vector3.Dot(offset, _right));
        }

        /// <summary>Whether a point lies on the shortcut's road, seen from above, past its edge by up to the clearance.</summary>
        public bool OnRoad(Vector3 point)
        {
            var end = Path.Sample(Path.Length).Position;
            var along = Flat(end - _start);
            var offset = Flat(point - _start);
            var t = Vector3.Dot(offset, along) / along.LengthSquared();
            // The road ends square: nothing past either end is on it.
            if (t < 0f || t > 1f) return false;
            return (offset - along * t).Length() < Path.Sample(0f).HalfWidth + MouthClearance;
        }

        // Distance on from the opening's start, round the lap.
        float Along(float s)
        {
            var d = (s - OpeningStartS) % _lapLength;
            return d < 0f ? d + _lapLength : d;
        }

        /// <summary>
        /// The run of the gate-side edge that lies on the shortcut's road, the one nearest the
        /// gate, widened by a sample each way. Without one, a short stretch round EntryS.
        /// </summary>
        (float from, float to) FindOpening(TrackPath main)
        {
            var count = (int)((SearchBehind + SearchAhead) / OpeningStep) + 1;
            var bestFrom = float.NaN;
            var bestTo = float.NaN;
            var bestDistance = float.MaxValue;
            var runStart = float.NaN;
            for (var k = 0; k <= count; k++)
            {
                var s = EntryS - SearchBehind + k * OpeningStep;
                var on = k < count && OnRoad(EdgePoint(main, s));
                if (on && float.IsNaN(runStart)) runStart = s;
                if (on || float.IsNaN(runStart)) continue;

                var runEnd = s - OpeningStep;
                var distance = EntryS < runStart ? runStart - EntryS : EntryS > runEnd ? EntryS - runEnd : 0f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestFrom = runStart;
                    bestTo = runEnd;
                }
                runStart = float.NaN;
            }

            if (float.IsNaN(bestFrom)) return (EntryS - FallbackHalfLength, EntryS + FallbackHalfLength);
            return (bestFrom - OpeningStep, bestTo + OpeningStep);
        }

        Vector3 EdgePoint(TrackPath main, float s)
        {
            var frame = main.Sample(s);
            return frame.Position + frame.Right * (Side * frame.HalfWidth);
        }

        /// <summary>
        /// The least Side × lateral at main-path distance s from which a rider lands on the
        /// shortcut past its start and at least the margin inside its road, never below the
        /// gate's inner edge and never past the margin inside the main path's edge.
        /// </summary>
        float InnerEdgeAt(TrackPath main, float s)
        {
            var frame = main.Sample(s);
            var toward = frame.Right * Side;
            var offset = frame.Position - _start;
            var width = Path.Sample(0f).HalfWidth - OpeningMargin;
            var gateInner = Side > 0f ? GateLateralMin : -GateLateralMax;
            var wall = frame.HalfWidth - OpeningMargin;

            // Each condition is linear in u, the distance toward the gate's side.
            var lo = float.NegativeInfinity;
            var hi = float.PositiveInfinity;
            var possible = AtLeast(Vector3.Dot(offset, _forward), Vector3.Dot(toward, _forward), ref lo, ref hi);
            var cross = Vector3.Dot(offset, _right);
            var crossRate = Vector3.Dot(toward, _right);
            possible &= AtLeast(cross + width, crossRate, ref lo, ref hi);
            possible &= AtLeast(width - cross, -crossRate, ref lo, ref hi);

            var inner = MathF.Max(gateInner, lo);
            if (!possible || inner > hi) inner = wall;
            return MathF.Min(inner, wall);
        }

        /// <summary>Narrows [lo, hi] to where a + b·u is at least 0; false if that is nowhere.</summary>
        static bool AtLeast(float a, float b, ref float lo, ref float hi)
        {
            if (b > Parallel) lo = MathF.Max(lo, -a / b);
            else if (b < -Parallel) hi = MathF.Min(hi, -a / b);
            else return a >= 0f;
            return true;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.X, 0f, v.Z);
    }
}
