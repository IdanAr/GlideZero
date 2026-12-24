using System;
using System.Numerics;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The road as a street rival reads it ahead: its line round the lap or, when it takes a
    /// shortcut, over to that one's gate, along its middle, and out onto the line again. Worked
    /// out once, when a race is set up; reading it allocates nothing.
    /// </summary>
    public sealed class RivalRoute
    {
        /// <summary>Metres before a gate over which the line moves across to it.</summary>
        const float MoveOver = 40f;
        /// <summary>Metres kept off a shortcut's edge, which has no wall, past the rider's own half width.</summary>
        const float EdgeClearance = 0.5f;

        /// <summary>One place on the way, seen from the road the rider is on now.</summary>
        public readonly struct Place
        {
            public readonly float Lateral;
            /// <summary>Metres across for each metre along.</summary>
            public readonly float Slope;
            /// <summary>1/m, positive to the right.</summary>
            public readonly float Curvature;
            public readonly float Low;
            public readonly float High;

            public Place(float lateral, float slope, float curvature, float low, float high)
            {
                Lateral = lateral;
                Slope = slope;
                Curvature = curvature;
                Low = low;
                High = high;
            }
        }

        readonly TrackDefinition _track;
        readonly RivalLine _line;
        readonly float _keep;

        public RivalRoute(TrackDefinition track, TuningSet t)
        {
            _track = track ?? throw new ArgumentNullException(nameof(track));
            _line = new RivalLine(track, t);
            _keep = t.RiderHalfWidth + EdgeClearance;
        }

        /// <summary>The place so many metres on from s. taking is the index of the shortcut the rider is going for, or -1.</summary>
        public Place Ahead(int pathId, float s, float metres, int taking)
        {
            if (pathId != 0)
            {
                var on = _track.Shortcuts[pathId - 1];
                var past = s + metres - on.Path.Length;
                return past <= 0f ? Middle(on, MathF.Max(0f, s + metres)) : RunOut(on, past);
            }

            var at = _track.Main.Wrap(s + metres);
            if (taking >= 0)
            {
                var gate = _track.Shortcuts[taking];
                var past = _track.AlongFrom(gate.EntryS, at);
                if (past > 0f && past < gate.Path.Length) return ThroughTheGate(gate, at, past);
                if (past > -MoveOver && past <= 0f) return TowardTheGate(gate, at, -past);
            }
            return new Place(_line.Lateral(at), _line.Slope(at), _line.Curvature(at), _line.Low(at), _line.High(at));
        }

        /// <summary>The shortcut whose gate is within so many metres ahead, or whose opening s is still beside, or -1.</summary>
        public int GateAhead(float s, float metres)
        {
            for (var i = 0; i < _track.Shortcuts.Count; i++)
            {
                var gate = _track.Shortcuts[i];
                if (_track.AlongFrom(s, gate.EntryS) <= metres
                    && _track.AlongFrom(s, gate.OpeningStartS + gate.OpeningLength) >= 0f) return i;
            }
            return -1;
        }

        static float GateMiddle(Shortcut gate) => (gate.GateLateralMin + gate.GateLateralMax) * 0.5f;

        Place Middle(Shortcut on, float s)
        {
            var frame = on.Path.Sample(s);
            var room = MathF.Max(0f, frame.HalfWidth - _keep);
            return new Place(0f, 0f, frame.Curvature, -room, room);
        }

        /// <summary>On the main road past the shortcut's end, which joins it in the middle.</summary>
        Place RunOut(Shortcut on, float past)
        {
            var at = _track.Main.Wrap(on.ExitS + past);
            var turn = Turn(on.Path.Sample(on.Path.Length), _track.Main.Sample(on.ExitS));
            return new Place(_line.Lateral(at), MathF.Tan(turn + MathF.Atan(_line.Slope(at))), _line.Curvature(at),
                _line.Low(at), _line.High(at));
        }

        /// <summary>From its line evenly over to the middle of the gate.</summary>
        Place TowardTheGate(Shortcut gate, float at, float left)
        {
            var share = 1f - left / MoveOver;
            var line = _line.Lateral(at);
            var middle = GateMiddle(gate);
            var lateral = line + (middle - line) * share;
            return new Place(lateral,
                _line.Slope(at) * (1f - share) + (middle - line) / MoveOver,
                _line.Curvature(at) * (1f - share) + _track.Main.Sample(at).Curvature * share,
                MathF.Min(_line.Low(at), lateral), MathF.Max(_line.High(at), lateral));
        }

        /// <summary>On the shortcut, but still seen from the main road beside it.</summary>
        Place ThroughTheGate(Shortcut gate, float at, float past)
        {
            var beside = _track.Main.Sample(at);
            var on = gate.Path.Sample(past);
            var lateral = Vector3.Dot(on.Position - beside.Position, beside.Right);
            var room = MathF.Max(0f, on.HalfWidth - _keep);
            return new Place(lateral, MathF.Tan(Turn(in beside, in on)), on.Curvature, lateral - room, lateral + room);
        }

        /// <summary>The angle, + to the right, from one road's direction to another's.</summary>
        static float Turn(in TrackFrame from, in TrackFrame to) =>
            MathF.Atan2(Vector3.Dot(to.Forward, from.Right), Vector3.Dot(to.Forward, from.Forward));
    }
}
