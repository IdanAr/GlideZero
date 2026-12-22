using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    public class TrickTests
    {
        const float Dt = 1f / 60f;
        const float LipS = 110f;
        const sbyte Spin = 1;
        const sbyte Doubleback = 3;

        TuningSet _t;
        RiderTuning _tune;
        TrackDefinition _oval;
        TrickCatalog _catalog;
        int[] _loadout;

        [SetUp]
        public void SetUp()
        {
            _t = new TuningSet();
            _tune = StatModel.Derive(default(RiderStats), Boards.Allround, _t);
            _oval = TrackFixtures.TestOval();
            _catalog = TrickCatalog.Default;
            _loadout = new[] { 0, 1, 2, 7 };
        }

        static RiderInput Throttle() => Tap(-1, 0);

        static RiderInput Tap(sbyte slot, byte taps = 1)
        {
            var input = RiderInput.Neutral;
            input.Throttle = 1f;
            input.TrickSlot = slot;
            input.TrickTaps = taps;
            return input;
        }

        static RiderState Rider(float s = 102f, float speed = 28f) => new RiderState
        {
            S = s,
            Speed = speed,
            Progress = s,
            FinishTick = -1,
            Trick = TrickAttempt.None,
        };

        StepResult Step(ref RiderState r, RiderInput input) =>
            RiderStepper.Step(ref r, in input, _loadout, _catalog, in _tune, _t, _oval, Dt);

        StepResult RunUntil(ref RiderState r, MotorEvents wanted)
        {
            for (var i = 0; i < 600; i++)
            {
                var result = Step(ref r, Throttle());
                if ((result.Events & wanted) != 0) return result;
            }
            Assert.Fail($"no {wanted} within 10 s");
            return default(StepResult);
        }

        [Test]
        public void TrickPress_WhileSpunOutOrRespawning_IsIgnored()
        {
            var spun = Rider();
            spun.SpinTimer = 0.5f;
            Step(ref spun, Tap(Spin));

            var respawning = Rider();
            respawning.RespawnTimer = 0.5f;
            Step(ref respawning, Tap(Spin));

            Assert.AreEqual(-1, spun.Trick.Slot, "spun out");
            Assert.AreEqual(-1, respawning.Trick.Slot, "respawning");
        }

        [Test]
        public void RampMath_Airtime_At28_25Deg_Is1_385()
        {
            var airtime = RampMath.Airtime(28f, _oval.Ramps[0], _t.Gravity);

            TestContext.WriteLine($"airtime {airtime}");
            Assert.AreEqual(1.385f, airtime, 0.005f);
        }

        [Test]
        public void Ramp_RiderAt28_AirtimeMatchesRampMath()
        {
            var r = Rider();
            RunUntil(ref r, MotorEvents.Launched);
            Assert.IsTrue(r.Airborne);
            Assert.AreEqual(_oval.Ramps[0].LipHeight, r.Height);
            Assert.AreEqual(28f * MathF.Sin(25f * MathF.PI / 180f), r.VerticalVelocity, 1e-4f);

            var ticks = 0;
            var result = default(StepResult);
            while ((result.Events & MotorEvents.Landed) == 0 && ticks < 600)
            {
                result = Step(ref r, Throttle());
                ticks++;
            }

            var expected = RampMath.Airtime(28f, _oval.Ramps[0], _t.Gravity);
            TestContext.WriteLine($"airborne {ticks} ticks = {ticks * Dt} s, expected {expected} s");
            Assert.AreEqual(expected, ticks * Dt, 2f * Dt);
            Assert.IsFalse(r.Airborne);
            Assert.AreEqual(0f, r.Height);
            Assert.AreEqual(TrickOutcome.None, result.Outcome);
        }

        [Test]
        public void GroundHeight_RiderClimbsWedge_BeforeLaunch()
        {
            var r = Rider(s: 107f - 28f * Dt);

            var result = Step(ref r, Throttle());

            TestContext.WriteLine($"S {r.S}, height {r.Height}");
            Assert.AreEqual(107f, r.S, 1e-3f);
            Assert.IsFalse(r.Airborne);
            Assert.AreEqual(MotorEvents.None, result.Events);
            Assert.AreEqual(3f * MathF.Tan(25f * MathF.PI / 180f), r.Height, 0.01f);
        }

        [Test]
        public void ShortTrick_InWindow_Lands_AddsBoost()
        {
            var r = Rider();
            Step(ref r, Tap(Spin));

            var result = RunUntil(ref r, MotorEvents.Landed);

            TestContext.WriteLine($"{result.Outcome}, stored {r.BoostStored}");
            Assert.AreEqual(TrickOutcome.Landed, result.Outcome);
            Assert.AreEqual(0.45f * _t.BoostSecondsPerTrickSecond, r.BoostStored, 0.001f);
            Assert.AreEqual(0f, r.CrashTimer);
            Assert.AreEqual(-1, r.Trick.Slot);
        }

        [Test]
        public void TrickTooLong_Crashes()
        {
            var r = Rider();
            r.BoostActiveTimer = 10f;
            Step(ref r, Tap(Doubleback, 2));
            var speed = r.Speed;
            var result = default(StepResult);
            while ((result.Events & MotorEvents.Landed) == 0)
            {
                speed = r.Speed;
                result = Step(ref r, Throttle());
            }

            // The motor's own step on the landing tick comes before the crash.
            var expected = MathF.Min(speed + _tune.Accel * _t.BoostAccelMultiplier * Dt,
                _tune.MaxSpeed * _t.BoostSpeedMultiplier) * 0.4f;
            TestContext.WriteLine($"{result.Outcome}, speed {speed} -> {r.Speed}, crash {r.CrashTimer}");
            Assert.AreEqual(TrickOutcome.Crashed, result.Outcome);
            Assert.AreEqual(0.6f, r.CrashTimer);
            Assert.AreEqual(expected, r.Speed, 0.01f);
            Assert.AreEqual(0f, r.BoostActiveTimer);
            Assert.AreEqual(0f, r.BoostStored);
            Assert.AreEqual(-1, r.Trick.Slot);
        }

        [Test]
        public void DoubleTap_InWindow_PerformsBig()
        {
            var r = Rider();

            Step(ref r, Tap(Spin));
            Assert.IsFalse(r.Trick.IsBig);
            Step(ref r, Tap(Spin));

            Assert.IsFalse(r.Airborne);
            Assert.IsTrue(r.Trick.IsBig);
            Assert.AreEqual(_catalog[1].BigSeconds, r.Trick.Duration);
            RunUntil(ref r, MotorEvents.Landed);
            Assert.AreEqual(0.8f * _t.BoostSecondsPerTrickSecond, r.BoostStored, 0.001f);
        }

        [Test]
        public void SecondTap_AfterLaunchWithin0_2s_StillUpgradesToBig()
        {
            var r = Rider();
            Step(ref r, Tap(Spin));
            RunUntil(ref r, MotorEvents.Launched);
            for (var i = 0; i < 11; i++) Step(ref r, Throttle());

            // The 12th airborne tick is the last one inside 0.2 s.
            Step(ref r, Tap(Spin));

            Assert.IsTrue(r.Trick.IsBig);
            Assert.AreEqual(_catalog[1].BigSeconds, r.Trick.Duration);
            Assert.IsFalse(r.Trick.WindowOpen);
        }

        [Test]
        public void SecondTap_After0_2s_DoesNotUpgrade()
        {
            var r = Rider();
            Step(ref r, Tap(Spin));
            RunUntil(ref r, MotorEvents.Launched);
            for (var i = 0; i < 12; i++) Step(ref r, Throttle());

            Step(ref r, Tap(Spin));

            Assert.IsFalse(r.Trick.IsBig);
            Assert.AreEqual(_catalog[1].SmallSeconds, r.Trick.Duration);
        }

        [Test]
        public void FirstTap_AfterLaunch_StartsPerformingAtThePress()
        {
            var r = Rider();
            RunUntil(ref r, MotorEvents.Launched);
            for (var i = 0; i < 5; i++) Step(ref r, Throttle());

            Step(ref r, Tap(Spin));

            Assert.IsTrue(r.Trick.Performing);
            Assert.AreEqual(Dt, r.Trick.Elapsed, 1e-6f);
        }

        [Test]
        public void Tap_OutsideWindow_DoesNothing()
        {
            var r = Rider(s: 50f);

            Step(ref r, Tap(Spin, 2));
            Assert.AreEqual(-1, r.Trick.Slot);
            Assert.IsFalse(r.Trick.WindowOpen);

            var result = RunUntil(ref r, MotorEvents.Landed);
            Assert.AreEqual(TrickOutcome.None, result.Outcome);
            Assert.AreEqual(0f, r.CrashTimer);
            Assert.AreEqual(0f, r.BoostStored);
        }

        [Test]
        public void OtherSlot_InWindow_IsIgnored()
        {
            var r = Rider();

            Step(ref r, Tap(0));
            Step(ref r, Tap(2));

            Assert.AreEqual(0, r.Trick.Slot);
            Assert.AreEqual(_loadout[0], r.Trick.TrickIndex);
            Assert.AreEqual(1, r.Trick.Taps);
            Assert.IsFalse(r.Trick.IsBig);
        }

        [Test]
        public void Window_LeftWithoutLaunching_ResetsTheAttempt()
        {
            var r = Rider();
            Step(ref r, Tap(Spin));
            Assert.AreEqual(Spin, r.Trick.Slot);

            r.Speed = 0f;
            Step(ref r, RiderInput.Neutral);

            Assert.IsFalse(r.Trick.WindowOpen);
            Assert.AreEqual(-1, r.Trick.Slot);
        }

        [TestCase(0f, TrickOutcome.Crashed)]
        [TestCase(1f, TrickOutcome.Landed)]
        public void Balance_WidensLandingTolerance(float balance, TrickOutcome expected)
        {
            var duration = RampMath.Airtime(28f, _oval.Ramps[0], _t.Gravity) + 0.10f;
            _catalog = new TrickCatalog(new[]
            {
                new TrickDefinition("long", "Long", TrickKind.Grab, duration, duration),
            });
            _loadout = new[] { 0, 0, 0, 0 };
            _tune = StatModel.Derive(new RiderStats { Balance = balance }, Boards.Allround, _t);
            var r = Rider();
            Step(ref r, Tap(0));

            var result = default(StepResult);
            var remaining = 0f;
            while ((result.Events & MotorEvents.Landed) == 0)
            {
                remaining = r.Trick.Duration - r.Trick.Elapsed - (r.Trick.Performing ? Dt : 0f);
                result = Step(ref r, Throttle());
            }

            TestContext.WriteLine($"balance {balance}: remaining {remaining}, "
                + $"tolerance {_tune.LandingTolerance}, {result.Outcome}");
            Assert.AreEqual(expected, result.Outcome);
        }

        [Test]
        public void Crashed_IgnoresInput()
        {
            var r = Rider();
            Step(ref r, Tap(Doubleback, 2));
            RunUntil(ref r, MotorEvents.Landed);
            var ticks = 0;

            while (r.CrashTimer > 0f)
            {
                var before = r.Speed;
                Step(ref r, Throttle());
                Assert.Less(r.Speed, before);
                ticks++;
            }

            TestContext.WriteLine($"crashed for {ticks} ticks, speed {r.Speed}");
            Assert.AreEqual(36, ticks);
        }

        [Test]
        public void CrashTimer_Of0_8s_Lasts48Ticks()
        {
            var r = Rider(s: 20f);
            r.CrashTimer = 0.8f;
            r.WobbleTimer = 0.8f;
            r.SpinTimer = 0.8f;

            for (var i = 0; i < 48; i++) Step(ref r, Throttle());

            Assert.AreEqual(0f, r.CrashTimer);
            Assert.AreEqual(0f, r.WobbleTimer);
            Assert.AreEqual(0f, r.SpinTimer);
        }

        [Test]
        public void Crash_CostsAboutOneSecond()
        {
            var clean = Rider(s: 90f);
            var crashed = Rider(s: 90f);
            const float Finish = 390f;
            var cleanTicks = 0;
            var crashedTicks = 0;

            while (clean.Progress < Finish && cleanTicks < 3600)
            {
                Step(ref clean, Throttle());
                cleanTicks++;
            }
            var didCrash = false;
            while (crashed.Progress < Finish && crashedTicks < 3600)
            {
                var tap = crashed.Trick.WindowOpen && crashed.Trick.Slot < 0;
                var result = Step(ref crashed, tap ? Tap(Doubleback, 2) : Throttle());
                didCrash |= result.Outcome == TrickOutcome.Crashed;
                crashedTicks++;
            }

            var gap = (crashedTicks - cleanTicks) * Dt;
            TestContext.WriteLine($"clean {cleanTicks} ticks, crashed {crashedTicks} ticks, gap {gap} s");
            Assert.IsTrue(didCrash);
            Assert.That(gap, Is.InRange(0.85f, 1.30f));
        }

        [Test]
        public void Catalog_Default_HasEightTricks_BigLongerThanSmall()
        {
            var ids = new[] { "grab", "spin", "kickflip", "tailwhip", "backflip", "superman",
                "corkscrew", "doubleback" };

            Assert.AreEqual(8, _catalog.All.Count);
            for (var i = 0; i < 8; i++)
            {
                Assert.AreEqual(ids[i], _catalog[i].Id);
                Assert.Greater(_catalog[i].BigSeconds, _catalog[i].SmallSeconds);
            }
        }

        [TestCase(new[] { 0, 1, 2, 3 }, true)]
        [TestCase(new[] { 0, 1, 2 }, false)]
        [TestCase(new[] { 0, 0, 1, 2 }, false)]
        [TestCase(new[] { 0, 1, 2, 8 }, false)]
        [TestCase(new[] { -1, 1, 2, 3 }, false)]
        [TestCase(null, false)]
        public void ValidateLoadout_Cases(int[] loadout, bool valid) =>
            Assert.AreEqual(valid, _catalog.ValidateLoadout(loadout));
    }
}
