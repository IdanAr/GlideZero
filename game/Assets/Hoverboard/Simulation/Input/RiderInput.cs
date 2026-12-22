using System;

namespace Hoverboard.Simulation
{
    /// <summary>One rider's controls for one tick.</summary>
    public struct RiderInput
    {
        const sbyte NoTrick = -1;
        const sbyte LastTrickSlot = 3;

        /// <summary>-1 is full left, +1 full right.</summary>
        public float Steer;
        /// <summary>0 to 1.</summary>
        public float Throttle;
        /// <summary>0 to 1.</summary>
        public float Brake;
        /// <summary>-1 for none, otherwise 0 to 3.</summary>
        public sbyte TrickSlot;
        /// <summary>Taps of that slot this tick.</summary>
        public byte TrickTaps;
        public bool Boost;
        public bool UseItem;

        public static RiderInput Neutral => new RiderInput { TrickSlot = NoTrick };

        /// <summary>A copy with every value in range. NaN axes become 0.</summary>
        public RiderInput Sanitized()
        {
            var clean = this;
            clean.Steer = Clamp(Steer, -1f, 1f);
            clean.Throttle = Clamp(Throttle, 0f, 1f);
            clean.Brake = Clamp(Brake, 0f, 1f);
            if (TrickSlot < 0 || TrickSlot > LastTrickSlot)
            {
                clean.TrickSlot = NoTrick;
                clean.TrickTaps = 0;
            }
            return clean;
        }

        static float Clamp(float v, float min, float max) =>
            float.IsNaN(v) ? 0f : MathF.Min(MathF.Max(v, min), max);
    }
}
