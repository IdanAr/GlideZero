namespace Hoverboard.Simulation
{
    /// <summary>The item a rider holds. Only the empty slot exists so far.</summary>
    public enum ItemType
    {
        None = 0,
    }

    /// <summary>A trick in progress. Empty until tricks are simulated.</summary>
    public struct TrickAttempt
    {
    }

    /// <summary>
    /// Everything about one rider that changes during a race. Position is in track
    /// space: a path id, the distance S along it and the offset right of its centreline.
    /// </summary>
    public struct RiderState
    {
        // Position
        public int PathId;
        public float S;
        public float Lateral;
        public float LateralVelocity;
        public float Speed;
        public float Height;
        public float VerticalVelocity;
        public bool Airborne;

        /// <summary>Unwrapped main-equivalent metres since the line.</summary>
        public float Progress;

        // Timers, in seconds left
        public float CrashTimer;
        public float WobbleTimer;
        public float SpinTimer;
        public float RespawnTimer;
        public float ShieldTimer;

        // Boost and items
        public float BoostStored;
        public float BoostActiveTimer;
        public ItemType HeldItem;
        public bool ShieldUp;

        public TrickAttempt Trick;
        public bool WallContact;

        /// <summary>-1 until the rider has finished.</summary>
        public int FinishTick;

        public float StuckTimer;
        public int HighestLapIndex;

        /// <summary>A rider standing still in a grid slot behind the line.</summary>
        public static RiderState AtGrid(TrackDefinition track, int slot)
        {
            var (s, lateral, distanceBehindLine) = track.GridSlot(slot);
            return new RiderState
            {
                S = s,
                Lateral = lateral,
                Height = track.GroundHeight(0, s),
                Progress = -distanceBehindLine,
                FinishTick = -1,
                HighestLapIndex = 0,
            };
        }
    }
}
