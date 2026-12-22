using System;
using System.Collections.Generic;

namespace Hoverboard.Simulation
{
    public readonly struct RiderResult
    {
        public int Rider { get; }
        /// <summary>Did not finish before the race ended.</summary>
        public bool Dnf { get; }
        /// <summary>Time from Go to the finish; 0 for a Dnf.</summary>
        public float Seconds { get; }
        public float Progress { get; }

        public RiderResult(int rider, bool dnf, float seconds, float progress)
        {
            Rider = rider;
            Dnf = dnf;
            Seconds = seconds;
            Progress = progress;
        }
    }

    public sealed class RaceResult
    {
        /// <summary>Winner first.</summary>
        public IReadOnlyList<RiderResult> Order { get; }

        public RaceResult(RiderResult[] order) => Order = Array.AsReadOnly(order);
    }
}
