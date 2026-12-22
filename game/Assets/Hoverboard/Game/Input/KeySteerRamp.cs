using UnityEngine;

namespace Hoverboard.Game.Inputs
{
    /// <summary>
    /// Keyboard steering eased over time instead of jumping straight to full: a held arrow
    /// reaches full steer in RiseSeconds, a released one is back at 0 in ReturnSeconds, so a
    /// quick tap gives a small correction. Turning the other way first comes back through 0.
    /// The simulation still gets one steer value a tick, whatever this one was at.
    /// </summary>
    public sealed class KeySteerRamp
    {
        public const float DefaultRiseSeconds = 0.07f;
        public const float MaxRiseSeconds = 0.3f;
        public const float ReturnSeconds = 0.04f;

        float _riseSeconds = DefaultRiseSeconds;

        /// <summary>Seconds from straight to full steer, 0 to MaxRiseSeconds; 0 is at once.</summary>
        public float RiseSeconds
        {
            get => _riseSeconds;
            set => _riseSeconds = Mathf.Clamp(value, 0f, MaxRiseSeconds);
        }

        public float Value { get; private set; }

        /// <summary>Moves toward target, -1 to 1, over dt seconds of real time. Returns the new value.</summary>
        public float Step(float target, float dt)
        {
            target = Mathf.Clamp(target, -1f, 1f);
            if (dt <= 0f) return Value;

            var v = Value;
            var left = dt;
            // Letting go, easing off or turning the other way: back toward 0 at the return rate.
            if (v != 0f && (target * v <= 0f || Mathf.Abs(target) < Mathf.Abs(v)))
            {
                var stop = target * v > 0f ? target : 0f;
                var needed = Mathf.Abs(v - stop) * ReturnSeconds;
                if (needed >= left)
                {
                    v = Mathf.MoveTowards(v, stop, left / ReturnSeconds);
                    left = 0f;
                }
                else
                {
                    v = stop;
                    left -= needed;
                }
            }
            if (left > 0f && Mathf.Abs(target) > Mathf.Abs(v))
                v = RiseSeconds > 0f ? Mathf.MoveTowards(v, target, left / RiseSeconds) : target;

            Value = v;
            return v;
        }

        public void Reset() => Value = 0f;
    }
}
