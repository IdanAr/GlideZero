using System;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// The street rules of turning: steering swings the nose at once, and the direction of
    /// travel follows it a little later, so the board slides through a corner. Runs for every
    /// rider on every tick, so it allocates nothing.
    /// </summary>
    public static class SlideRules
    {
        const float Radians = MathF.PI / 180f;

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
                var catchUp = slippery ? t.SlipperyCatchUpSeconds : t.SlipCatchUpSeconds;
                var caught = catchUp > dt ? r.Slip * dt / catchUp : r.Slip;
                var max = (slippery ? t.MaxSlipperySlipDegrees : t.MaxSlipDegrees) * Radians;
                r.Heading += caught - trackTurn;
                r.Slip = Math.Clamp(r.Slip + r.YawRate * dt - caught, -max, max);
            }
            r.Heading -= r.Heading * MathF.Min(1f, assist * dt);
        }

        /// <summary>The share of top speed left while the board slides.</summary>
        public static float SpeedShare(in RiderState r, TuningSet t) =>
            1f - t.SlideSpeedLoss * MathF.Sin(MathF.Abs(r.Slip));

        /// <summary>The share of the greatest slip at which a sliding board already slows at the full SlideDecel.</summary>
        const float FullSlowingShare = 0.5f;

        /// <summary>m/s² lost above the top speed: as when coasting, up to SlideDecel in a real slide.</summary>
        public static float Slowing(in RiderState r, TuningSet t)
        {
            var max = t.MaxSlipDegrees * Radians * FullSlowingShare;
            var share = max > 0f ? MathF.Min(1f, MathF.Abs(r.Slip) / max) : 1f;
            return t.CoastDecel + (t.SlideDecel - t.CoastDecel) * share;
        }
    }
}
