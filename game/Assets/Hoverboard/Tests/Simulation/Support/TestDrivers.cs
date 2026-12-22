using System;

namespace Hoverboard.Simulation.Tests
{
    public static class TestDrivers
    {
        const float CentreGain = 0.25f;

        /// <summary>Holds the throttle and steers toward the centreline.</summary>
        public static RiderInput FollowCentre(RaceSimulation sim, int i, float throttle = 1f)
        {
            var input = RiderInput.Neutral;
            input.Throttle = throttle;
            input.Steer = Math.Clamp(-sim.Rider(i).Lateral * CentreGain, -1f, 1f);
            return input;
        }
    }
}
