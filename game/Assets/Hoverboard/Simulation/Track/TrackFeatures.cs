using System;

namespace Hoverboard.Simulation
{
    /// <summary>A jump wedge on the main path, rising from SStart to its lip at SLip.</summary>
    public readonly struct Ramp
    {
        public float SStart { get; }
        public float SLip { get; }
        public float LaunchAngleDeg { get; }
        public float LipHeight => (SLip - SStart) * MathF.Tan(LaunchAngleDeg * MathF.PI / 180f);

        public Ramp(float sStart, float sLip, float launchAngleDeg)
        {
            SStart = sStart;
            SLip = sLip;
            LaunchAngleDeg = launchAngleDeg;
        }
    }

    public readonly struct BoostPad
    {
        public float S { get; }
        public float Length { get; }
        public float LateralMin { get; }
        public float LateralMax { get; }

        public BoostPad(float s, float length, float lateralMin, float lateralMax)
        {
            S = s;
            Length = length;
            LateralMin = lateralMin;
            LateralMax = lateralMax;
        }
    }

    public readonly struct ItemBoxSlot
    {
        public float S { get; }
        public float Lateral { get; }

        public ItemBoxSlot(float s, float lateral)
        {
            S = s;
            Lateral = lateral;
        }
    }

    /// <summary>
    /// A side path leaving the main path at EntryS and rejoining it at ExitS. Riders
    /// enter it between the two gate lateral offsets.
    /// </summary>
    public sealed class Shortcut
    {
        public TrackPath Path { get; }
        public float EntryS { get; }
        public float ExitS { get; }
        public float GateLateralMin { get; }
        public float GateLateralMax { get; }
        public bool HasWalls { get; }

        public Shortcut(TrackPath path, float entryS, float exitS,
            float gateLateralMin, float gateLateralMax, bool hasWalls)
        {
            Path = path;
            EntryS = entryS;
            ExitS = exitS;
            GateLateralMin = gateLateralMin;
            GateLateralMax = gateLateralMax;
            HasWalls = hasWalls;
        }
    }
}
