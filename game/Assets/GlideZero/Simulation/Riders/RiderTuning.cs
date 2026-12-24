namespace GlideZero.Simulation
{
    /// <summary>The handling numbers of one rider on one board, as computed by <see cref="StatModel"/>.</summary>
    public struct RiderTuning
    {
        public float MaxSpeed;
        public float Accel;
        public float Grip;
        public float MaxLateralAccel;
        public float LandingTolerance;
        /// <summary>The share of top speed a drift takes, sideways.</summary>
        public float DriftSpeedLoss;
    }
}
