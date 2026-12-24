namespace GlideZero.Simulation
{
    /// <summary>The item a rider holds.</summary>
    public enum ItemType
    {
        None = 0,
        Shockwave,
        Slick,
        Shield,
        Boost,
        /// <summary>A ball that flies at the rider one place ahead. Street rules only.</summary>
        Lightning,
    }

    /// <summary>The trick a rider is attempting on the current jump, if any.</summary>
    public struct TrickAttempt
    {
        public bool WindowOpen;
        /// <summary>Seconds the window stays open once airborne.</summary>
        public float WindowAfterLaunchLeft;
        /// <summary>The trick key pressed, or -1 for none.</summary>
        public sbyte Slot;
        public byte Taps;
        public bool Performing;
        /// <summary>Index into the trick catalog. Meaningful only when Slot isn't -1.</summary>
        public int TrickIndex;
        public bool IsBig;
        public float Duration;
        public float Elapsed;

        public static TrickAttempt None => new TrickAttempt { Slot = -1 };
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
        /// <summary>Speed × sin(Heading): how fast the rider moves across the path.</summary>
        public float LateralVelocity;
        /// <summary>Radians the board points right of the path's tangent; the track turns under it.</summary>
        public float Heading;
        /// <summary>
        /// Radians the nose points right of the direction of travel, which Heading is. Always 0
        /// by the classic rules.
        /// </summary>
        public float Slip;

        // Kick drift
        /// <summary>1 while drifting right, -1 while drifting left, else 0.</summary>
        public sbyte DriftSide;
        /// <summary>Seconds of this drift spent going round a bend.</summary>
        public float DriftCharge;
        /// <summary>Radians this drift has turned the rider round a bend.</summary>
        public float DriftTurned;
        /// <summary>Seconds the steering has been centred during a drift.</summary>
        public float DriftLetGo;
        /// <summary>Seconds the brake has been held, 0 when it isn't.</summary>
        public float BrakeHeld;
        /// <summary>Seconds left in which steering turns the last press of the brake into a drift.</summary>
        public float KickWindow;
        /// <summary>The nose is coming back after a drift.</summary>
        public bool Straightening;
        /// <summary>Radians per second the steering turns the board at, which follows the input at the grip's pace.</summary>
        public float YawRate;
        public float Speed;
        public float Height;
        public float VerticalVelocity;
        public bool Airborne;

        /// <summary>Unwrapped main-equivalent metres since the line.</summary>
        public float Progress;

        /// <summary>The rider's balance stat, 0 to 1, the same all race: how soon they are up again and how hard to shove.</summary>
        public float Balance;

        // Timers, in seconds left
        public float CrashTimer;
        public float WobbleTimer;
        public float SpinTimer;
        public float RespawnTimer;
        /// <summary>Off balance after a hit or a shove.</summary>
        public float StumbleTimer;
        /// <summary>No second fall while it runs. It starts running once the rider is up again.</summary>
        public float FallProtection;
        /// <summary>Just shoved by another rider: whatever is hit now is a fall.</summary>
        public float ShovedTimer;
        /// <summary>Seconds the board still slides after ice; full while on it.</summary>
        public float IceTimer;
        /// <summary>The way ice swings the board: 1 right, -1 left.</summary>
        public sbyte IceSide;
        /// <summary>Seconds the board still has little grip after water; full while in it.</summary>
        public float WetTimer;
        public float ShieldTimer;
        /// <summary>Until the shockwave this rider set off goes; 0 for none.</summary>
        public float ShockwaveTimer;
        /// <summary>No perk hits this rider while it runs (street rules).</summary>
        public float PerkProtection;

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

        /// <summary>Radians the nose points right of the path's tangent.</summary>
        public float NoseHeading => Heading + Slip;

        /// <summary>Crashed, spun out or respawning: the rider's presses are ignored.</summary>
        public bool IsIncapacitated => CrashTimer > 0f || SpinTimer > 0f || RespawnTimer > 0f;

        /// <summary>By the street rules: down, just up, just hit by a perk, or finished. No perk does anything to them.</summary>
        public bool IsSafeFromPerks => CrashTimer > 0f || RespawnTimer > 0f || FallProtection > 0f
            || PerkProtection > 0f || FinishTick >= 0;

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
                Trick = TrickAttempt.None,
            };
        }
    }
}
