namespace Hoverboard.Simulation
{
    /// <summary>A rider's stats, each from 0 to 1. The default value has every stat at 0.</summary>
    public struct RiderStats
    {
        public float TopSpeed;
        public float Acceleration;
        public float Cornering;
        public float Balance;

        public static RiderStats Full => new RiderStats
        {
            TopSpeed = 1f,
            Acceleration = 1f,
            Cornering = 1f,
            Balance = 1f,
        };
    }
}
