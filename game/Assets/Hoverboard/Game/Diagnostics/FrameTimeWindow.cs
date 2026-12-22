using System;

namespace Hoverboard.Game.Diagnostics
{
    public struct FrameStats
    {
        public float AverageMs;
        public float Fps;
        /// <summary>The frame rate of the 99th-percentile frame time.</summary>
        public float OnePercentLowFps;
    }

    /// <summary>
    /// The frame times of the last few seconds, in a ring allocated once. A frame rate so
    /// high that the ring fills first shortens the window.
    /// </summary>
    public sealed class FrameTimeWindow
    {
        const float Percentile = 99f;

        readonly float[] _frames;
        readonly float[] _sorted;
        readonly float _windowSeconds;
        int _next;
        int _count;

        public FrameTimeWindow(int capacity, float windowSeconds)
        {
            _frames = new float[capacity];
            _sorted = new float[capacity];
            _windowSeconds = windowSeconds;
        }

        public void Add(float seconds)
        {
            _frames[_next] = seconds;
            _next = (_next + 1) % _frames.Length;
            if (_count < _frames.Length) _count++;
        }

        public FrameStats Compute()
        {
            // Newest first, until the window is covered.
            var n = 0;
            var sum = 0f;
            var at = _next;
            while (n < _count && sum < _windowSeconds)
            {
                at = at == 0 ? _frames.Length - 1 : at - 1;
                _sorted[n++] = _frames[at];
                sum += _frames[at];
            }
            if (sum <= 0f) return default;

            Array.Sort(_sorted, 0, n);
            // Nearest rank; in whole numbers where it counts, so that 99 of 100 stays 99.
            var rank = (int)Math.Ceiling(n * Percentile / 100f);
            var slow = _sorted[rank - 1];
            return new FrameStats
            {
                AverageMs = sum / n * 1000f,
                Fps = n / sum,
                OnePercentLowFps = slow > 0f ? 1f / slow : 0f,
            };
        }
    }
}
