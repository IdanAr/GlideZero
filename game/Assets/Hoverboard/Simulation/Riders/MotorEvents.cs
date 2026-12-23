using System;

namespace Hoverboard.Simulation
{
    /// <summary>What happened to a rider during one motor step.</summary>
    [Flags]
    public enum MotorEvents
    {
        None = 0,
        WallHit = 1,
        Launched = 2,
        Landed = 4,
        EnteredShortcut = 8,
        ExitedShortcut = 16,
        FellOff = 32,
        Respawned = 64,
        DriftStarted = 128,
        /// <summary>The drift has just earned the next boost.</summary>
        DriftCharged = 256,
        DriftEnded = 512,
        /// <summary>With DriftEnded: the first or the second boost was paid.</summary>
        DriftPaidFirst = 1024,
        DriftPaidSecond = 2048,
        /// <summary>With WallHit: how hard it was.</summary>
        Stumbled = 4096,
        Fell = 8192,
        /// <summary>Came onto ice, or into water.</summary>
        SlidOnIce = 16384,
        HitWater = 32768,
    }
}
