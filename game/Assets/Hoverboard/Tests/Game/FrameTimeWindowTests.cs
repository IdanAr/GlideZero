using Hoverboard.Game.Diagnostics;
using NUnit.Framework;

namespace Hoverboard.Game.Tests
{
    public class FrameTimeWindowTests
    {
        static void Add(FrameTimeWindow window, int frames, float seconds)
        {
            for (var i = 0; i < frames; i++) window.Add(seconds);
        }

        [Test]
        public void NoFrames_AllZero()
        {
            var stats = new FrameTimeWindow(16, 5f).Compute();
            Assert.AreEqual(0f, stats.AverageMs);
            Assert.AreEqual(0f, stats.Fps);
            Assert.AreEqual(0f, stats.OnePercentLowFps);
        }

        [Test]
        public void SteadyFrames_AverageFpsAndLowAgree()
        {
            var window = new FrameTimeWindow(1000, 5f);
            Add(window, 100, 0.01f);
            var stats = window.Compute();
            Assert.AreEqual(10f, stats.AverageMs, 0.001f);
            Assert.AreEqual(100f, stats.Fps, 0.01f);
            Assert.AreEqual(100f, stats.OnePercentLowFps, 0.01f);
        }

        [Test]
        public void OnePercentLow_IsTheFpsOfThe99thPercentileFrame()
        {
            var window = new FrameTimeWindow(1000, 5f);
            Add(window, 1, 0.05f);
            Add(window, 98, 0.01f);
            Add(window, 1, 0.05f);
            var stats = window.Compute();
            Assert.AreEqual(10.8f, stats.AverageMs, 0.001f);
            Assert.AreEqual(20f, stats.OnePercentLowFps, 0.01f);
        }

        [Test]
        public void FramesOlderThanTheWindow_AreLeftOut()
        {
            var window = new FrameTimeWindow(2000, 5f);
            Add(window, 20, 0.1f);
            Add(window, 600, 0.01f);
            var stats = window.Compute();
            Assert.AreEqual(10f, stats.AverageMs, 0.001f);
            Assert.AreEqual(100f, stats.OnePercentLowFps, 0.01f);
        }

        [Test]
        public void FullBuffer_DropsTheOldestFrames()
        {
            var window = new FrameTimeWindow(4, 5f);
            Add(window, 3, 0.1f);
            Add(window, 4, 0.02f);
            var stats = window.Compute();
            Assert.AreEqual(20f, stats.AverageMs, 0.001f);
            Assert.AreEqual(50f, stats.OnePercentLowFps, 0.01f);
        }
    }
}
