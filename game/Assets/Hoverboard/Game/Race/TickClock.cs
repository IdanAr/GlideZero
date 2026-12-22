using System;
using Hoverboard.Simulation;

namespace Hoverboard.Game.Race
{
    /// <summary>
    /// Turns frame times into a whole number of fixed simulation ticks, and says how far
    /// the frame is between the last tick and the next one.
    /// </summary>
    public sealed class TickClock
    {
        // Frame times that are a whole number of ticks in theory come out a hair short in
        // floats. Without this a 60 Hz frame would now and then run no tick, then two.
        const double TickTolerance = 1e-4;

        readonly double _dt;
        readonly int _maxTicksPerFrame;
        double _banked;

        public TickClock(float dt = SimConstants.Dt, int maxTicksPerFrame = 5)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) throw new ArgumentOutOfRangeException(nameof(dt));
            if (maxTicksPerFrame < 1) throw new ArgumentOutOfRangeException(nameof(maxTicksPerFrame));
            _dt = dt;
            _maxTicksPerFrame = maxTicksPerFrame;
        }

        /// <summary>How far past the last tick the frame is, from 0 to 1, for interpolating.</summary>
        public float Alpha => (float)Math.Min(Math.Max(_banked / _dt, 0.0), 1.0);

        /// <summary>
        /// Banks the frame's time and returns how many ticks to run now. A negative, NaN or
        /// infinite delta counts as none. After a stall, time beyond the cap is dropped, so
        /// the race slows down rather than racing to catch up.
        /// </summary>
        public int Advance(float frameDelta)
        {
            if (!(frameDelta > 0f) || float.IsInfinity(frameDelta)) return 0;

            _banked += frameDelta;
            var ticks = (int)Math.Floor(_banked / _dt + TickTolerance);
            if (ticks > _maxTicksPerFrame)
            {
                ticks = _maxTicksPerFrame;
                // Keep only the part of a tick that was under way.
                _banked -= Math.Floor(_banked / _dt + TickTolerance) * _dt;
            }
            else
            {
                _banked -= ticks * _dt;
            }
            return ticks;
        }
    }
}
