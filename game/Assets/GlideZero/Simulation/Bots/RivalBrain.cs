using System;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The computer rider of the street tracks. It aims the nose along its line, drifts round
    /// tight bends, goes round slower riders and shoves one who is next to a wall. It rides by
    /// the player's rules: all it does is fill in an input. Think runs once per tick and
    /// allocates nothing.
    /// </summary>
    public sealed class RivalBrain : IBrain
    {
        const float Degrees = 180f / MathF.PI;

        // The line
        const float WanderMinPeriod = 5f;
        const float WanderMaxPeriod = 9f;
        /// <summary>Seconds ahead the line is read: the board takes about that long to answer.</summary>
        const float LeadSeconds = 0.22f;
        /// <summary>Metres, at least, over which it comes back to its line, and seconds.</summary>
        const float LeastReturn = 8f;
        const float ReturnSeconds = 0.45f;
        const float MaxReturnDegrees = 35f;
        const float HeadingGain = 5f;
        const float NoseGain = 7f;

        // Speed
        const float PlanAhead = 50f;
        const float PlanStep = 4f;
        /// <summary>A bend tighter than this is one to be careful in.</summary>
        const float CarefulCurvature = 0.02f;
        const float PlanBrakeShare = 0.6f;
        const float BrakePerMetrePerSecond = 0.5f;

        // Drifting
        /// <summary>A bend is worth a drift when the line turns this far within DriftAhead metres.</summary>
        const float DriftBendDegrees = 70f;
        const float DriftAhead = 34f;
        const float DriftTurnStep = 2f;
        /// <summary>Degrees a second the line must already ask for: the drift starts there.</summary>
        const float DriftStartRate = 55f;
        /// <summary>And of those, the bend alone this many.</summary>
        const float DriftBendRate = 45f;
        /// <summary>It lets go when the line, a moment ahead, asks for less than this.</summary>
        const float DriftEndRate = 32f;
        const float DriftEndSeconds = 0.25f;
        /// <summary>It also lets go when it must turn back this fast: the drift has turned it too far.</summary>
        const float DriftTooFarRate = 40f;
        /// <summary>The share of the steer that kicks it stays under while it starts to brake.</summary>
        const float KickFreeShare = 0.95f;
        const float DriftHoldSteer = 0.06f;
        const float SecondsBetweenDrifts = 0.8f;

        // Other riders
        const float PassAhead = 14f;
        const float PassRoom = 2.6f;
        const float ShoveAlong = 2.2f;
        const float ShoveAcross = 4.5f;
        /// <summary>A rider with less room than this on the far side is worth a shove.</summary>
        const float ShoveRoom = 4f;
        const float ShoveDegrees = 24f;
        const float ShoveSeconds = 0.6f;
        const float ShoveRestSeconds = 2.5f;

        // Hazards that follow the race clock
        /// <summary>Metres ahead it looks for them: no further than the player sees.</summary>
        const float HazardAhead = 40f;
        /// <summary>Seconds it may be early or late at one.</summary>
        const float HazardMargin = 0.25f;
        const int HazardSamples = 5;
        const float HazardLeastSpeed = 8f;
        /// <summary>Metres it keeps from one, past its own half width: it swings about that far as it settles.</summary>
        const float HazardClearance = 0.7f;
        const int MostInARow = 4;
        /// <summary>It is beside its way through when this share of the metres to the hazard is left over.</summary>
        const float HazardReturnShare = 0.3f;

        // Boost and getting going again
        const float BoostStraight = 45f;
        const float BoostCurvature = 0.02f;
        const float StuckSpeed = 1.5f;
        const float StuckSeconds = 0.8f;
        const float BackSeconds = 0.5f;
        const float TrickErrorChance = 0.03f;
        const int RngWarmUp = 8;

        readonly int _index;
        readonly RivalProfile _profile;
        readonly RivalLine _line;
        readonly BotTricks _tricks;
        readonly int _reactionTicks;
        readonly float _wanderPeriod;
        readonly float _wanderPhase;
        SimRandom _rng;

        // Held between looks at the road
        int _ticksToLook;
        float _offset;
        float _speedCap = float.MaxValue;
        bool _driftWanted;
        bool _drawn;
        /// <summary>Where across the road it passes the next hazard, NaN when none is near, and where that one is.</summary>
        float _passAt = float.NaN;
        float _passS;

        float _driftRest;
        float _shoveTimer;
        float _shoveRest;
        int _shoveSide;
        float _stuck;
        float _back;

        public RivalBrain(int riderIndex, RivalProfile profile, uint seed, RivalLine line)
        {
            _index = riderIndex;
            _profile = profile;
            _line = line ?? throw new ArgumentNullException(nameof(line));
            _tricks = new BotTricks(riderIndex, TrickErrorChance);
            _rng = new SimRandom(seed);
            for (var k = 0; k < RngWarmUp; k++) _rng.NextUInt();
            _reactionTicks = Math.Max(1, (int)MathF.Round(profile.ReactionSeconds * SimConstants.TickRate));
            _wanderPeriod = _rng.Range(WanderMinPeriod, WanderMaxPeriod);
            _wanderPhase = _rng.Range(0f, 2f * MathF.PI);
        }

        public RiderInput Think(RaceSimulation sim)
        {
            if (sim == null) throw new ArgumentNullException(nameof(sim));
            ref readonly var r = ref sim.Rider(_index);
            if (sim.Phase != RacePhase.Racing || r.FinishTick >= 0) return RiderInput.Neutral;

            _tricks.Prepare(sim);
            CountDown();
            var input = RiderInput.Neutral;
            if (r.IsIncapacitated)
            {
                _tricks.Forget();
                _shoveTimer = 0f;
                return input;
            }
            if (BackOut(in r, ref input)) return input;

            var track = sim.Config.Track;
            if (--_ticksToLook <= 0)
            {
                _ticksToLook = _reactionTicks;
                Look(sim, in r, track);
            }
            Ride(sim, in r, track, ref input);
            Boost(in r, ref input);
            _tricks.Think(sim, in r, track, ref _rng, ref input);
            return input;
        }

        void CountDown()
        {
            _driftRest = SimConstants.CountDown(_driftRest, SimConstants.Dt);
            _shoveTimer = SimConstants.CountDown(_shoveTimer, SimConstants.Dt);
            _shoveRest = SimConstants.CountDown(_shoveRest, SimConstants.Dt);
        }

        /// <summary>Stopped against something, it backs off a little.</summary>
        bool BackOut(in RiderState r, ref RiderInput input)
        {
            _stuck = MathF.Abs(r.Speed) < StuckSpeed ? _stuck + SimConstants.Dt : 0f;
            if (_stuck >= StuckSeconds)
            {
                _stuck = 0f;
                _back = BackSeconds;
            }
            if (_back <= 0f) return false;
            _back = SimConstants.CountDown(_back, SimConstants.Dt);
            input.Brake = 1f;
            return true;
        }

        /// <summary>What it decides, as often as it reacts: how fast, where across the road, and whom to shove.</summary>
        void Look(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            _speedCap = SpeedCap(sim, in r);
            _offset = _profile.LineNoise * MathF.Sin(2f * MathF.PI * sim.RaceSeconds / _wanderPeriod + _wanderPhase);

            var bends = MathF.Abs(TurnAhead(r.S, DriftAhead)) * Degrees >= DriftBendDegrees;
            // Drawn once for each bend.
            if (!bends) _driftWanted = false;
            else if (!_drawn) _driftWanted = _rng.NextFloat() < _profile.DriftChance;
            _drawn = bends;

            for (var i = 0; i < sim.RiderCount; i++)
            {
                if (i == _index) continue;
                ref readonly var other = ref sim.Rider(i);
                if (other.PathId != r.PathId || other.IsIncapacitated || other.FinishTick >= 0) continue;
                var along = track.AlongFrom(r.S, other.S);
                var across = other.Lateral - r.Lateral;
                if (MathF.Abs(along) < ShoveAlong && MathF.Abs(across) < ShoveAcross) ConsiderShove(in r, in other, across);
                else if (along > 0f && along < PassAhead && other.Speed < r.Speed) GoRound(in r, in other, along);
            }
            DodgeHazards(sim, in r, track);
        }

        /// <summary>
        /// Picks the nearest way past the next row of lasers and barriers, as it will be when the
        /// rider gets there. It keeps to the one it picked before for as long as that is free.
        /// </summary>
        void DodgeHazards(RaceSimulation sim, in RiderState r, TrackDefinition track)
        {
            var next = -1;
            var along = HazardAhead;
            for (var k = 0; k < track.Obstacles.Count; k++)
            {
                if (!track.Obstacles[k].IsTimed) continue;
                var d = track.AlongFrom(r.S, track.Obstacles[k].S);
                if (d < 0f || d >= along) continue;
                along = d;
                next = k;
            }
            if (next < 0 || r.PathId != 0)
            {
                _passAt = float.NaN;
                return;
            }

            var s = track.Obstacles[next].S;
            var there = sim.RaceSeconds + along / MathF.Max(HazardLeastSpeed, r.Speed);
            var keep = sim.Config.Tuning.RiderHalfWidth + HazardClearance;
            Span<float> from = stackalloc float[MostInARow];
            Span<float> to = stackalloc float[MostInARow];
            var n = 0;
            for (var k = next; k < track.Obstacles.Count && n < MostInARow; k++)
            {
                var o = track.Obstacles[k];
                if (!o.IsTimed || o.S != s) continue;
                from[n] = float.MaxValue;
                to[n] = float.MinValue;
                for (var i = 0; i < HazardSamples; i++)
                {
                    var time = MathF.Max(0f, there + HazardMargin * (2f * i / (HazardSamples - 1) - 1f));
                    if (!o.IsOn(time)) continue;
                    var lateral = o.At(time).Lateral;
                    from[n] = MathF.Min(from[n], lateral - o.HalfWidth - keep);
                    to[n] = MathF.Max(to[n], lateral + o.HalfWidth + keep);
                }
                if (from[n] < to[n]) n++;
            }

            // Straight on if that is free, or else just past one side of one of them.
            var goal = _line.Lateral(s) + _offset;
            if (!float.IsNaN(_passAt) && _passS == s) goal = _passAt;
            goal = Math.Clamp(goal, _line.Low(s), _line.High(s));
            var best = float.NaN;
            for (var c = -1; c < 2 * n; c++)
            {
                var place = c < 0 ? goal : c % 2 == 0 ? from[c / 2] : to[c / 2];
                if (c >= 0 && (place < _line.Low(s) || place > _line.High(s))) continue;
                var free = true;
                for (var k = 0; k < n; k++) free &= place <= from[k] || place >= to[k];
                if (free && !(MathF.Abs(place - goal) >= MathF.Abs(best - goal))) best = place;
            }
            _passAt = float.IsNaN(best) ? goal : best;
            _passS = s;
        }

        /// <summary>The fastest from which every bend of the line ahead can still be braked for.</summary>
        float SpeedCap(RaceSimulation sim, in RiderState r)
        {
            var t = sim.Config.Tuning;
            var drifts = t.KickDrift && (r.DriftSide != 0 || _driftWanted);
            var rate = (drifts ? t.DriftTightTurnDegrees / Degrees : sim.Tuning(_index).MaxLateralAccel / sim.Tuning(_index).MaxSpeed)
                * _profile.CornerShare;
            // Whoever is unsure of a bend slows for it, whatever the board could do: squared, as
            // the pull of a bend grows with the square of the speed.
            var careful = _profile.CornerShare < 1f
                ? sim.Tuning(_index).MaxSpeed * _profile.CornerShare * _profile.CornerShare
                : float.MaxValue;
            var cap = float.MaxValue;
            for (var d = 0f; d <= PlanAhead; d += PlanStep)
            {
                var curvature = MathF.Abs(_line.Curvature(r.S + d));
                if (curvature < 0.01f) continue;
                var v = rate / curvature;
                if (curvature > CarefulCurvature) v = MathF.Min(v, careful);
                cap = MathF.Min(cap, MathF.Sqrt(v * v + 2f * t.BrakeDecel * PlanBrakeShare * d));
            }
            return cap;
        }

        /// <summary>Radians the line turns over the metres ahead.</summary>
        float TurnAhead(float s, float metres)
        {
            var turn = 0f;
            for (var d = 0f; d < metres; d += DriftTurnStep) turn += _line.Curvature(s + d) * DriftTurnStep;
            return turn;
        }

        void ConsiderShove(in RiderState r, in RiderState other, float across)
        {
            if (_shoveRest > 0f || r.Airborne || other.Airborne || other.ShovedTimer > 0f || r.StumbleTimer > 0f) return;
            var side = across < 0f ? -1 : 1;
            var room = side > 0 ? _line.High(other.S) - other.Lateral : other.Lateral - _line.Low(other.S);
            if (room > ShoveRoom) return;
            // One draw for each chance.
            _shoveRest = ShoveRestSeconds;
            if (_rng.NextFloat() >= _profile.ShoveChance) return;
            _shoveTimer = ShoveSeconds;
            _shoveSide = side;
        }

        /// <summary>Moves the line beside a slower rider, to the side with more room.</summary>
        void GoRound(in RiderState r, in RiderState other, float along)
        {
            var s = r.S + along;
            var line = _line.Lateral(s) + _offset;
            if (MathF.Abs(line - other.Lateral) >= PassRoom) return;
            var right = _line.High(s) - other.Lateral;
            var left = other.Lateral - _line.Low(s);
            _offset += other.Lateral + (right > left ? PassRoom : -PassRoom) - line;
        }

        void Ride(RaceSimulation sim, in RiderState r, TrackDefinition track, ref RiderInput input)
        {
            var t = sim.Config.Tuning;
            input.Throttle = r.Speed < _speedCap ? 1f : 0f;
            input.Brake = Math.Clamp((r.Speed - _speedCap) * BrakePerMetrePerSecond, 0f, 1f);

            var along = MathF.Max(0f, r.Speed) * LeadSeconds;
            var ahead = r.S + along;
            var goal = Math.Clamp(_line.Lateral(ahead) + _offset, _line.Low(ahead), _line.High(ahead));
            goal = Math.Clamp(goal, _line.Low(r.S), _line.High(r.S));
            var back = MathF.Max(LeastReturn, r.Speed * ReturnSeconds);
            var bend = _line.Curvature(ahead);
            var turn = MathF.Atan(_line.Slope(ahead));
            // On the way past a hazard it keeps to one place across the road, not to the line.
            var left = float.IsNaN(_passAt) ? -1f : track.AlongFrom(r.S, _passS);
            if (left > 0f)
            {
                goal = Math.Clamp(_passAt, _line.Low(r.S), _line.High(r.S));
                back = MathF.Max(LeastReturn, MathF.Min(back, left * HazardReturnShare));
                bend = track.Main.Sample(track.Main.Wrap(ahead)).Curvature;
                turn = 0f;
            }
            var most = MaxReturnDegrees / Degrees;
            // From where it will be by then: as it is going, or, sliding round a bend, along the line.
            var slope = r.DriftSide != 0 ? _line.Slope(r.S) : MathF.Tan(r.Heading);
            var off = goal - (r.Lateral + slope * along);
            var heading = turn + Math.Clamp(MathF.Atan(off / back), -most, most);
            if (_shoveTimer > 0f && !r.Airborne) heading = _shoveSide * ShoveDegrees / Degrees;

            // Rad/s the travel should turn at, in the world.
            var rate = bend * r.Speed + (heading - r.Heading) * HeadingGain;

            if (r.DriftSide != 0)
            {
                HoldDrift(in r, rate, t, ref input);
                return;
            }
            if (StartDrift(in r, rate, t, ref input)) return;

            // The travel follows the nose, so the nose leads by what this turn needs.
            var lead = Math.Clamp(rate * t.SlipCatchUpSeconds, -t.MaxSlipDegrees / Degrees, t.MaxSlipDegrees / Degrees);
            // After a drift the nose comes back by itself.
            var yaw = r.Straightening ? rate : rate + (lead - r.Slip) * NoseGain;
            var tune = sim.Tuning(_index);
            var full = RiderMotor.FullSteerRate(in r, in tune, t);
            input.Steer = full != 0f ? Math.Clamp(yaw / full, -1f, 1f) : 0f;
            AvoidAKick(in r, t, ref input);
        }

        /// <summary>Braking while steering kicks the board into a drift: when none is wanted, it coasts instead.</summary>
        static void AvoidAKick(in RiderState r, TuningSet t, ref RiderInput input)
        {
            if (!t.KickDrift) return;
            if (r.BrakeHeld == 0f && MathF.Abs(input.Steer) >= t.KickSteer * 0.5f) input.Brake = 0f;
            else if (input.Brake > 0f && r.BrakeHeld <= t.KickSeconds)
                input.Steer = Math.Clamp(input.Steer, -KickFreeShare * t.KickSteer, KickFreeShare * t.KickSteer);
        }

        bool StartDrift(in RiderState r, float rate, TuningSet t, ref RiderInput input)
        {
            if (!t.KickDrift || !_driftWanted || !_drawn || _driftRest > 0f || _shoveTimer > 0f || r.Airborne
                || r.StumbleTimer > 0f || r.Speed < t.DriftMinSpeed || r.BrakeHeld > 0f) return false;
            var turn = TurnAhead(r.S, DriftAhead);
            var side = MathF.Sign(turn);
            // Both to get back to the line and for the bend itself: begun on the straight, a
            // drift would turn it into the inner wall.
            var bend = _line.Curvature(r.S + r.Speed * LeadSeconds) * r.Speed;
            if (rate * side * Degrees < DriftStartRate || bend * side * Degrees < DriftBendRate) return false;
            input.Steer = side;
            input.Brake = 1f;
            _driftRest = SecondsBetweenDrifts;
            _driftWanted = false;
            return true;
        }

        void HoldDrift(in RiderState r, float rate, TuningSet t, ref RiderInput input)
        {
            input.Brake = 0f;
            _driftRest = SecondsBetweenDrifts;
            var side = r.DriftSide;
            var soon = _line.Curvature(r.S + r.Speed * (LeadSeconds + DriftEndSeconds)) * r.Speed * side * Degrees;
            var needed = rate * side * Degrees;
            // A touch the other way ends it at once.
            if (soon < DriftEndRate && needed < t.DriftWideTurnDegrees || needed < -DriftTooFarRate)
            {
                input.Steer = -side * DriftHoldSteer;
                return;
            }
            var share = (needed - t.DriftWideTurnDegrees) / (t.DriftTightTurnDegrees - t.DriftWideTurnDegrees);
            input.Steer = side * Math.Clamp(share, DriftHoldSteer, 1f);
        }

        void Boost(in RiderState r, ref RiderInput input)
        {
            if (r.BoostStored < 1f || r.BoostActiveTimer > 0f || r.Airborne || r.DriftSide != 0) return;
            for (var d = 0f; d <= BoostStraight; d += PlanStep)
                if (MathF.Abs(_line.Curvature(r.S + d)) > BoostCurvature) return;
            input.Boost = true;
        }
    }
}
