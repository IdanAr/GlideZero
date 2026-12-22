using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    public class BoostTests
    {
        const float Dt = 1f / 60f;

        TuningSet _t;
        RiderTuning _tune;
        TrackDefinition _oval;
        readonly int[] _loadout = { 0, 1, 2, 3 };

        [SetUp]
        public void SetUp()
        {
            _t = new TuningSet();
            _tune = StatModel.Derive(default(RiderStats), Boards.Allround, _t);
            _oval = TrackFixtures.TestOval();
        }

        static RiderInput Input(bool boost = false)
        {
            var input = RiderInput.Neutral;
            input.Throttle = 1f;
            input.Boost = boost;
            return input;
        }

        static RiderState Rider(float s = 0f, float speed = 28f, float stored = 0f) => new RiderState
        {
            S = s,
            Speed = speed,
            Progress = s,
            BoostStored = stored,
            FinishTick = -1,
            Trick = TrickAttempt.None,
        };

        StepResult Step(ref RiderState r, RiderInput input) => RiderStepper.Step(
            ref r, in input, _loadout, TrickCatalog.Default, in _tune, _t, _oval, Dt);

        [Test]
        public void Boost_Press_SpendsOneCharge()
        {
            var r = Rider(stored: 4f);

            var result = Step(ref r, Input(boost: true));

            Assert.IsTrue(result.BoostStarted);
            Assert.AreEqual(1.5f, r.BoostActiveTimer);
            Assert.AreEqual(2.5f, r.BoostStored);
        }

        [Test]
        public void Boost_PressWhileActive_Extends_WithoutANewStart()
        {
            var r = Rider(stored: 2f);
            Step(ref r, Input(boost: true));

            var result = Step(ref r, Input(boost: true));

            Assert.IsFalse(result.BoostStarted);
            Assert.AreEqual(1.5f - Dt + 0.5f, r.BoostActiveTimer, 1e-5f);
            Assert.AreEqual(0f, r.BoostStored);
        }

        [Test]
        public void Boost_Press_WithNothingStored_DoesNothing()
        {
            var r = Rider();

            var result = Step(ref r, Input(boost: true));

            Assert.IsFalse(result.BoostStarted);
            Assert.AreEqual(0f, r.BoostActiveTimer);
            Assert.AreEqual(0f, r.BoostStored);
        }

        [Test]
        public void Boost_Press_WhileCrashed_CostsNothing()
        {
            var r = Rider(stored: 4f);
            r.CrashTimer = 0.5f;

            var result = Step(ref r, Input(boost: true));

            Assert.IsFalse(result.BoostStarted);
            Assert.AreEqual(0f, r.BoostActiveTimer);
            Assert.AreEqual(4f, r.BoostStored);
        }

        [Test]
        public void Boost_Press_WhileSpunOut_CostsNothing()
        {
            var r = Rider(stored: 4f);
            r.SpinTimer = 0.5f;

            var result = Step(ref r, Input(boost: true));

            Assert.IsFalse(result.BoostStarted);
            Assert.AreEqual(0f, r.BoostActiveTimer);
            Assert.AreEqual(4f, r.BoostStored);
        }

        [Test]
        public void Boost_Press_WhileRespawning_CostsNothing()
        {
            var r = Rider(stored: 4f);
            r.RespawnTimer = 0.5f;

            var result = Step(ref r, Input(boost: true));

            Assert.IsFalse(result.BoostStarted);
            Assert.AreEqual(0f, r.BoostActiveTimer);
            Assert.AreEqual(4f, r.BoostStored);
        }

        [Test]
        public void Boost_RaisesTopSpeedByTheMultiplier_ThenDecays()
        {
            var r = Rider(stored: 4f);
            Step(ref r, Input(boost: true));
            var peak = r.Speed;

            var ticks = 1;
            while (r.BoostActiveTimer > 0f && ticks < 600)
            {
                peak = r.Speed > peak ? r.Speed : peak;
                Step(ref r, Input());
                ticks++;
            }
            // Long enough to coast from the boosted top speed back down to the normal one.
            var decayTicks = (int)MathF.Ceiling(
                _tune.MaxSpeed * (_t.BoostSpeedMultiplier - 1f) / _t.CoastDecel * SimConstants.TickRate) + 1;
            for (var i = 0; i < decayTicks; i++) Step(ref r, Input());

            TestContext.WriteLine($"peak {peak}, boost ran {ticks} ticks, {decayTicks} ticks later {r.Speed}");
            Assert.AreEqual(_tune.MaxSpeed * _t.BoostSpeedMultiplier, peak, 0.1f);
            Assert.LessOrEqual(r.Speed, 28.1f);
        }

        [Test]
        public void BoostPad_GivesOneSecond_WithoutSpendingStored()
        {
            _oval = TrackFixtures.TestOval(withBoostPad: true);
            var r = Rider(s: 29f, stored: 2f);
            var starts = 0;
            var highest = 0f;

            for (var i = 0; i < 30; i++)
            {
                if (Step(ref r, Input()).BoostStarted) starts++;
                highest = r.BoostActiveTimer > highest ? r.BoostActiveTimer : highest;
            }

            TestContext.WriteLine($"starts {starts}, highest {highest}, left {r.BoostActiveTimer}");
            Assert.AreEqual(1, starts);
            Assert.AreEqual(1f, highest);
            Assert.Less(r.BoostActiveTimer, 1f);
            Assert.Greater(r.BoostActiveTimer, 0f);
            Assert.AreEqual(2f, r.BoostStored);
        }

        [Test]
        public void BoostPad_BesideThePad_DoesNothing()
        {
            _oval = TrackFixtures.TestOval(withBoostPad: true);
            var r = Rider(s: 31f);
            r.Lateral = 3f;

            Assert.IsFalse(Step(ref r, Input()).BoostStarted);
            Assert.AreEqual(0f, r.BoostActiveTimer);
        }

        [Test]
        public void BoostReward_CappedAtFour()
        {
            var r = Rider(stored: 3.5f);

            BoostSystem.AddReward(ref r, 2f, _t);

            Assert.AreEqual(4f, r.BoostStored);
        }
    }
}
