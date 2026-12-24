using System;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The street rules of turning: steering swings the nose at once, and the direction of
    /// travel follows it a little later, so the board slides through a corner. Runs for every
    /// rider on every tick, so it allocates nothing.
    /// </summary>
    public static class SlideRules
    {
        const float Radians = MathF.PI / 180f;
        /// <summary>Less steer than this is centred: it neither holds nor reverses a drift.</summary>
        const float Centred = 0.05f;
        /// <summary>A bend is a stretch of road with a radius under this, here or this far ahead.</summary>
        const float BendRadius = 60f;
        const float BendAhead = 12f;
        /// <summary>After a drift, the share of the nose's lead that the travel still takes; the nose gives back the rest.</summary>
        const float ExitShare = 0.3f;
        /// <summary>The nose is straight again at this many degrees.</summary>
        const float StraightDegrees = 5f;

        /// <summary>
        /// Turns the nose by the yaw rate and lets the travel catch up with it. trackTurn is how
        /// far the road turned under the rider this tick, assist the steering assist's rate.
        /// </summary>
        public static void Turn(ref RiderState r, float trackTurn, float assist, bool slippery, TuningSet t, float dt)
        {
            if (r.Speed < 0f)
            {
                // Backwards the board goes where it points.
                r.Heading += r.Slip + r.YawRate * dt - trackTurn;
                r.Slip = 0f;
            }
            else
            {
                var catchUp = r.IceTimer > 0f ? t.IceCatchUpSeconds : slippery ? t.SlipperyCatchUpSeconds : t.SlipCatchUpSeconds;
                var caught = catchUp > dt ? r.Slip * dt / catchUp : r.Slip;
                var max = (slippery ? t.MaxSlipperySlipDegrees : t.MaxSlipDegrees) * Radians;
                // The nose comes back from a drift; it doesn't jump.
                if (r.Straightening) max = MathF.Max(max, MathF.Abs(r.Slip));
                r.Heading += (r.Straightening ? caught * ExitShare : caught) - trackTurn;
                r.Slip = Math.Clamp(r.Slip + r.YawRate * dt - caught, -max, max);
                if (MathF.Abs(r.Slip) < StraightDegrees * Radians) r.Straightening = false;
            }
            r.Heading -= r.Heading * MathF.Min(1f, assist * dt);
        }

        /// <summary>The share of top speed left while the board slides.</summary>
        public static float SpeedShare(in RiderState r, in RiderTuning tune, TuningSet t) =>
            1f - (r.DriftSide != 0 || r.Straightening ? tune.DriftSpeedLoss : t.SlideSpeedLoss)
            * MathF.Sin(MathF.Abs(r.Slip));

        /// <summary>The share of the greatest slip at which a sliding board already slows at the full SlideDecel.</summary>
        const float FullSlowingShare = 0.5f;

        /// <summary>m/s² lost above the top speed: as when coasting, up to SlideDecel in a real slide.</summary>
        public static float Slowing(in RiderState r, TuningSet t)
        {
            var max = t.MaxSlipDegrees * Radians * FullSlowingShare;
            var share = max > 0f ? MathF.Min(1f, MathF.Abs(r.Slip) / max) : 1f;
            return t.CoastDecel + (t.SlideDecel - t.CoastDecel) * share;
        }

        /// <summary>Starts a drift on a tap of the brake while steering, and ends one that is over.</summary>
        public static MotorEvents Drift(ref RiderState r, in RiderInput input, TuningSet t, float dt)
        {
            if (input.Brake > 0f)
            {
                if (r.BrakeHeld == 0f) r.KickWindow = t.KickSeconds;
                r.BrakeHeld += dt;
            }
            else
            {
                r.BrakeHeld = 0f;
            }

            var steer = MathF.Abs(input.Steer);
            var side = (sbyte)MathF.Sign(input.Steer);
            if (r.DriftSide != 0)
            {
                if (r.IsIncapacitated || r.Speed < t.DriftEndSpeed) return EndDrift(ref r, t, paid: false);
                r.DriftLetGo = steer < Centred ? r.DriftLetGo + dt : 0f;
                var reversed = steer >= Centred && side != r.DriftSide;
                var letGo = r.DriftLetGo >= t.DriftLetGoSeconds - SimConstants.TimerEpsilon;
                return reversed || letGo || r.Airborne ? EndDrift(ref r, t, paid: true) : MotorEvents.None;
            }

            var kicks = r.KickWindow > 0f && steer >= t.KickSteer && r.Speed >= t.DriftMinSpeed
                && !r.Airborne && !r.IsIncapacitated && r.StumbleTimer <= 0f;
            r.KickWindow = SimConstants.CountDown(r.KickWindow, dt);
            if (!kicks) return MotorEvents.None;

            r.DriftSide = side;
            r.DriftCharge = 0f;
            r.DriftTurned = 0f;
            r.DriftLetGo = 0f;
            r.KickWindow = 0f;
            r.Straightening = false;
            return MotorEvents.DriftStarted;
        }

        /// <summary>Swings the nose into the drift and turns the travel with it: the more steer, the tighter.</summary>
        public static void DriftTurn(ref RiderState r, float steer, float trackTurn, TuningSet t, float dt)
        {
            var goal = Between(t.DriftMinSlipDegrees, t.DriftMaxSlipDegrees, steer) * Radians;
            var swing = t.DriftSwingDegrees * Radians * dt;
            var slip = r.Slip * r.DriftSide;
            slip += Math.Clamp(goal - slip, -swing, swing);
            r.Slip = slip * r.DriftSide;

            var into = goal > 0f ? Math.Clamp(slip / goal, 0f, 1f) : 1f;
            var rate = Between(t.DriftWideTurnDegrees, t.DriftTightTurnDegrees, steer) * Radians * into;
            if (SlickRules.HasLittleGrip(in r)) rate *= t.SlickDriftTurn;
            r.YawRate = rate * r.DriftSide;
            r.Heading += r.YawRate * dt - trackTurn;
        }

        /// <summary>Counts the drift toward its boost while the road bends the same way.</summary>
        public static MotorEvents Charge(ref RiderState r, float curvature, TrackDefinition track,
            TuningSet t, float dt)
        {
            const float least = 1f / BendRadius;
            var bends = curvature * r.DriftSide > least
                || track.SampleRider(r.PathId, r.S + BendAhead).Curvature * r.DriftSide > least;
            if (!bends) return MotorEvents.None;

            var before = ChargeLevel(in r, t);
            r.DriftCharge += dt;
            r.DriftTurned += MathF.Abs(r.YawRate) * dt;
            return ChargeLevel(in r, t) > before ? MotorEvents.DriftCharged : MotorEvents.None;
        }

        /// <summary>The boost a drift has earned so far: 0, 1 or 2.</summary>
        public static int ChargeLevel(in RiderState r, TuningSet t)
        {
            if (r.DriftTurned < t.DriftLeastTurnDegrees * Radians) return 0;
            if (r.DriftCharge >= t.DriftSecondSeconds) return 2;
            return r.DriftCharge >= t.DriftFirstSeconds ? 1 : 0;
        }

        /// <summary>The boost a step's events say was paid: 0, 1 or 2.</summary>
        public static int LevelPaid(MotorEvents events) =>
            (events & MotorEvents.DriftPaidSecond) != 0 ? 2 : (events & MotorEvents.DriftPaidFirst) != 0 ? 1 : 0;

        /// <summary>Ends the drift, and pays the boost it earned if it ended well, as a boost pad does.</summary>
        public static MotorEvents EndDrift(ref RiderState r, TuningSet t, bool paid)
        {
            var level = paid ? ChargeLevel(in r, t) : 0;
            r.DriftSide = 0;
            r.DriftCharge = 0f;
            r.DriftTurned = 0f;
            r.DriftLetGo = 0f;
            r.YawRate = 0f;
            r.Straightening = r.Slip != 0f;
            if (level == 0) return MotorEvents.DriftEnded;

            r.BoostActiveTimer = MathF.Max(r.BoostActiveTimer, level == 2 ? t.DriftSecondBoost : t.DriftFirstBoost);
            return MotorEvents.DriftEnded | (level == 2 ? MotorEvents.DriftPaidSecond : MotorEvents.DriftPaidFirst);
        }

        static float Between(float from, float to, float share) => from + (to - from) * share;
    }
}
