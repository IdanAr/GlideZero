using System;
using System.Numerics;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// One computer rider. It reads the race through the public API, never changes it, and
    /// keeps all of its own state. Think runs once per tick and allocates nothing.
    /// </summary>
    public sealed class BotBrain
    {
        // Racing line
        const float LineAheadFrom = 10f;
        const float LineAheadTo = 30f;
        const float LineGain = 400f;
        const float LineMaxFraction = 0.6f;
        /// <summary>The target stays this far inside the edge: walls on the main path, a drop on a shortcut.</summary>
        const float EdgeMargin = 1f;
        const float WanderMinPeriod = 6f;
        const float WanderMaxPeriod = 12f;
        const float ShortcutApproach = 60f;
        /// <summary>How far outside a skipped shortcut's gate the line stays.</summary>
        const float GateClearance = 1.5f;

        // Steering: aim the board at the line a look-ahead away, turning with the track.
        const float LookAheadSeconds = 0.8f;
        /// <summary>How far off the wall, in metres, the board stays until the opening.</summary>
        const float OpeningClearance = 0.3f;
        /// <summary>About how far, in radians, the board has turned toward a shortcut as it crosses in.</summary>
        const float EntryHeading = 0.18f;
        /// <summary>About how far past the shortcut's centreline, in metres, the board crosses in.</summary>
        const float EntryLateral = 1.5f;
        /// <summary>From this many metres before a shortcut's end, the line moves to the outside of the turn out.</summary>
        const float ExitLineDistance = 50f;
        /// <summary>Metres off the shortcut's edge that line keeps.</summary>
        const float ExitLineClearance = 0.4f;
        /// <summary>Metres between the places tried, and the error allowed, in the search for the main road under a shortcut's end.</summary>
        const float MainSearchStep = 1f;
        const int ProjectIterations = 4;
        const float MinLookAhead = 6f;
        /// <summary>Rad/s of turn asked for per radian the board is off the wanted heading.</summary>
        const float HeadingGain = 4f;
        const float MaxLineHeading = 0.5f;
        const float MaxPursuitHeading = 1.1f;
        const float RecoverySteerGain = 0.5f;

        // Speed: brake early enough to be at each corner's speed when it comes.
        const float PlanAhead = 60f;
        /// <summary>The share of the grip a corner is planned at, leaving room to correct the line.</summary>
        const float CornerMargin = 0.85f;
        /// <summary>The share of the brakes the plan counts on, against the decision interval's delay.</summary>
        const float PlanBrakeFraction = 0.6f;
        const float BrakePerMetrePerSecond = 0.5f;
        /// <summary>Metres the exit from a shortcut leaves for turning onto the main path, inside the wall.</summary>
        const float ExitTurnMargin = 1f;

        // Boost and items
        const float StraightCurvature = 0.005f;
        const float StraightLookAhead = 40f;
        const float MinBoostToPress = 1f;
        const float ShockwaveReach = 12f;
        const float SlickReach = 20f;

        // Tricks
        const float TrickMargin = 0.05f;
        const int TrickOptions = 8;

        // Stuck recovery
        const float StuckSpeed = 2f;
        const float StuckSeconds = 1.5f;
        const float RecoverySeconds = 0.6f;

        const float SampleStep = 5f;
        const int RngWarmUp = 8;

        readonly int _index;
        readonly BotProfile _profile;
        readonly int _decisionTicks;
        readonly int _stuckTicksLimit;
        readonly int _recoveryTicksTotal;
        readonly float _wanderPeriod;
        readonly float _wanderPhase;

        // The loadout's tricks, shortest first. Filled on the first Think.
        readonly sbyte[] _optionSlot = new sbyte[TrickOptions];
        readonly bool[] _optionBig = new bool[TrickOptions];
        readonly float[] _optionSeconds = new float[TrickOptions];
        bool _optionsReady;

        SimRandom _rng;

        // Held between decisions
        int _ticksToDecision;
        /// <summary>The path the last decision was made on: a target across the main path means nothing on a shortcut.</summary>
        int _decisionPathId;
        /// <summary>The fastest this rider means to go now, for the corners coming.</summary>
        float _speedCap = float.MaxValue;
        float _target;
        /// <summary>The shortcut being ridden into from the main path, or -1.</summary>
        int _pursuit = -1;


        // Stuck recovery
        int _stuckTicks;
        int _recoveryTicks;

        // Tricks
        bool _windowHandled;
        sbyte _secondTapSlot = -1;

        // Items
        ItemType _lastHeld;
        bool _useItem;
        float _itemDelay;

        // Shortcut
        int _lap = 1;
        bool _shortcutThisLap;

        public BotBrain(int riderIndex, BotProfile profile, uint seed)
        {
            _index = riderIndex;
            _profile = profile;
            _rng = new SimRandom(seed);
            // Seeds of neighbouring bots differ in a few low bits, and xorshift's first
            // outputs from such seeds nearly match: skip them, or bots would wander alike.
            for (var k = 0; k < RngWarmUp; k++) _rng.NextUInt();
            _decisionTicks = Math.Max(1, Ticks(profile.DecisionInterval));
            _stuckTicksLimit = Ticks(StuckSeconds);
            _recoveryTicksTotal = Ticks(RecoverySeconds);
            _wanderPeriod = _rng.Range(WanderMinPeriod, WanderMaxPeriod);
            _wanderPhase = _rng.Range(0f, 2f * MathF.PI);
            // The race starts on lap 1.
            _shortcutThisLap = DrawShortcut();
        }

        public RiderInput Think(RaceSimulation sim)
        {
            if (sim == null) throw new ArgumentNullException(nameof(sim));
            if (sim.Phase != RacePhase.Racing) return RiderInput.Neutral;

            ref readonly var r = ref sim.Rider(_index);
            // The race coasts finished riders on its own.
            if (r.FinishTick >= 0) return RiderInput.Neutral;

            if (!_optionsReady) BuildTrickOptions(sim);
            TrackLap(sim);
            TrackItem(in r);

            // Presses are ignored now anyway; the stuck timer waits.
            if (r.IsIncapacitated)
            {
                // A big trick's second tap would be too late after this.
                _secondTapSlot = -1;
                return RiderInput.Neutral;
            }

            var input = RiderInput.Neutral;
            var track = sim.Config.Track;

            if (Drive(sim, in r, track, ref input))
            {
                Boost(sim, in r, track, ref input);
                Trick(sim, in r, track, ref input);
            }
            Item(sim, in r, track, ref input);
            return input;
        }

        /// <summary>Movement. False while recovering from being stuck.</summary>
        bool Drive(RaceSimulation sim, in RiderState r, TrackDefinition track, ref RiderInput input)
        {
            if (_recoveryTicks == 0)
            {
                _stuckTicks = MathF.Abs(r.Speed) < StuckSpeed ? _stuckTicks + 1 : 0;
                if (_stuckTicks >= _stuckTicksLimit)
                {
                    _stuckTicks = 0;
                    _recoveryTicks = _recoveryTicksTotal;
                }
            }

            if (_recoveryTicks > 0)
            {
                // The motor's sideways control doesn't depend on the direction of travel,
                // so steering toward the centreline is the same sign in reverse.
                _recoveryTicks--;
                input.Brake = 1f;
                input.Steer = Math.Clamp(-r.Lateral * RecoverySteerGain, -1f, 1f);
                // Decide afresh once recovered.
                if (_recoveryTicks == 0) _ticksToDecision = 0;
                _secondTapSlot = -1;
                return false;
            }

            // A new path needs a new decision now, not at the end of the interval.
            if (r.PathId != _decisionPathId) _ticksToDecision = 0;
            if (_ticksToDecision <= 0)
            {
                _decisionPathId = r.PathId;
                Decide(sim, in r, track);
                _ticksToDecision = _decisionTicks;
            }
            _ticksToDecision--;

            // The turns into and out of a shortcut come up fast: checked every tick.
            var cap = MathF.Min(_speedCap, TurningCap(sim, in r, track));
            if (_pursuit >= 0 && r.PathId == 0) cap = MathF.Min(cap, EntryCap(sim, in r, track, track.Shortcuts[_pursuit]));
            if (r.PathId != 0) cap = MathF.Min(cap, ExitCap(sim, in r, track));
            input.Throttle = r.Speed < cap ? CruiseThrottle(sim, in r) : 0f;
            input.Brake = Math.Clamp((r.Speed - cap) * BrakePerMetrePerSecond, 0f, 1f);
            input.Steer = Steer(sim, in r, track);
            return true;
        }

        void Decide(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            _speedCap = SpeedCap(sim, in r, track);

            var halfWidth = track.SampleRider(r.PathId, r.S).HalfWidth;
            var edge = MathF.Max(0f, halfWidth - EdgeMargin);

            var gate = r.PathId == 0 ? ShortcutAhead(track, r.S) : -1;
            _pursuit = gate >= 0 && _shortcutThisLap ? gate : -1;
            if (_pursuit >= 0)
            {
                var shortcut = track.Shortcuts[gate];
                _target = Math.Clamp((shortcut.GateLateralMin + shortcut.GateLateralMax) * 0.5f, -edge, edge);
                return;
            }

            // Toward the inside of the coming turn, plus this rider's own wander.
            var curvature = MeanCurvature(track, r.PathId, r.S, LineAheadFrom, LineAheadTo);
            var line = Math.Clamp(curvature * LineGain, -LineMaxFraction, LineMaxFraction) * halfWidth;
            var wander = _profile.LineNoise
                * MathF.Sin(2f * MathF.PI * sim.RaceSeconds / _wanderPeriod + _wanderPhase);
            var target = line + wander;
            if (gate >= 0) target = AvoidGate(track.Shortcuts[gate], target);
            _target = Math.Clamp(target, -edge, edge);
            if (r.PathId != 0)
                _target = ExitLine(track, track.Shortcuts[r.PathId - 1], r.S,
                    halfWidth - sim.Config.Tuning.RiderHalfWidth - ExitLineClearance, _target);
        }

        /// <summary>
        /// The fastest speed from which every corner of the next stretch can still be braked
        /// for, at the share of the grip this rider dares.
        /// </summary>
        float SpeedCap(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            var limit = sim.Tuning(_index).MaxLateralAccel * _profile.CornerSafety * CornerMargin;
            var brake = sim.Config.Tuning.BrakeDecel * PlanBrakeFraction;
            var cap = float.MaxValue;
            var samples = (int)(PlanAhead / SampleStep);
            for (var k = 0; k <= samples; k++)
            {
                var d = k * SampleStep;
                var curvature = MathF.Abs(CurvatureAhead(track, r.PathId, r.S, d));
                if (curvature <= 0f) continue;
                cap = MathF.Min(cap, MathF.Sqrt(limit / curvature + 2f * brake * d));
            }
            return cap;
        }

        /// <summary>
        /// On a shortcut, its end is a corner too: the turn onto the main path there, across
        /// the main road's width.
        /// </summary>
        float ExitCap(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            var shortcut = track.Shortcuts[r.PathId - 1];
            var exit = track.Main.Sample(shortcut.ExitS);
            var turn = ExitTurn(track, shortcut);
            var bend = 1f - MathF.Cos(turn);
            if (bend <= 0f) return float.MaxValue;
            // The board comes out on the inside of the turn, as far across as the line there
            // holds it.
            var across = MathF.Max(0f, MathF.Sign(turn) * r.Lateral) * MathF.Cos(turn);
            var room = exit.HalfWidth - sim.Config.Tuning.RiderHalfWidth - ExitTurnMargin + across;
            var limit = sim.Tuning(_index).MaxLateralAccel * _profile.CornerSafety * CornerMargin;
            var brake = sim.Config.Tuning.BrakeDecel * PlanBrakeFraction;
            var left = MathF.Max(0f, shortcut.Path.Length - r.S);
            return MathF.Sqrt(limit * room / bend + 2f * brake * left);
        }

        /// <summary>
        /// The shortcut leaves the main path at an angle. The board crosses into it still
        /// turning, by about EntryHeading, and must finish the turn across the shortcut's width:
        /// a turn of radius v²/a by the rest of the angle moves it (v²/a)(1 − cos rest) across.
        /// </summary>
        float EntryCap(RaceSimulation sim, in RiderState r, TrackDefinition track, Shortcut shortcut)
        {
            var entry = track.Main.Sample(shortcut.EntryS);
            var start = shortcut.Path.Sample(0f);
            var angle = MathF.Abs(MathF.Atan2(Vector3.Dot(start.Forward, entry.Right), Vector3.Dot(start.Forward, entry.Forward)));
            var bend = 1f - MathF.Cos(MathF.Max(0f, angle - EntryHeading));
            if (bend <= 0f) return float.MaxValue;
            var room = start.HalfWidth - sim.Config.Tuning.RiderHalfWidth + EntryLateral;
            var toGate = track.Main.Wrap(shortcut.EntryS - r.S);
            if (toGate > track.LapLength / 2f) toGate = 0f;
            var limit = sim.Tuning(_index).MaxLateralAccel * _profile.CornerSafety * CornerMargin;
            var brake = sim.Config.Tuning.BrakeDecel * PlanBrakeFraction;
            return MathF.Sqrt(limit * MathF.Max(room, 0.5f) / bend + 2f * brake * toGate);
        }

        /// <summary>
        /// While the board points toward an edge, the speed from which it can still turn back
        /// parallel before reaching it: a turn of radius v²/a moves it (v²/a)(1 − cos heading)
        /// across. Checked every tick, as the heading changes fast.
        /// </summary>
        float TurningCap(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            var bend = 1f - MathF.Cos(r.Heading);
            if (bend <= 0f || r.Speed <= 0f) return float.MaxValue;
            var side = MathF.Sign(r.Heading);
            var frame = track.SampleRider(r.PathId, r.S);
            var room = MathF.Max(0.1f, frame.HalfWidth - sim.Config.Tuning.RiderHalfWidth - side * r.Lateral);
            var limit = sim.Tuning(_index).MaxLateralAccel * CornerMargin;
            return MathF.Sqrt(limit * room / bend);
        }

        /// <summary>Curvature d metres on, past a shortcut's end onto the main path.</summary>
        static float CurvatureAhead(TrackDefinition track, int pathId, float s, float d)
        {
            if (pathId == 0) return track.Main.Sample(track.Main.Wrap(s + d)).Curvature;
            var shortcut = track.Shortcuts[pathId - 1];
            var past = s + d - shortcut.Path.Length;
            return past <= 0f
                ? shortcut.Path.Sample(s + d).Curvature
                : track.Main.Sample(track.Main.Wrap(shortcut.ExitS + past)).Curvature;
        }

        /// <summary>
        /// The turn, in radians and signed as curvature is, from a shortcut's end onto the main
        /// path.
        /// </summary>
        static float ExitTurn(TrackDefinition track, Shortcut shortcut)
        {
            var end = shortcut.Path.Sample(shortcut.Path.Length);
            var exit = track.Main.Sample(shortcut.ExitS);
            return MathF.Atan2(Vector3.Dot(exit.Forward, end.Right), Vector3.Dot(exit.Forward, end.Forward));
        }

        /// <summary>
        /// Near a shortcut's end, the inside of the turn onto the main path. The board keeps
        /// its heading through the corner, so it comes out pointing toward the outside, and from
        /// the inside it has the whole road to finish the turn across.
        /// </summary>
        static float ExitLine(TrackDefinition track, Shortcut shortcut, float s, float edge, float target)
        {
            if (shortcut.Path.Length - s > ExitLineDistance) return target;
            return MathF.Sign(ExitTurn(track, shortcut)) * edge;
        }

        /// <summary>
        /// On a lap that skips the shortcut, keeps the line out of its gate, on the side of the
        /// gate nearer the centreline: the line through a turn can otherwise drift into it.
        /// </summary>
        static float AvoidGate(Shortcut shortcut, float target)
        {
            if (shortcut.GateLateralMin > 0f) return MathF.Min(target, shortcut.GateLateralMin - GateClearance);
            if (shortcut.GateLateralMax < 0f) return MathF.Max(target, shortcut.GateLateralMax + GateClearance);
            return target;
        }

        /// <summary>
        /// Holds the profile's fraction of top speed: full throttle below the cap, a coast at
        /// or above it. The cap follows boosts and wobbles as the motor's own limit does. It
        /// is checked every tick, within the held decision to cruise, so that it holds the
        /// speed instead of overshooting by a decision interval's worth of acceleration.
        /// </summary>
        float CruiseThrottle(RaceSimulation sim, in RiderState r)
        {
            var t = sim.Config.Tuning;
            var cap = _profile.Throttle * sim.Tuning(_index).MaxSpeed;
            if (r.BoostActiveTimer > 0f) cap *= t.BoostSpeedMultiplier;
            if (r.WobbleTimer > 0f) cap *= t.WobbleSpeedFactor;
            return r.Speed < MathF.Min(cap, _speedCap) ? 1f : 0f;
        }

        /// <summary>
        /// Turns with the track's curvature, and toward the heading that would reach the line a
        /// look-ahead away, which damps the heading as the line comes near, and against the
        /// steering assist. Riding into a shortcut, it aims at a point that far along the
        /// shortcut instead.
        /// </summary>
        float Steer(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            var frame = track.SampleRider(r.PathId, r.S);
            var look = MathF.Max(MinLookAhead, MathF.Abs(r.Speed) * LookAheadSeconds);

            float wanted;
            var aim = default(Vector3);
            if (r.PathId != 0 && ExitPoint(track, track.Shortcuts[r.PathId - 1], r.S, look, out aim))
            {
                // Cutting the corner out over the main road, where it is underneath.
                var offset = aim - (frame.Position + frame.Right * r.Lateral);
                wanted = MathF.Atan2(Vector3.Dot(offset, frame.Right), Vector3.Dot(offset, frame.Forward));
                wanted = Math.Clamp(wanted, -MaxPursuitHeading, MaxPursuitHeading);
                wanted = HoldOnTheShortcut(sim, track, track.Shortcuts[r.PathId - 1], in r, in frame, wanted);
            }
            else if (_pursuit >= 0 && r.PathId == 0 && PursuitPoint(track, r.S, look, out aim))
            {
                var offset = aim - (frame.Position + frame.Right * r.Lateral);
                wanted = MathF.Atan2(Vector3.Dot(offset, frame.Right), Vector3.Dot(offset, frame.Forward));
                wanted = Math.Clamp(wanted, -MaxPursuitHeading, MaxPursuitHeading);
                wanted = HoldOffTheWall(track, in r, frame.HalfWidth - sim.Config.Tuning.RiderHalfWidth, wanted);
            }
            else
            {
                wanted = Math.Clamp(MathF.Atan2(_target - r.Lateral, look), -MaxLineHeading, MaxLineHeading);
            }
            // Going backwards, the board points the other way from where it goes.
            if (r.Speed < 0f) wanted = -wanted;

            // The steering assist pulls the heading back toward the road's: turning against it
            // as well leaves the heading to this controller.
            var turn = frame.Curvature * RiderMotor.AlongSpeed(in r, frame.Curvature)
                + (wanted - r.Heading) * HeadingGain
                + RiderMotor.AssistRate(in r, sim.Config.Tuning) * r.Heading;
            var tune = sim.Tuning(_index);
            var full = RiderMotor.FullSteerRate(in r, in tune, sim.Config.Tuning);
            return full != 0f ? Math.Clamp(turn / full, -1f, 1f) : 0f;
        }

        /// <summary>
        /// Before the opening the wall is still there: the heading toward the gate side is
        /// held to one that reaches the edge no sooner than the opening does.
        /// </summary>
        float HoldOffTheWall(TrackDefinition track, in RiderState r, float edge, float wanted)
        {
            var shortcut = track.Shortcuts[_pursuit];
            var toOpening = track.Main.Wrap(shortcut.OpeningStartS - r.S);
            if (toOpening <= 0f || toOpening > track.LapLength / 2f) return wanted;
            var room = MathF.Max(0f, edge - OpeningClearance - shortcut.Side * r.Lateral);
            var most = MathF.Atan2(room, toOpening);
            return shortcut.Side > 0f ? MathF.Min(wanted, most) : MathF.Max(wanted, -most);
        }

        /// <summary>
        /// Where the cut toward the main path would cross the shortcut's edge with no main road
        /// underneath, the heading is held to one that reaches that edge only at the end.
        /// </summary>
        static float HoldOnTheShortcut(RaceSimulation sim, TrackDefinition track, Shortcut shortcut,
            in RiderState r, in TrackFrame frame, float wanted)
        {
            if (wanted == 0f) return wanted;
            var side = MathF.Sign(wanted);
            var room = MathF.Max(0f, frame.HalfWidth - side * r.Lateral);
            var toEnd = MathF.Max(0.1f, shortcut.Path.Length - r.S);
            var across = room / MathF.Tan(MathF.Abs(wanted));
            var riderHalfWidth = sim.Config.Tuning.RiderHalfWidth;
            // The first place on along the edge with the main road under it.
            for (var d = MathF.Min(across, toEnd); d < toEnd; d += MainSearchStep)
            {
                var crossing = frame.Position + frame.Forward * d + frame.Right * (side * frame.HalfWidth);
                if (!MainBeneath(track, shortcut, crossing, riderHalfWidth)) continue;
                return d <= across ? wanted : side * MathF.Atan2(room, d);
            }
            return side * MathF.Atan2(MathF.Max(0f, room - ExitLineClearance), toEnd);
        }

        /// <summary>Whether the main road is under a point near a shortcut's end.</summary>
        static bool MainBeneath(TrackDefinition track, Shortcut shortcut, Vector3 point, float riderHalfWidth)
        {
            var exit = track.Main.Sample(shortcut.ExitS);
            var s = shortcut.ExitS + Vector3.Dot(point - exit.Position, exit.Forward);
            var main = exit;
            for (var k = 0; k < ProjectIterations; k++)
            {
                main = track.Main.Sample(track.Main.Wrap(s));
                s += Vector3.Dot(point - main.Position, main.Forward);
            }
            var offset = point - main.Position;
            return MathF.Abs(Vector3.Dot(offset, main.Forward)) <= MainSearchStep
                && MathF.Abs(Vector3.Dot(offset, main.Right)) <= main.HalfWidth - riderHalfWidth;
        }

        /// <summary>
        /// Within a look-ahead of a shortcut's end, the point on the main path a look-ahead on.
        /// </summary>
        static bool ExitPoint(TrackDefinition track, Shortcut shortcut, float s, float look, out Vector3 aim)
        {
            var toEnd = shortcut.Path.Length - s;
            aim = default;
            if (toEnd > look) return false;
            aim = track.Main.Sample(track.Main.Wrap(shortcut.ExitS + look - toEnd)).Position;
            return true;
        }

        /// <summary>
        /// Within a look-ahead of the gate, the point a look-ahead on along the shortcut being
        /// ridden into. False further back, where the line to the gate is aimed for instead.
        /// </summary>
        bool PursuitPoint(TrackDefinition track, float s, float look, out Vector3 aim)
        {
            var shortcut = track.Shortcuts[_pursuit];
            var toGate = track.Main.Wrap(shortcut.EntryS - s);
            if (toGate > track.LapLength / 2f) toGate -= track.LapLength;
            aim = default;
            if (toGate > look) return false;
            aim = shortcut.Path.Sample(Math.Clamp(look - toGate, 0f, shortcut.Path.Length)).Position;
            return true;
        }

        void Boost(RaceSimulation sim, in RiderState r, TrackDefinition track, ref RiderInput input)
        {
            // One press at a time: a press while boosting would spend the store at once. Not
            // while a corner or a shortcut's turn ahead holds the speed down anyway.
            var boosted = sim.Tuning(_index).MaxSpeed * sim.Config.Tuning.BoostSpeedMultiplier;
            if (r.BoostStored >= MinBoostToPress && r.BoostActiveTimer <= 0f
                && IsStraight(track, r.PathId, r.S) && _speedCap >= boosted)
                input.Boost = true;
        }

        void Trick(RaceSimulation sim, in RiderState r, TrackDefinition track, ref RiderInput input)
        {
            if (_secondTapSlot >= 0)
            {
                // The second tap of a big trick, on the tick after the first.
                input.TrickSlot = _secondTapSlot;
                input.TrickTaps = 1;
                _secondTapSlot = -1;
                return;
            }

            if (!r.Trick.WindowOpen)
            {
                _windowHandled = false;
                return;
            }
            if (_windowHandled || r.Airborne || r.Trick.Slot >= 0) return;
            _windowHandled = true;

            var ramp = UpcomingRamp(track, r.S);
            if (ramp < 0) return;

            var air = RampMath.Airtime(r.Speed, track.Ramps[ramp], sim.Config.Tuning.Gravity);
            var fits = air + sim.Tuning(_index).LandingTolerance - TrickMargin;
            var choice = -1;
            for (var k = 0; k < TrickOptions; k++)
                if (_optionSeconds[k] <= fits) choice = k;

            var error = _rng.NextFloat() < _profile.TrickErrorChance;
            if (error) choice = Math.Min(choice + 1, TrickOptions - 1);
            if (choice < 0) return;

            input.TrickSlot = _optionSlot[choice];
            input.TrickTaps = 1;
            if (_optionBig[choice]) _secondTapSlot = _optionSlot[choice];
        }

        void Item(RaceSimulation sim, in RiderState r, TrackDefinition track, ref RiderInput input)
        {
            if (r.HeldItem == ItemType.None || !_useItem) return;
            if (r.HeldItem != ItemType.Shield && _itemDelay > 0f) return;

            bool use;
            switch (r.HeldItem)
            {
                case ItemType.Shockwave: use = AnyoneWithin(sim, in r, track, ShockwaveReach); break;
                case ItemType.Slick: use = AnyoneBehind(sim, in r, track, SlickReach); break;
                case ItemType.Boost: use = IsStraight(track, r.PathId, r.S); break;
                case ItemType.Shield: use = true; break;
                default: use = false; break;
            }
            input.UseItem = use;
        }

        /// <summary>Draws whether and when to use an item on the tick it is picked up.</summary>
        void TrackItem(in RiderState r)
        {
            if (_lastHeld == ItemType.None && r.HeldItem != ItemType.None)
            {
                _useItem = _rng.NextFloat() < _profile.ItemUseChance;
                _itemDelay = _rng.Range(0f, _profile.ItemMaxDelay);
            }
            else if (_itemDelay > 0f)
            {
                _itemDelay = MathF.Max(0f, _itemDelay - SimConstants.Dt);
            }
            _lastHeld = r.HeldItem;
        }

        /// <summary>Draws the shortcut decision again each time a new lap starts.</summary>
        void TrackLap(RaceSimulation sim)
        {
            var lap = sim.Lap(_index);
            if (lap <= _lap) return;
            _lap = lap;
            _shortcutThisLap = DrawShortcut();
        }

        bool DrawShortcut() => _rng.NextFloat() < _profile.ShortcutChance;

        /// <summary>The eight (slot, size) choices of the loadout, sorted by duration, ties in slot order.</summary>
        void BuildTrickOptions(RaceSimulation sim)
        {
            var loadout = sim.Config.Riders[_index].Loadout;
            var catalog = sim.Config.Tricks;
            var n = 0;
            for (var slot = 0; slot < loadout.Length; slot++)
            {
                var trick = catalog[loadout[slot]];
                Insert(ref n, (sbyte)slot, false, trick.SmallSeconds);
                Insert(ref n, (sbyte)slot, true, trick.BigSeconds);
            }
            _optionsReady = true;
        }

        void Insert(ref int n, sbyte slot, bool big, float seconds)
        {
            var at = n;
            while (at > 0 && _optionSeconds[at - 1] > seconds)
            {
                _optionSlot[at] = _optionSlot[at - 1];
                _optionBig[at] = _optionBig[at - 1];
                _optionSeconds[at] = _optionSeconds[at - 1];
                at--;
            }
            _optionSlot[at] = slot;
            _optionBig[at] = big;
            _optionSeconds[at] = seconds;
            n++;
        }

        bool AnyoneWithin(RaceSimulation sim, in RiderState r, TrackDefinition track, float reach)
        {
            var from = track.MainEquivalentS(r.PathId, r.S);
            for (var i = 0; i < sim.RiderCount; i++)
            {
                if (i == _index) continue;
                ref readonly var other = ref sim.Rider(i);
                var along = Shortest(track, track.MainEquivalentS(other.PathId, other.S) - from);
                var across = other.Lateral - r.Lateral;
                if (along * along + across * across <= reach * reach) return true;
            }
            return false;
        }

        bool AnyoneBehind(RaceSimulation sim, in RiderState r, TrackDefinition track, float reach)
        {
            var from = track.MainEquivalentS(r.PathId, r.S);
            for (var i = 0; i < sim.RiderCount; i++)
            {
                if (i == _index) continue;
                ref readonly var other = ref sim.Rider(i);
                var along = Shortest(track, track.MainEquivalentS(other.PathId, other.S) - from);
                if (along < 0f && along >= -reach) return true;
            }
            return false;
        }

        /// <summary>
        /// The index of the shortcut whose opening is within the approach ahead on the main
        /// path, or is being passed, or -1.
        /// </summary>
        static int ShortcutAhead(TrackDefinition track, float s)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var shortcut = track.Shortcuts[i];
                var toEnd = track.Main.Wrap(shortcut.OpeningStartS + shortcut.OpeningLength - s);
                if (toEnd > 0f && toEnd <= ShortcutApproach + shortcut.OpeningLength) return i;
            }
            return -1;
        }

        /// <summary>The ramp whose lip comes next along the main path, or -1.</summary>
        static int UpcomingRamp(TrackDefinition track, float s)
        {
            var best = -1;
            var bestAhead = float.MaxValue;
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ahead = track.Ramps[i].SLip - s;
                if (track.Main.Closed) ahead = track.Main.Wrap(ahead);
                if (ahead > 0f && ahead < bestAhead)
                {
                    best = i;
                    bestAhead = ahead;
                }
            }
            return best;
        }

        static bool IsStraight(TrackDefinition track, int pathId, float s) =>
            MaxCurvature(track, pathId, s, 0f, StraightLookAhead) < StraightCurvature;

        static float MeanCurvature(TrackDefinition track, int pathId, float s, float from, float to)
        {
            var samples = (int)MathF.Round((to - from) / SampleStep) + 1;
            var sum = 0f;
            for (var k = 0; k < samples; k++)
                sum += track.SampleRider(pathId, Ahead(track, pathId, s, from + k * SampleStep)).Curvature;
            return sum / samples;
        }

        static float MaxCurvature(TrackDefinition track, int pathId, float s, float from, float to)
        {
            var samples = (int)MathF.Round((to - from) / SampleStep) + 1;
            var max = 0f;
            for (var k = 0; k < samples; k++)
            {
                var curvature = track.SampleRider(pathId, Ahead(track, pathId, s, from + k * SampleStep)).Curvature;
                max = MathF.Max(max, MathF.Abs(curvature));
            }
            return max;
        }

        /// <summary>d metres on along the path: wrapped round the main lap, clamped to a shortcut's end.</summary>
        static float Ahead(TrackDefinition track, int pathId, float s, float d)
        {
            if (pathId == 0) return track.Main.Closed ? track.Main.Wrap(s + d) : s + d;
            return MathF.Min(s + d, track.Shortcuts[pathId - 1].Path.Length);
        }

        static float Shortest(TrackDefinition track, float delta)
        {
            delta = track.Main.Wrap(delta);
            return delta > track.LapLength / 2f ? delta - track.LapLength : delta;
        }

        static int Ticks(float seconds) => (int)MathF.Round(seconds * SimConstants.TickRate);
    }
}
