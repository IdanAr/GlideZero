using System;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// Stored boost, boost presses and boost pads. It runs for every rider on every tick,
    /// so it allocates nothing.
    /// </summary>
    public static class BoostSystem
    {
        /// <summary>Call before the motor's step. True when a boost starts this tick.</summary>
        public static bool PreMotor(ref RiderState r, in RiderInput input, TrackDefinition track,
            TuningSet t, float dt)
        {
            var wasBoosting = r.BoostActiveTimer > 0f;
            r.BoostActiveTimer = SimConstants.CountDown(r.BoostActiveTimer, dt);

            // The pad goes first: a press on a pad then adds to it instead of being swallowed.
            if (OnPad(in r, track))
                r.BoostActiveTimer = MathF.Max(r.BoostActiveTimer, t.BoostPadSeconds);

            if (input.Boost && !r.IsIncapacitated && r.BoostStored > 0f)
            {
                var charge = MathF.Min(t.BoostChargeSeconds, r.BoostStored);
                r.BoostActiveTimer += charge;
                r.BoostStored -= charge;
            }

            return !wasBoosting && r.BoostActiveTimer > 0f;
        }

        public static void AddReward(ref RiderState r, float seconds, TuningSet t) =>
            r.BoostStored = MathF.Min(r.BoostStored + seconds, t.MaxStoredBoost);

        static bool OnPad(in RiderState r, TrackDefinition track)
        {
            if (r.PathId != 0) return false;

            for (var i = 0; i < track.BoostPads.Count; i++)
            {
                var pad = track.BoostPads[i];
                var into = r.S - pad.S;
                if (track.Main.Closed) into = track.Main.Wrap(into);
                if (into >= 0f && into <= pad.Length
                    && r.Lateral >= pad.LateralMin && r.Lateral <= pad.LateralMax)
                    return true;
            }
            return false;
        }
    }
}
