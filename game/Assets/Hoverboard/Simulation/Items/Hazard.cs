namespace Hoverboard.Simulation
{
    /// <summary>Something left on the track: so far only the slick.</summary>
    public struct Hazard
    {
        public int PathId;
        public float S;
        public float Lateral;
        /// <summary>Seconds since it was dropped.</summary>
        public float Age;
        /// <summary>Index of the rider who dropped it.</summary>
        public int Owner;
    }
}
