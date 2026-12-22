namespace Hoverboard.Simulation
{
    /// <summary>The handling numbers of one rider on one board, as computed by <see cref="StatModel"/>.</summary>
    public struct RiderTuning
    {
        public float MaxSpeed;
        public float Accel;
        public float Grip;
        public float MaxLateralAccel;
        public float SteerLateralSpeed;
        public float LandingTolerance;
    }
}
