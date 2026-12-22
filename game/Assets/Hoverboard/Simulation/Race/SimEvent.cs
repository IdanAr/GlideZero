namespace Hoverboard.Simulation
{
    public enum SimEventType
    {
        Go,
        Launched,
        TrickLanded,
        Crashed,
        WallHit,
        EnteredShortcut,
        FellOff,
        Respawned,
        BoostStarted,
        ItemPicked,
        ItemUsed,
        ShieldBlocked,
        Wobbled,
        SpunOut,
        LapCompleted,
        Finished,
        RaceOver,
    }

    /// <summary>Something that happened during one tick, for sound, effects and the screen.</summary>
    public readonly struct SimEvent
    {
        public SimEventType Type { get; }
        /// <summary>The rider it happened to, or -1 for the race as a whole.</summary>
        public int Rider { get; }
        /// <summary>The rider who caused it, or -1.</summary>
        public int Other { get; }
        /// <summary>The trick index, the lap number now starting or the item type.</summary>
        public int Value { get; }

        public SimEvent(SimEventType type, int rider, int other = -1, int value = 0)
        {
            Type = type;
            Rider = rider;
            Other = other;
            Value = value;
        }
    }
}
