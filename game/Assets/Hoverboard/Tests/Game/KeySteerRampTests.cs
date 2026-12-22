using Hoverboard.Game.Inputs;
using NUnit.Framework;

namespace Hoverboard.Game.Tests
{
    public class KeySteerRampTests
    {
        static float Hold(KeySteerRamp ramp, float target, float seconds, float frame)
        {
            var frames = Frames(seconds / frame);
            for (var i = 0; i < frames; i++) ramp.Step(target, frame);
            return ramp.Value;
        }

        static int Frames(float x) => (int)System.Math.Round(x);

        [TestCase(1f / 60f)]
        [TestCase(1f / 240f)]
        public void HalfTheRiseTime_ReachesAboutHalf(float frame)
        {
            var ramp = new KeySteerRamp();
            Assert.AreEqual(0.5f, Hold(ramp, 1f, ramp.RiseSeconds / 2f, frame), 0.06f);
        }

        [Test]
        public void RisesInAbout0_07s_AndReturnsInAbout0_04s()
        {
            var ramp = new KeySteerRamp();
            Assert.AreEqual(0.07f, ramp.RiseSeconds, 0.005f);
            Assert.AreEqual(0.04f, KeySteerRamp.ReturnSeconds, 0.005f);

            Assert.Less(ramp.Step(-1f, ramp.RiseSeconds * 0.9f), -0.85f);
            Assert.Greater(ramp.Value, -1f);
            Assert.AreEqual(-1f, ramp.Step(-1f, ramp.RiseSeconds * 0.1f + 1e-4f), 1e-5f);

            Assert.Less(ramp.Step(0f, KeySteerRamp.ReturnSeconds * 0.5f), 0f);
            Assert.AreEqual(0f, ramp.Step(0f, KeySteerRamp.ReturnSeconds * 0.5f + 1e-4f), 1e-5f);
        }

        [Test]
        public void ASingleFrameTap_StaysWellBelowFull()
        {
            var ramp = new KeySteerRamp();
            var tap = ramp.Step(1f, 1f / 60f);
            TestContext.WriteLine($"a 1/60 s tap steers {tap}");
            Assert.Greater(tap, 0f);
            Assert.Less(tap, 0.25f);
            Assert.AreEqual(0f, ramp.Step(0f, 1f / 60f));
        }

        [Test]
        public void TurningTheOtherWay_ComesBackThroughZero()
        {
            var ramp = new KeySteerRamp();
            ramp.Step(1f, 1f);
            // 0.04 s to get back to 0, the rest of the frame rising the other way.
            var v = ramp.Step(-1f, KeySteerRamp.ReturnSeconds + ramp.RiseSeconds / 2f);
            Assert.AreEqual(-0.5f, v, 1e-4f);
        }

        [Test]
        public void ARiseTimeOfZero_IsInstant_ButStillNeedsTime()
        {
            var ramp = new KeySteerRamp { RiseSeconds = 0f };
            Assert.AreEqual(0f, ramp.Step(1f, 0f));
            Assert.AreEqual(1f, ramp.Step(1f, 1f / 240f));
            Assert.AreEqual(-1f, ramp.Step(-1f, KeySteerRamp.ReturnSeconds + 1e-3f), "back through 0, then there at once");
        }

        [Test]
        public void TheRiseTime_IsKeptBetween0And0_3s()
        {
            var ramp = new KeySteerRamp { RiseSeconds = 1f };
            Assert.AreEqual(KeySteerRamp.MaxRiseSeconds, ramp.RiseSeconds);
            ramp.RiseSeconds = -1f;
            Assert.AreEqual(0f, ramp.RiseSeconds);
            Assert.AreEqual(0.3f, KeySteerRamp.MaxRiseSeconds);
        }

        [Test]
        public void NoTime_NoChange_AndResetGoesToZero()
        {
            var ramp = new KeySteerRamp();
            ramp.Step(1f, 0.05f);
            var before = ramp.Value;
            Assert.AreEqual(before, ramp.Step(-1f, 0f));
            ramp.Reset();
            Assert.AreEqual(0f, ramp.Value);
        }
    }
}
