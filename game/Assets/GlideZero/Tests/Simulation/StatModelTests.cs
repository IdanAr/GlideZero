using System;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    public class StatModelTests
    {
        const float Tolerance = 1e-4f;

        static RiderTuning DeriveAllround(RiderStats stats) =>
            StatModel.Derive(stats, Boards.Allround, new TuningSet());

        static float[] Multipliers(BoardDefinition b) =>
            new[] { b.MaxSpeedMul, b.AccelMul, b.GripMul, b.LateralAccelMul };

        [Test]
        public void Derive_ZeroStatsAllround_EqualsBaseValues()
        {
            var tuning = DeriveAllround(default);

            Assert.AreEqual(28f, tuning.MaxSpeed, Tolerance);
            Assert.AreEqual(9f, tuning.Accel, Tolerance);
            Assert.AreEqual(6f, tuning.Grip, Tolerance);
            Assert.AreEqual(30f, tuning.MaxLateralAccel, Tolerance);
            Assert.AreEqual(0.05f, tuning.LandingTolerance, Tolerance);
        }

        [Test]
        public void Derive_FullTopSpeed_AddsTheTopSpeedBonus()
        {
            var tuning = DeriveAllround(new RiderStats { TopSpeed = 1f });

            Assert.AreEqual(28f * (1f + new TuningSet().MaxSpeedBonusAtFullStat), tuning.MaxSpeed, Tolerance);
        }

        [Test]
        public void Derive_FullAcceleration_RaisesOnlyAccel()
        {
            var tuning = DeriveAllround(new RiderStats { Acceleration = 1f });

            Assert.AreEqual(9f * (1f + new TuningSet().AccelBonusAtFullStat), tuning.Accel, Tolerance);
            Assert.AreEqual(28f, tuning.MaxSpeed, Tolerance);
            Assert.AreEqual(6f, tuning.Grip, Tolerance);
        }

        [Test]
        public void Derive_FullCornering_RaisesGripAndLateralAccel()
        {
            var tuning = DeriveAllround(new RiderStats { Cornering = 1f });

            Assert.AreEqual(7.5f, tuning.Grip, Tolerance);
            Assert.AreEqual(30f * (1f + new TuningSet().LateralAccelBonusAtFullStat), tuning.MaxLateralAccel, Tolerance);
            Assert.AreEqual(9f, tuning.Accel, Tolerance);
        }

        [Test]
        public void Derive_FullBalance_LandingToleranceIs0_15()
        {
            var tuning = DeriveAllround(new RiderStats { Balance = 1f });

            Assert.AreEqual(0.15f, tuning.LandingTolerance, Tolerance);
        }

        [Test]
        public void Derive_Cornering_CutsWhatADriftCosts()
        {
            var t = TuningSet.Street();
            Assert.AreEqual(t.DriftSpeedLoss, StatModel.Derive(default, Boards.Allround, t).DriftSpeedLoss, Tolerance);
            Assert.AreEqual(t.DriftSpeedLoss * (1f - t.DriftLossCutAtFullStat),
                StatModel.Derive(new RiderStats { Cornering = 1f }, Boards.Allround, t).DriftSpeedLoss, Tolerance);
        }

        [Test]
        public void Derive_AppliesEachBoardMultiplier()
        {
            var tuning = StatModel.Derive(default, Boards.Rocket, new TuningSet());

            Assert.AreEqual(28f * Boards.Rocket.MaxSpeedMul, tuning.MaxSpeed, Tolerance);
            Assert.AreEqual(9f * Boards.Rocket.AccelMul, tuning.Accel, Tolerance);
            Assert.AreEqual(6f * Boards.Rocket.GripMul, tuning.Grip, Tolerance);
            Assert.AreEqual(30f * Boards.Rocket.LateralAccelMul, tuning.MaxLateralAccel, Tolerance);
        }

        [Test]
        public void Derive_ClampsStats()
        {
            AssertSameTuning(Uniform(1f), Uniform(5f));
            AssertSameTuning(Uniform(0f), Uniform(-1f));
            AssertSameTuning(Uniform(0f), Uniform(float.NaN));
        }

        [Test]
        public void Derive_NullBoard_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => StatModel.Derive(RiderStats.Full, null, new TuningSet()));
        }

        [Test]
        public void RiderStats_Full_HasEveryStatAtOne()
        {
            var full = RiderStats.Full;

            Assert.AreEqual(1f, full.TopSpeed);
            Assert.AreEqual(1f, full.Acceleration);
            Assert.AreEqual(1f, full.Cornering);
            Assert.AreEqual(1f, full.Balance);
        }

        [Test]
        public void Boards_All_ListsTheThreeBoardsInOrder()
        {
            CollectionAssert.AreEqual(
                new[] { Boards.Allround, Boards.Rocket, Boards.Carver }, Boards.All);
            Assert.AreEqual("allround", Boards.Allround.Id);
            Assert.AreEqual("rocket", Boards.Rocket.Id);
            Assert.AreEqual("carver", Boards.Carver.Id);
        }

        [Test]
        public void Boards_EachPairDiffersInAtLeastTwoMultipliers()
        {
            foreach (var a in Boards.All)
            foreach (var b in Boards.All)
            {
                if (a == b) continue;
                var ma = Multipliers(a);
                var mb = Multipliers(b);
                var differing = 0;
                for (var i = 0; i < ma.Length; i++)
                    if (ma[i] != mb[i]) differing++;
                Assert.GreaterOrEqual(differing, 2, $"{a.Id} vs {b.Id}");
            }
        }

        [Test]
        public void Boards_KeepTheirCharacters()
        {
            foreach (var other in new[] { Boards.Allround, Boards.Carver })
            {
                Assert.Greater(Boards.Rocket.MaxSpeedMul, other.MaxSpeedMul, "Rocket is the fastest");
                Assert.Less(Boards.Rocket.LateralAccelMul, other.LateralAccelMul, "and turns worst");
            }
            Assert.Less(Boards.Carver.MaxSpeedMul, Boards.Allround.MaxSpeedMul, "Carver is slower");
            Assert.Greater(Boards.Carver.LateralAccelMul, Boards.Allround.LateralAccelMul, "and turns best");
        }

        [Test]
        public void Boards_NoBoardBeatsAnotherOnEveryMultiplier()
        {
            foreach (var a in Boards.All)
            foreach (var b in Boards.All)
            {
                if (a == b) continue;
                var ma = Multipliers(a);
                var mb = Multipliers(b);
                var worseSomewhere = false;
                for (var i = 0; i < ma.Length; i++)
                    if (ma[i] < mb[i]) worseSomewhere = true;
                Assert.IsTrue(worseSomewhere, $"{a.Id} is at least as good as {b.Id} everywhere");
            }
        }

        [Test]
        public void TuningSet_Clone_IsIndependent()
        {
            var original = new TuningSet { BaseMaxSpeed = 30f };

            var clone = original.Clone();
            Assert.AreEqual(30f, clone.BaseMaxSpeed);

            clone.BaseMaxSpeed = 40f;
            original.BoostItemSeconds = 9f;

            Assert.AreEqual(30f, original.BaseMaxSpeed);
            Assert.AreEqual(1.5f, clone.BoostItemSeconds);
        }

        static RiderTuning Uniform(float value) => DeriveAllround(new RiderStats
        {
            TopSpeed = value,
            Acceleration = value,
            Cornering = value,
            Balance = value,
        });

        static void AssertSameTuning(RiderTuning expected, RiderTuning actual)
        {
            Assert.AreEqual(expected.MaxSpeed, actual.MaxSpeed);
            Assert.AreEqual(expected.Accel, actual.Accel);
            Assert.AreEqual(expected.Grip, actual.Grip);
            Assert.AreEqual(expected.MaxLateralAccel, actual.MaxLateralAccel);
            Assert.AreEqual(expected.LandingTolerance, actual.LandingTolerance);
        }
    }
}
