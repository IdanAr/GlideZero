namespace GlideZero.Simulation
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
        DriftStarted,
        /// <summary>Value is the boost now earned, 1 or 2.</summary>
        DriftCharged,
        /// <summary>Value is the boost paid: 0, 1 or 2.</summary>
        DriftEnded,
        /// <summary>Off balance after a hit. Other is the rider who caused it, if one did.</summary>
        Stumbled,
        /// <summary>Thrown off the board by a hit.</summary>
        Fell,
        /// <summary>Pushed aside by Other.</summary>
        Shoved,
        /// <summary>Value is the obstacle's index on the track.</summary>
        ObstacleHit,
        /// <summary>Came onto ice.</summary>
        SlidOnIce,
        /// <summary>Came into a puddle.</summary>
        HitWater,
        /// <summary>The shockwave itself. By the street rules ItemUsed is only the start of its warning.</summary>
        ShockwaveFired,
        /// <summary>A lightning ball reached this rider. Other threw it.</summary>
        LightningHit,
        /// <summary>A lightning ball flew past this rider or did nothing to them. Other threw it.</summary>
        LightningMissed,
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
