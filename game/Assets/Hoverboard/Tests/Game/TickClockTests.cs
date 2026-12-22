using Hoverboard.Game.Race;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Hoverboard.Game.Tests
{
    public class TickClockTests
    {
        static int RunFor(TickClock clock, float frameDelta, float seconds)
        {
            var frames = (int)System.Math.Round(seconds / frameDelta);
            var ticks = 0;
            for (var f = 0; f < frames; f++) ticks += clock.Advance(frameDelta);
            return ticks;
        }

        [Test]
        public void Advance_At144Hz_For1s_Runs60Ticks()
        {
            Assert.That(RunFor(new TickClock(), 1f / 144f, 1f), Is.InRange(59, 61));
        }

        [Test]
        public void Advance_At30Hz_For1s_Runs60Ticks()
        {
            Assert.That(RunFor(new TickClock(), 1f / 30f, 1f), Is.InRange(59, 61));
        }

        [Test]
        public void Advance_At60Hz_RunsOneTickEveryFrame()
        {
            var clock = new TickClock();
            for (var f = 0; f < 600; f++) Assert.AreEqual(1, clock.Advance(SimConstants.Dt), $"frame {f}");
        }

        [Test]
        public void Advance_HalfSecondStall_CapsAtFive_DropsRest()
        {
            var clock = new TickClock();
            Assert.AreEqual(5, clock.Advance(0.5f));
            Assert.AreEqual(1, clock.Advance(1f / 60f));
        }

        [Test]
        public void Advance_NegativeNaNInfinity_RunsZero()
        {
            var clock = new TickClock();
            Assert.AreEqual(0, clock.Advance(-1f));
            Assert.AreEqual(0, clock.Advance(float.NaN));
            Assert.AreEqual(0, clock.Advance(float.PositiveInfinity));
            Assert.AreEqual(0, clock.Advance(float.NegativeInfinity));
            // Nothing bad was banked either.
            Assert.AreEqual(1, clock.Advance(1f / 60f));
        }

        [Test]
        public void Advance_AllocatesNothing()
        {
            var clock = new TickClock();
            Assert.That(() => { clock.Advance(1f / 144f); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Alpha_IsTheFractionOfATickLeftOver()
        {
            var clock = new TickClock();
            Assert.AreEqual(0, clock.Advance(SimConstants.Dt * 0.25f));
            Assert.AreEqual(0.25f, clock.Alpha, 1e-3f);
            Assert.AreEqual(1, clock.Advance(SimConstants.Dt));
            Assert.AreEqual(0.25f, clock.Alpha, 1e-3f);
        }
    }
}
