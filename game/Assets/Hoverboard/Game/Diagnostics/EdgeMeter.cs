using Hoverboard.Simulation;

namespace Hoverboard.Game.Diagnostics
{
    /// <summary>What a rider's stats are worth, measured by racing the reference driver twice.</summary>
    public static class EdgeMeter
    {
        const float RaceLength = 120f;

        /// <summary>
        /// Seconds the stats save over zero stats in a two-minute race; NaN if the reference
        /// driver can't finish under this tuning. It runs two whole races before returning.
        /// </summary>
        public static float MeasureSecondsPer120(TrackDefinition track, RiderStats stats,
            BoardDefinition board, TuningSet t)
        {
            var zero = ReferenceDriver.RaceTime(track, default, board, t);
            var grown = ReferenceDriver.RaceTime(track, stats, board, t);
            return (zero - grown) / zero * RaceLength;
        }
    }
}
