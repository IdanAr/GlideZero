using System;
using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>
    /// One whole race, advanced a tick at a time. The same config and inputs always give the
    /// same race, and Step allocates nothing until the tick that builds the result.
    /// </summary>
    public sealed class RaceSimulation
    {
        const int EventCapacity = 128;
        const int ItemEventCapacity = 64;
        const float FinishedThrottle = 0.5f;
        /// <summary>How hard a finished rider steers back toward the track's direction, per radian off it.</summary>
        const float FinishedHeadingGain = 3f;
        const float BumpLateralSpeed = 2f;
        /// <summary>A rider this much higher than another passes over them.</summary>
        const float RiderHeight = 1.5f;
        /// <summary>Below this share of the touch being sideways, riders are nose to tail.</summary>
        const float SideBySideShare = 0.4f;
        /// <summary>How far short of a ramp lip or a shortcut mouth a bump leaves a rider.</summary>
        const float BumpStopShort = 0.01f;

        readonly TrackDefinition _track;
        readonly TuningSet _t;
        readonly TrickCatalog _tricks;

        // Per rider, in grid order
        readonly RiderState[] _riders;
        readonly RiderTuning[] _tunings;
        readonly int[][] _loadouts;
        readonly RiderInput[] _inputs;
        readonly bool[] _wasBoosting;

        readonly int[] _standings;
        readonly IReadOnlyList<int> _standingsView;
        readonly List<SimEvent> _events = new List<SimEvent>(EventCapacity);
        readonly IReadOnlyList<SimEvent> _eventsView;
        readonly List<(ItemHit hit, int rider, int other, ItemType item)> _itemEvents =
            new List<(ItemHit hit, int rider, int other, ItemType item)>(ItemEventCapacity);

        /// <summary>The number of the step that emits Go.</summary>
        readonly int _goTick;
        readonly int _finishTimeoutTicks;
        readonly int _timeAttackCapTicks;

        SimRandom _rng;
        int _firstFinishTick = -1;

        public RaceSimulation(RaceConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            config.Validate();

            Config = config;
            _track = config.Track;
            _t = config.Tuning;
            _tricks = config.Tricks;
            _rng = new SimRandom(config.Seed);
            Items = new ItemSystem(_track, _t, config.Mode == RaceMode.Solo);

            var count = config.Riders.Count;
            Obstacles = new ObstacleSystem(_track, _t, count);
            _riders = new RiderState[count];
            _tunings = new RiderTuning[count];
            _loadouts = new int[count][];
            _inputs = new RiderInput[count];
            _wasBoosting = new bool[count];
            _standings = new int[count];
            for (var i = 0; i < count; i++)
            {
                var entry = config.Riders[i];
                _riders[i] = RiderState.AtGrid(_track, i);
                _riders[i].Balance = StatModel.Clamp01(entry.Stats.Balance);
                _tunings[i] = StatModel.Derive(entry.Stats, entry.Board, _t);
                _loadouts[i] = (int[])entry.Loadout.Clone();
                _standings[i] = i;
            }
            _standingsView = Array.AsReadOnly(_standings);
            _eventsView = _events.AsReadOnly();

            _goTick = Ticks(_t.CountdownSeconds);
            _finishTimeoutTicks = Ticks(_t.FinishTimeoutSeconds);
            _timeAttackCapTicks = Ticks(_t.TimeAttackCapSeconds);
            Phase = _goTick > 0 ? RacePhase.Countdown : RacePhase.Racing;
        }

        public RaceConfig Config { get; }
        /// <summary>Completed steps.</summary>
        public int Tick { get; private set; }
        public RacePhase Phase { get; private set; }
        /// <summary>Seconds of racing since Go.</summary>
        public float RaceSeconds => SecondsSinceGo(Math.Max(Tick, _goTick));

        public int RiderCount => _riders.Length;
        public ref readonly RiderState Rider(int i) => ref _riders[i];
        public RiderTuning Tuning(int i) => _tunings[i];

        /// <summary>The lap the rider is on, counted from 1.</summary>
        public int Lap(int i) =>
            Math.Clamp((int)MathF.Floor(_riders[i].Progress / _track.LapLength) + 1, 1, _track.Laps);

        /// <summary>Rider indices, leader first.</summary>
        public IReadOnlyList<int> Standings => _standingsView;
        /// <summary>The rider a lightning ball of this one would fly at: one place ahead and still racing, or -1.</summary>
        public int OnePlaceAhead(int i) => ItemSystem.OnePlaceAhead(_riders, i, _standings);
        public ItemSystem Items { get; }
        public ObstacleSystem Obstacles { get; }
        /// <summary>What the last step did. The next step clears it.</summary>
        public IReadOnlyList<SimEvent> EventsThisTick => _eventsView;
        /// <summary>How long the rest still have to finish; null until the first has.</summary>
        public float? SecondsLeft => Config.Mode == RaceMode.Solo && _firstFinishTick >= 0
            ? Math.Max(0, _firstFinishTick + _finishTimeoutTicks - Tick) * SimConstants.Dt
            : (float?)null;
        /// <summary>Null until the race has finished.</summary>
        public RaceResult Result { get; private set; }

        /// <summary>For tests, which set up situations that take long to drive into.</summary>
        internal ref RiderState EditRider(int i) => ref _riders[i];

        /// <summary>Advances one tick of SimConstants.Dt. Does nothing once the race has finished.</summary>
        public void Step(ReadOnlySpan<RiderInput> inputs)
        {
            if (inputs.Length != _riders.Length)
                throw new ArgumentException(
                    $"Expected {_riders.Length} inputs, one per rider, not {inputs.Length}.", nameof(inputs));

            _events.Clear();
            if (Phase == RacePhase.Finished) return;

            Tick++;
            if (Phase == RacePhase.Countdown)
            {
                // Nobody moves, so the inputs don't matter.
                if (Tick >= _goTick)
                {
                    Phase = RacePhase.Racing;
                    _events.Add(new SimEvent(SimEventType.Go, -1));
                }
                return;
            }

            for (var i = 0; i < _riders.Length; i++)
            {
                _inputs[i] = _riders[i].FinishTick < 0 ? inputs[i].Sanitized() : CoastInput(in _riders[i], in _tunings[i]);
                _wasBoosting[i] = _riders[i].BoostActiveTimer > 0f;
                StepRider(i);
            }

            Obstacles.Step(_riders, _events, RaceSeconds);
            StepItems();

            // After the items, so that the Boost item counts too.
            for (var i = 0; i < _riders.Length; i++)
                if (!_wasBoosting[i] && _riders[i].BoostActiveTimer > 0f)
                    _events.Add(new SimEvent(SimEventType.BoostStarted, i));

            if (_t.HeavyHits) TouchRiders();
            else Bump();
            CountLapsAndFinishes();
            SortStandings();
            if (IsOver()) Finish();
        }

        /// <summary>A hash of everything that decides how the race goes on, to detect a replay drifting.</summary>
        public ulong ComputeHash()
        {
            var h = default(StateHash);
            h.Add(Tick);
            h.Add((int)Phase);
            h.Add(_rng.State);
            h.Add(_firstFinishTick);
            for (var i = 0; i < _riders.Length; i++) AddToHash(ref h, in _riders[i]);
            Items.AddToHash(ref h);
            Obstacles.AddToHash(ref h);
            return h.Value;
        }

        // Every field, in the order RiderState declares them.
        static void AddToHash(ref StateHash h, in RiderState r)
        {
            h.Add(r.PathId);
            h.Add(r.S);
            h.Add(r.Lateral);
            h.Add(r.LateralVelocity);
            h.Add(r.Heading);
            h.Add(r.Slip);
            h.Add((int)r.DriftSide);
            h.Add(r.DriftCharge);
            h.Add(r.DriftTurned);
            h.Add(r.DriftLetGo);
            h.Add(r.BrakeHeld);
            h.Add(r.KickWindow);
            h.Add(r.Straightening);
            h.Add(r.YawRate);
            h.Add(r.Speed);
            h.Add(r.Height);
            h.Add(r.VerticalVelocity);
            h.Add(r.Airborne);
            h.Add(r.Progress);
            h.Add(r.Balance);
            h.Add(r.CrashTimer);
            h.Add(r.WobbleTimer);
            h.Add(r.SpinTimer);
            h.Add(r.RespawnTimer);
            h.Add(r.StumbleTimer);
            h.Add(r.FallProtection);
            h.Add(r.ShovedTimer);
            h.Add(r.IceTimer);
            h.Add((int)r.IceSide);
            h.Add(r.WetTimer);
            h.Add(r.ShieldTimer);
            h.Add(r.ShockwaveTimer);
            h.Add(r.PerkProtection);
            h.Add(r.BoostStored);
            h.Add(r.BoostActiveTimer);
            h.Add((int)r.HeldItem);
            h.Add(r.ShieldUp);
            h.Add(r.Trick.WindowOpen);
            h.Add(r.Trick.WindowAfterLaunchLeft);
            h.Add((int)r.Trick.Slot);
            h.Add((int)r.Trick.Taps);
            h.Add(r.Trick.Performing);
            h.Add(r.Trick.TrickIndex);
            h.Add(r.Trick.IsBig);
            h.Add(r.Trick.Duration);
            h.Add(r.Trick.Elapsed);
            h.Add(r.WallContact);
            h.Add(r.FinishTick);
            h.Add(r.StuckTimer);
            h.Add(r.HighestLapIndex);
        }

        static int Ticks(float seconds) => (int)MathF.Round(seconds * SimConstants.TickRate);

        float SecondsSinceGo(int tick) => (tick - _goTick) * SimConstants.Dt;

        /// <summary>A finished rider rolls on along the track and uses nothing.</summary>
        RiderInput CoastInput(in RiderState r, in RiderTuning tune)
        {
            var input = RiderInput.Neutral;
            input.Throttle = FinishedThrottle;
            var curvature = _track.SampleRider(r.PathId, r.S).Curvature;
            var wanted = curvature * RiderMotor.AlongSpeed(in r, curvature) - r.Heading * FinishedHeadingGain;
            var full = RiderMotor.FullSteerRate(in r, in tune, _t);
            input.Steer = full != 0f ? Math.Clamp(wanted / full, -1f, 1f) : 0f;
            return input;
        }

        void StepRider(int i)
        {
            ref var r = ref _riders[i];
            const float dt = SimConstants.Dt;

            BoostSystem.PreMotor(ref r, in _inputs[i], _track, _t, dt);
            TrickSystem.PreMotor(ref r, in _inputs[i], _loadouts[i], _tricks, _track, _t, dt);
            var motor = RiderMotor.Step(ref r, in _inputs[i], in _tunings[i], _t, _track, dt);

            AddIf(motor, MotorEvents.Launched, SimEventType.Launched, i);
            AddIf(motor, MotorEvents.WallHit, SimEventType.WallHit, i);
            AddIf(motor, MotorEvents.Stumbled, SimEventType.Stumbled, i);
            AddIf(motor, MotorEvents.Fell, SimEventType.Fell, i);
            AddIf(motor, MotorEvents.EnteredShortcut, SimEventType.EnteredShortcut, i);
            AddIf(motor, MotorEvents.FellOff, SimEventType.FellOff, i);
            AddIf(motor, MotorEvents.Respawned, SimEventType.Respawned, i);

            AddIf(motor, MotorEvents.SlidOnIce, SimEventType.SlidOnIce, i);
            AddIf(motor, MotorEvents.HitWater, SimEventType.HitWater, i);

            AddIf(motor, MotorEvents.DriftStarted, SimEventType.DriftStarted, i);
            if ((motor & MotorEvents.DriftCharged) != 0)
                _events.Add(new SimEvent(SimEventType.DriftCharged, i, -1, SlideRules.ChargeLevel(in r, _t)));
            if ((motor & MotorEvents.DriftEnded) != 0)
                _events.Add(new SimEvent(SimEventType.DriftEnded, i, -1, SlideRules.LevelPaid(motor)));

            if ((motor & MotorEvents.Landed) == 0) return;

            // Landing resets the attempt, so read the trick first.
            var trick = r.Trick.TrickIndex;
            var outcome = TrickSystem.OnLanded(ref r, in _tunings[i], _t);
            if (outcome == TrickOutcome.Landed)
                _events.Add(new SimEvent(SimEventType.TrickLanded, i, -1, trick));
            else if (outcome == TrickOutcome.Crashed)
                _events.Add(new SimEvent(SimEventType.Crashed, i, -1, trick));
        }

        void AddIf(MotorEvents motor, MotorEvents flag, SimEventType type, int rider)
        {
            if ((motor & flag) != 0) _events.Add(new SimEvent(type, rider));
        }

        void StepItems()
        {
            _itemEvents.Clear();
            // The standings are still the previous tick's.
            Items.Step(_riders, _inputs, _standings, ref _rng, SimConstants.Dt, _itemEvents);

            for (var i = 0; i < _itemEvents.Count; i++)
            {
                var (hit, rider, other, item) = _itemEvents[i];
                _events.Add(new SimEvent(EventFor(hit), rider, other, (int)item));
            }
        }

        /// <summary>The event that tells of what an item did.</summary>
        public static SimEventType EventFor(ItemHit hit)
        {
            switch (hit)
            {
                case ItemHit.PickedUp: return SimEventType.ItemPicked;
                case ItemHit.Used: return SimEventType.ItemUsed;
                case ItemHit.ShieldBlocked: return SimEventType.ShieldBlocked;
                case ItemHit.Wobbled: return SimEventType.Wobbled;
                case ItemHit.SpunOut: return SimEventType.SpunOut;
                case ItemHit.ShockwaveFired: return SimEventType.ShockwaveFired;
                case ItemHit.Stumbled: return SimEventType.Stumbled;
                case ItemHit.LightningHit: return SimEventType.LightningHit;
                case ItemHit.LightningMissed: return SimEventType.LightningMissed;
                case ItemHit.DriftEnded: return SimEventType.DriftEnded;
                default: throw new ArgumentOutOfRangeException(nameof(hit));
            }
        }

        /// <summary>Pushes apart riders who overlap, pair by pair in index order.</summary>
        void Bump()
        {
            var apart = 2f * _t.BumpRadius;
            for (var i = 0; i < _riders.Length; i++)
            {
                for (var j = i + 1; j < _riders.Length; j++)
                {
                    ref var a = ref _riders[i];
                    ref var b = ref _riders[j];
                    if (a.PathId != b.PathId || a.RespawnTimer > 0f || b.RespawnTimer > 0f) continue;

                    var along = b.S - a.S;
                    if (a.PathId == 0)
                    {
                        along = _track.Main.Wrap(along);
                        if (along > _track.LapLength / 2f) along -= _track.LapLength;
                    }
                    var across = b.Lateral - a.Lateral;
                    var distance = MathF.Sqrt(along * along + across * across);
                    if (distance >= apart) continue;

                    // Riders exactly on top of each other part sideways, the lower index to the left.
                    var alongUnit = distance > 0f ? along / distance : 0f;
                    var acrossUnit = distance > 0f ? across / distance : 1f;
                    var push = (apart - distance) / 2f;
                    Shove(ref a, -alongUnit * push, -acrossUnit * push);
                    Shove(ref b, alongUnit * push, acrossUnit * push);

                    // A knock turns each board away from the other, once: boards already
                    // moving apart sideways, or at a standstill already pointing apart, aren't
                    // turned again on the ticks that follow.
                    var side = across < 0f ? -1f : 1f;
                    if ((RiderMotor.KnockSideways(in b) - RiderMotor.KnockSideways(in a)) * side > 0f) continue;
                    RiderMotor.Nudge(ref a, -side * BumpLateralSpeed, _t);
                    RiderMotor.Nudge(ref b, side * BumpLateralSpeed, _t);
                }
            }
        }

        /// <summary>
        /// The street rules: boards longer than they are wide touch, are kept apart, and may
        /// shove each other. A rider who is down or high above isn't in the way.
        /// </summary>
        void TouchRiders()
        {
            var length = 2f * _t.BumpRadius;
            var width = 2f * _t.BumpHalfWidth;
            for (var i = 0; i < _riders.Length; i++)
            {
                for (var j = i + 1; j < _riders.Length; j++)
                {
                    ref var a = ref _riders[i];
                    ref var b = ref _riders[j];
                    if (a.PathId != b.PathId || a.RespawnTimer > 0f || b.RespawnTimer > 0f
                        || a.CrashTimer > 0f || b.CrashTimer > 0f
                        || MathF.Abs(a.Height - b.Height) > RiderHeight) continue;

                    var along = b.S - a.S;
                    if (a.PathId == 0)
                    {
                        along = _track.Main.Wrap(along);
                        if (along > _track.LapLength / 2f) along -= _track.LapLength;
                    }
                    // Measured in touching distances: 1 is just touching.
                    along /= length;
                    var across = (b.Lateral - a.Lateral) / width;
                    var distance = MathF.Sqrt(along * along + across * across);
                    if (distance >= 1f) continue;

                    var alongUnit = distance > 0f ? along / distance : 0f;
                    var acrossUnit = distance > 0f ? across / distance : 1f;
                    var push = (1f - distance) / 2f;
                    Shove(ref a, -alongUnit * push * length, -acrossUnit * push * width);
                    Shove(ref b, alongUnit * push * length, acrossUnit * push * width);

                    // Nose to tail nobody is thrown sideways.
                    if (MathF.Abs(acrossUnit) < SideBySideShare) continue;
                    var driftA = a.DriftSide;
                    var driftB = b.DriftSide;
                    RiderContact.Resolve(ref a, ref b, MathF.Sign(acrossUnit), _t, out var loser);
                    if (loser >= 0)
                    {
                        var (down, up) = loser == 0 ? (i, j) : (j, i);
                        _events.Add(new SimEvent(SimEventType.Shoved, down, up));
                        _events.Add(new SimEvent(SimEventType.Stumbled, down, up));
                    }
                    if (driftA != 0 && a.DriftSide == 0) _events.Add(new SimEvent(SimEventType.DriftEnded, i));
                    if (driftB != 0 && b.DriftSide == 0) _events.Add(new SimEvent(SimEventType.DriftEnded, j));
                }
            }
        }

        void Shove(ref RiderState r, float along, float across)
        {
            r.Lateral += across;
            if (r.PathId == 0 && !r.Airborne) along = StopShortOfFeatures(r.S, along);
            if (along == 0f) return;

            var before = _track.MainEquivalentS(r.PathId, r.S);
            // As in the motor, the mouth of a shortcut can't be backed out of.
            r.S = r.PathId == 0 ? _track.Main.Wrap(r.S + along) : MathF.Max(0f, r.S + along);
            RiderMotor.AddProgress(ref r, _track, before);
            if (!r.Airborne) r.Height = _track.GroundHeight(r.PathId, r.S);
        }

        /// <summary>
        /// The motor only launches a rider when its own move crosses the lip. So a bump stops
        /// short of it and leaves that to the motor. A shortcut's opening is a stretch, not a
        /// line, so a bump can't carry a rider past it.
        /// </summary>
        float StopShortOfFeatures(float s, float along)
        {
            for (var i = 0; i < _track.Ramps.Count; i++)
                along = StopShort(s, along, _track.Ramps[i].SLip);
            return along;
        }

        /// <summary>A push along the main path, cut so that it doesn't carry s across the feature.</summary>
        float StopShort(float s, float along, float feature)
        {
            if (along > 0f)
            {
                var ahead = _track.Main.Wrap(feature - s);
                return ahead > 0f && ahead <= along ? MathF.Max(0f, ahead - BumpStopShort) : along;
            }

            var behind = _track.Main.Wrap(s - feature);
            return behind < -along ? -MathF.Max(0f, behind - BumpStopShort) : along;
        }

        void CountLapsAndFinishes()
        {
            var lapLength = _track.LapLength;
            for (var i = 0; i < _riders.Length; i++)
            {
                ref var r = ref _riders[i];
                if (r.FinishTick >= 0) continue;

                // Only a new highest lap counts, so reversing over the line gains nothing.
                var lap = (int)MathF.Floor(r.Progress / lapLength);
                if (lap > r.HighestLapIndex && lap < _track.Laps)
                {
                    r.HighestLapIndex = lap;
                    _events.Add(new SimEvent(SimEventType.LapCompleted, i, -1, lap + 1));
                }

                if (r.Progress >= _track.Laps * lapLength)
                {
                    r.FinishTick = Tick;
                    if (_firstFinishTick < 0) _firstFinishTick = Tick;
                    _events.Add(new SimEvent(SimEventType.Finished, i));
                    if (r.DriftSide != 0)
                    {
                        SlideRules.EndDrift(ref r, _t, paid: false);
                        _events.Add(new SimEvent(SimEventType.DriftEnded, i));
                    }
                }
            }
        }

        // An insertion sort: it allocates nothing, and the order rarely changes between ticks.
        void SortStandings()
        {
            for (var k = 1; k < _standings.Length; k++)
            {
                var rider = _standings[k];
                var at = k;
                while (at > 0 && IsAhead(rider, _standings[at - 1]))
                {
                    _standings[at] = _standings[at - 1];
                    at--;
                }
                _standings[at] = rider;
            }
        }

        /// <summary>Finishers first, by finishing time; then by progress. A tie goes to the lower index.</summary>
        bool IsAhead(int a, int b)
        {
            var finishA = _riders[a].FinishTick;
            var finishB = _riders[b].FinishTick;
            if (finishA >= 0 || finishB >= 0)
            {
                if (finishA < 0 || finishB < 0) return finishA >= 0;
                if (finishA != finishB) return finishA < finishB;
            }
            else if (_riders[a].Progress != _riders[b].Progress)
            {
                return _riders[a].Progress > _riders[b].Progress;
            }
            return a < b;
        }

        bool IsOver()
        {
            if (Config.Mode == RaceMode.TimeAttack && Tick >= _goTick + _timeAttackCapTicks) return true;
            if (Config.Mode == RaceMode.Solo && _firstFinishTick >= 0
                && Tick >= _firstFinishTick + _finishTimeoutTicks)
                return true;

            for (var i = 0; i < _riders.Length; i++)
                if (_riders[i].FinishTick < 0) return false;
            return true;
        }

        void Finish()
        {
            var order = new RiderResult[_riders.Length];
            for (var k = 0; k < order.Length; k++)
            {
                var i = _standings[k];
                var finishTick = _riders[i].FinishTick;
                var dnf = finishTick < 0;
                order[k] = new RiderResult(i, dnf, dnf ? 0f : SecondsSinceGo(finishTick),
                    _riders[i].Progress);
            }

            Result = new RaceResult(order);
            Phase = RacePhase.Finished;
            _events.Add(new SimEvent(SimEventType.RaceOver, -1));
        }
    }
}
