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
    /// A side path leaving the main path at EntryS and rejoining it at ExitS: straight, or
    /// a gentle curve.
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
        const int ProjectIterations = 8;
        /// <summary>Metres between the offsets tried, and the steps that refine one, for the inner edge.</summary>
        const float EdgeScanStep = 0.05f;
        const int EdgeRefineSteps = 12;

        readonly float _lapLength;
        readonly float[] _innerEdge;
        readonly Vector3 _start;
        readonly Vector3 _forward;
        readonly Vector3 _chord;
        readonly float _chordLengthSquared;
        readonly Vector3 _end;
        readonly Vector3 _endForward;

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
            var end = path.Sample(path.Length);
            _start = start.Position;
            _forward = start.Forward;
            _end = end.Position;
            _endForward = end.Forward;
            _chord = _end - _start;
            _chordLengthSquared = MathF.Max(_chord.LengthSquared(), 1e-6f);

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
            var (s, lateral, _) = Locate(world);
            return (s, lateral);
        }

        /// <summary>Whether a point lies on the shortcut's road, seen from above, past its edge by up to the clearance.</summary>
        public bool OnRoad(Vector3 point)
        {
            var (s, lateral, beyond) = Locate(point);
            // The road ends square: nothing past either end is on it.
            if (beyond != 0f) return false;
            return MathF.Abs(lateral) < Path.Sample(s).HalfWidth + MouthClearance;
        }

        /// <summary>
        /// The nearest point of the centreline, as S in [0, Length], the signed offset right of
        /// it, and how far past an end the point lies along the road there: below zero before
        /// the start, above zero past the end, else zero. Not for use per tick on many riders:
        /// a few samples of the path each.
        /// </summary>
        (float s, float lateral, float beyond) Locate(Vector3 world)
        {
            var t = Vector3.Dot(world - _start, _chord) / _chordLengthSquared;
            var s = Math.Clamp(t * Path.Length, 0f, Path.Length);
            var frame = Path.Sample(s);
            for (var k = 0; k < ProjectIterations; k++)
            {
                var step = Vector3.Dot(world - frame.Position, frame.Forward);
                var next = Math.Clamp(s + step, 0f, Path.Length);
                if (next == s) break;
                s = next;
                frame = Path.Sample(s);
            }

            var beyond = 0f;
            if (s <= 0f) beyond = MathF.Min(0f, Vector3.Dot(Flat(world - _start), Flat(_forward)));
            else if (s >= Path.Length) beyond = MathF.Max(0f, Vector3.Dot(Flat(world - _end), Flat(_endForward)));
            return (s, Vector3.Dot(world - frame.Position, frame.Right), beyond);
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
            var gateInner = Side > 0f ? GateLateralMin : -GateLateralMax;
            var wall = frame.HalfWidth - OpeningMargin;
            if (gateInner >= wall) return wall;

            bool Lands(float u)
            {
                var (at, lateral, beyond) = Locate(frame.Position + toward * u);
                return beyond == 0f && MathF.Abs(lateral) <= Path.Sample(at).HalfWidth - OpeningMargin;
            }

            if (Lands(gateInner)) return gateInner;
            // The first offset that lands, then the boundary between it and the last that doesn't.
            for (var u = gateInner + EdgeScanStep; u < wall + EdgeScanStep; u += EdgeScanStep)
            {
                var at = MathF.Min(u, wall);
                if (!Lands(at)) continue;
                var lo = at - EdgeScanStep;
                var hi = at;
                for (var k = 0; k < EdgeRefineSteps; k++)
                {
                    var mid = (lo + hi) * 0.5f;
                    if (Lands(mid)) hi = mid;
                    else lo = mid;
                }
                return hi;
            }
            return wall;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.X, 0f, v.Z);
    }
}
