using System;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>What balance does: sooner up again and harder to shove, but no less able to fall.</summary>
    public class BalanceStatTests
    {
        const float Radians = MathF.PI / 180f;
        const float Tolerance = 1e-4f;

        TuningSet _t;

        [SetUp]
        public void SetUp() => _t = TuningSet.Street();

        static RiderState Riding(float balance) => new RiderState { Speed = 24f, Balance = balance, Trick = TrickAttempt.None };

        RiderState HitAt(float degrees, float balance)
        {
            var r = Riding(balance);
            HitRules.Hit(ref r, degrees * Radians, _t);
            return r;
        }

        [Test]
        public void StumblesAreShorter()
        {
            Assert.AreEqual(_t.StumbleSeconds, HitAt(35f, 0f).StumbleTimer, Tolerance);
            Assert.AreEqual(_t.StumbleSeconds * (1f - _t.RecoveryCutAtFullStat), HitAt(35f, 1f).StumbleTimer, Tolerance);
        }

        [Test]
        public void StumblesCostLessSpeed()
        {
            Assert.AreEqual(24f * _t.StumbleSpeedFactor, HitAt(35f, 0f).Speed, Tolerance);
            var lost = 24f * (1f - _t.StumbleSpeedFactor) * (1f - _t.RecoveryCutAtFullStat);
            Assert.AreEqual(24f - lost, HitAt(35f, 1f).Speed, Tolerance);
        }

        [Test]
        public void FallsAreShorter_ButStillFalls()
        {
            Assert.AreEqual(_t.CrashSeconds, HitAt(60f, 0f).CrashTimer, Tolerance);
            Assert.AreEqual(_t.CrashSeconds * (1f - _t.RecoveryCutAtFullStat), HitAt(60f, 1f).CrashTimer, Tolerance);
            Assert.AreEqual(_t.FallProtectionSeconds, HitAt(60f, 1f).FallProtection, Tolerance, "as safe afterwards as anyone");
        }

        [Test]
        public void AFailedTrick_IsOverSooner()
        {
            float Crash(float balance)
            {
                var r = Riding(balance);
                r.Trick.Slot = 0;
                r.Trick.Duration = 2f;
                var tune = StatModel.Derive(new RiderStats { Balance = balance }, Boards.Allround, _t);
                Assert.AreEqual(TrickOutcome.Crashed, TrickSystem.OnLanded(ref r, in tune, _t));
                return r.CrashTimer;
            }

            Assert.AreEqual(_t.CrashSeconds, Crash(0f), Tolerance);
            Assert.AreEqual(_t.CrashSeconds * (1f - _t.RecoveryCutAtFullStat), Crash(1f), Tolerance);
        }

        [Test]
        public void ShovesThrowLessFar()
        {
            float Thrown(float balance)
            {
                var r = Riding(balance);
                RiderContact.Throw(ref r, 5f, _t);
                return r.LateralVelocity;
            }

            Assert.AreEqual(5f, Thrown(0f), 0.01f);
            Assert.AreEqual(5f * (1f - _t.ShoveCutAtFullStat), Thrown(1f), 0.01f);
        }

        [TestCase(-1f, 0f)]
        [TestCase(0.4f, 0.4f)]
        [TestCase(7f, 1f)]
        public void ARace_GivesEachRiderTheirOwn(float stat, float expected)
        {
            var config = RaceHarness.Config(2, tuning: _t);
            config.Riders[1].Stats = new RiderStats { Balance = stat };
            var sim = new RaceSimulation(config);
            Assert.AreEqual(0f, sim.Rider(0).Balance);
            Assert.AreEqual(expected, sim.Rider(1).Balance, Tolerance);
        }

        [Test]
        public void ARacesHash_KnowsIt()
        {
            var config = RaceHarness.Config(2, tuning: _t);
            var plain = new RaceSimulation(config).ComputeHash();
            config.Riders[1].Stats = new RiderStats { Balance = 0.5f };
            Assert.AreNotEqual(plain, new RaceSimulation(config).ComputeHash());
        }
    }
}
