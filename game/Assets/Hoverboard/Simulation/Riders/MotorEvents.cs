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
    }
}
