using System;

namespace Hoverboard.Simulation.Tests
{
    public static class TestDrivers
    {
        const float LookAheadSeconds = 0.8f;
        const float MinLookAhead = 6f;
        const float HeadingGain = 4f;

        /// <summary>
        /// Holds the throttle and steers toward the centreline: it turns with the road, and
        /// toward the heading that would reach the centreline a look-ahead away.
        /// </summary>
        public static RiderInput FollowCentre(RaceSimulation sim, int i, float throttle = 1f)
        {
            var input = RiderInput.Neutral;
            input.Throttle = throttle;

            ref readonly var r = ref sim.Rider(i);
            var curvature = sim.Config.Track.SampleRider(r.PathId, r.S).Curvature;
            var look = MathF.Max(MinLookAhead, MathF.Abs(r.Speed) * LookAheadSeconds);
            var wanted = MathF.Atan2(-r.Lateral, look);
            if (r.Speed < 0f) wanted = -wanted;
            var turn = curvature * RiderMotor.AlongSpeed(in r, curvature) + (wanted - r.Heading) * HeadingGain;
            var tune = sim.Tuning(i);
            var full = RiderMotor.FullSteerRate(in r, in tune, sim.Config.Tuning);
            input.Steer = full != 0f ? Math.Clamp(turn / full, -1f, 1f) : 0f;
            return input;
        }
    }
}
