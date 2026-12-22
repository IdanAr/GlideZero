using System;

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

        // Steering
        const float SteerGain = 0.4f;
        const float SteerDamping = 0.15f;

        // Speed
        const float CornerLookAhead = 40f;
        const float BrakeOverFraction = 1.2f;
        const float CornerBrake = 0.3f;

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
        /// <summary>True when the last decision found no corner to ease off for.</summary>
        bool _cruise;
        float _brake;
        float _target;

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
                Boost(in r, track, ref input);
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
                input.Steer = Steer(0f, in r);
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

            input.Throttle = _cruise ? CruiseThrottle(sim, in r) : 0f;
            input.Brake = _brake;
            input.Steer = Steer(_target, in r);
            return true;
        }

        void Decide(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            // Speed: ease off for a corner that would push past the grip this rider dares.
            var demand = MaxCurvature(track, r.PathId, r.S, 0f, CornerLookAhead) * r.Speed * r.Speed;
            var limit = sim.Tuning(_index).MaxLateralAccel * _profile.CornerSafety;
            if (demand > limit)
            {
                _cruise = false;
                _brake = demand > limit * BrakeOverFraction ? CornerBrake : 0f;
            }
            else
            {
                _cruise = true;
                _brake = 0f;
            }

            var halfWidth = track.SampleRider(r.PathId, r.S).HalfWidth;
            var edge = MathF.Max(0f, halfWidth - EdgeMargin);

            var gate = r.PathId == 0 ? ShortcutAhead(track, r.S) : -1;
            if (gate >= 0 && _shortcutThisLap)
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
            return r.Speed < cap ? 1f : 0f;
        }

        static float Steer(float target, in RiderState r) =>
            Math.Clamp((target - r.Lateral) * SteerGain - r.LateralVelocity * SteerDamping, -1f, 1f);

        void Boost(in RiderState r, TrackDefinition track, ref RiderInput input)
        {
            // One press at a time: a press while boosting would spend the store at once.
            if (r.BoostStored >= MinBoostToPress && r.BoostActiveTimer <= 0f
                && IsStraight(track, r.PathId, r.S))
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

        /// <summary>The index of the shortcut whose gate is within the approach ahead on the main path, or -1.</summary>
        static int ShortcutAhead(TrackDefinition track, float s)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var ahead = track.Main.Wrap(track.Shortcuts[i].EntryS - s);
                if (ahead > 0f && ahead <= ShortcutApproach) return i;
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
