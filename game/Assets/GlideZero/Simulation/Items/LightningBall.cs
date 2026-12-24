namespace GlideZero.Simulation
{
    /// <summary>A lightning ball in the air, on its way to one rider.</summary>
    public struct LightningBall
    {
        public int User;
        public int Target;
        /// <summary>Seconds until it is there; 0 while it waits over a rider who can't be hit yet.</summary>
        public float Left;
        /// <summary>Seconds the whole flight takes.</summary>
        public float Flight;
        /// <summary>Whether it will hit, settled when it was thrown.</summary>
        public bool Hits;
    }
}
