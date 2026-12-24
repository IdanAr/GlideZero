using System;

namespace GlideZero.Simulation
{
    /// <summary>Turns a rider's stats and board into the numbers the motor uses.</summary>
    public static class StatModel
    {
        public static RiderTuning Derive(RiderStats stats, BoardDefinition board, TuningSet t)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));

            var topSpeed = Clamp01(stats.TopSpeed);
            var acceleration = Clamp01(stats.Acceleration);
            var cornering = Clamp01(stats.Cornering);
            var balance = Clamp01(stats.Balance);

            return new RiderTuning
            {
                MaxSpeed = t.BaseMaxSpeed * (1f + t.MaxSpeedBonusAtFullStat * topSpeed) * board.MaxSpeedMul,
                Accel = t.BaseAccel * (1f + t.AccelBonusAtFullStat * acceleration) * board.AccelMul,
                Grip = t.BaseGrip * (1f + t.GripBonusAtFullStat * cornering) * board.GripMul,
                MaxLateralAccel = t.BaseMaxLateralAccel * (1f + t.LateralAccelBonusAtFullStat * cornering)
                    * board.LateralAccelMul,
                LandingTolerance = t.LandingToleranceBase
                    + (t.LandingToleranceAtFullBalance - t.LandingToleranceBase) * balance,
                DriftSpeedLoss = t.DriftSpeedLoss * (1f - t.DriftLossCutAtFullStat * cornering),
            };
        }

        // NaN fails every comparison, so it falls into the first branch and becomes 0.
        internal static float Clamp01(float v)
        {
            if (!(v > 0f)) return 0f;
            return v < 1f ? v : 1f;
        }
    }
}
