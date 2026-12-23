using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>A tap of the brake while steering kicks the board sideways: tight turns, and a boost for a real one.</summary>
    public class KickDriftTests
    {
        const float Degrees = 180f / MathF.PI;

        static StreetRide Kicked(TrackDefinition track = null, float speed = 24f, float steer = 1f, float s = 20f)
        {
            var ride = new StreetRide(track, speed: speed, s: s);
            ride.Tick(steer, brake: 1f);
            return ride;
        }

        [Test]
        public void TapWhileSteering_StartsADrift()
        {
            var ride = Kicked(speed: 12f);

            Assert.AreEqual(1, ride.State.DriftSide);
            Assert.IsTrue(ride.Happened(MotorEvents.DriftStarted));
        }

        [Test]
        public void TapJustBeforeSteering_StartsADrift()
        {
            var ride = new StreetRide();
            ride.For(0.05f, brake: 1f).For(0.08f);

            ride.Tick(-1f);

            Assert.AreEqual(-1, ride.State.DriftSide);
        }

        [TestCase(0.2f, 24f, false)]
        [TestCase(1f, 9f, false)]
        [TestCase(1f, 24f, true)]
        public void Tap_NeedsSteerSpeedAndGround(float steer, float speed, bool airborne)
        {
            var ride = new StreetRide(speed: speed);
            ride.State.Airborne = airborne;
            ride.State.Height = airborne ? 3f : 0f;

            ride.Tick(steer, brake: 1f);

            Assert.AreEqual(0, ride.State.DriftSide);
        }

        [Test]
        public void HeldBrakeIntoACorner_OnlyBrakes()
        {
            var ride = new StreetRide().For(0.3f, brake: 1f);
            var before = ride.State.Speed;

            ride.For(0.1f, steer: 1f, brake: 1f);

            Assert.IsFalse(ride.Happened(MotorEvents.DriftStarted));
            Assert.Less(before, 20f);
            Assert.Less(ride.State.Speed, before - 2f);
        }

        [Test]
        public void Drift_SwingsTheNose()
        {
            var ride = Kicked().For(0.3f, 1f);

            Assert.That(ride.SlipDegrees, Is.InRange(35f, 50.01f));
        }

        [Test]
        public void Drift_TakesATwelveMetreHairpin()
        {
            var path = TrackFixtures.Arc(12f, true, 9f);
            var ride = new StreetRide(StreetRide.Bare(path), s: 0f);
            ride.Tick(1f, brake: 1f);

            while (ride.State.S < path.Length - 2f)
            {
                // Tighter when outside of the line or pointing out of the bend.
                var share = 0.75f - 0.1f * -ride.State.Lateral - ride.State.Heading;
                ride.Tick(Math.Clamp(share, 0.1f, 1f));
                Assert.Less(ride.Events.Count, 600, "never got round");
            }

            TestContext.WriteLine($"round in {ride.Events.Count / 60f} s, exit at {ride.State.Speed} m/s");
            Assert.IsFalse(ride.Happened(MotorEvents.WallHit));
            Assert.IsFalse(ride.Happened(MotorEvents.DriftEnded));
        }

        [TestCase(1f, 105f, 125f)]
        [TestCase(0.3f, 60f, 85f)]
        public void Steer_TightensAndWidens(float steer, float least, float most)
        {
            var ride = Kicked(steer: steer).For(0.35f, steer);
            var before = ride.HeadingDegrees;

            ride.For(0.2f, steer);

            Assert.That((ride.HeadingDegrees - before) / 0.2f, Is.InRange(least, most));
        }

        [Test]
        public void CentredForTwoTicks_KeepsDrifting()
        {
            var ride = Kicked().For(0.3f, 1f).For(2f / 60f);
            ride.Tick(1f);
            Assert.AreEqual(1, ride.State.DriftSide);
            ride.For(4f / 60f);
            Assert.AreEqual(1, ride.State.DriftSide, "the first pause must not count");

            ride.For(0.05f);

            Assert.AreEqual(0, ride.State.DriftSide);
        }

        [Test]
        public void ReversedSteer_EndsItAtOnce()
        {
            var ride = Kicked().For(0.3f, 1f);

            ride.Tick(-1f);

            Assert.AreEqual(0, ride.State.DriftSide);
        }

        [Test]
        public void TooSlow_EndsWithoutPay()
        {
            var ride = Kicked(StreetRide.Bend(14f, 400f), s: 0f).For(1.5f, 1f);
            Assert.AreEqual(2, SlideRules.ChargeLevel(in ride.State, ride.Tuning));
            ride.State.Speed = 7.5f;

            ride.Tick(1f, brake: 1f);

            AssertEndedUnpaid(ride);
        }

        [Test]
        public void HittingAWall_EndsWithoutPay()
        {
            var ride = Kicked(StreetRide.Bend(40f), s: 0f);

            for (var i = 0; i < 300 && !ride.Happened(MotorEvents.WallHit); i++) ride.Tick(1f);

            Assert.IsTrue(ride.Happened(MotorEvents.WallHit));
            AssertEndedUnpaid(ride);
        }

        static void AssertEndedUnpaid(StreetRide ride)
        {
            Assert.IsTrue(ride.Happened(MotorEvents.DriftEnded));
            Assert.IsFalse(ride.Happened(MotorEvents.DriftPaidFirst | MotorEvents.DriftPaidSecond));
            Assert.AreEqual(0, ride.State.DriftSide);
            Assert.AreEqual(0f, ride.State.BoostActiveTimer);
        }

        [TestCase(0.8f, 1, 0.5f)]
        [TestCase(1.45f, 2, 1f)]
        public void CleanEnd_Pays(float seconds, int level, float boost)
        {
            var ride = Kicked(StreetRide.Bend(14f, 400f), s: 0f).For(seconds, 1f);
            Assert.AreEqual(level, SlideRules.ChargeLevel(in ride.State, ride.Tuning));
            Assert.AreEqual(level, ride.Count(MotorEvents.DriftCharged));

            ride.Tick(-1f);

            Assert.IsTrue(ride.Happened(level == 1 ? MotorEvents.DriftPaidFirst : MotorEvents.DriftPaidSecond));
            Assert.AreEqual(boost, ride.State.BoostActiveTimer, 1e-4f);
        }

        [Test]
        public void ShortDrift_PaysNothing()
        {
            var ride = Kicked(StreetRide.Bend(14f, 400f), s: 0f).For(0.4f, 1f);

            ride.Tick(-1f);

            AssertEndedUnpaid(ride);
        }

        [Test]
        public void WeavingDownAStraight_PaysNothing()
        {
            var weaving = new StreetRide();
            var straight = new StreetRide();
            for (var i = 0; i < 10; i++)
            {
                var side = i % 2 == 0 ? 1f : -1f;
                weaving.Tick(side, brake: 1f);
                weaving.For(59f / 60f, side, each: () => Assert.AreEqual(0f, weaving.State.BoostActiveTimer));
            }
            straight.For(10f);

            Assert.GreaterOrEqual(weaving.Count(MotorEvents.DriftStarted), 9);
            Assert.Less(weaving.State.S, straight.State.S - 5f);
        }

        [Test]
        public void ShortPress_DoesNotSlow()
        {
            var ride = new StreetRide();
            var least = 24f * (1f - ride.Tuning.DriftSpeedLoss);

            ride.For(0.15f, 1f, brake: 1f, each: () => Assert.Greater(ride.State.Speed, 22.8f));
            ride.For(1f, 1f, each: () => Assert.GreaterOrEqual(ride.State.Speed, least));
        }

        [Test]
        public void LettingGo_StraightensMostlyByTheNose()
        {
            var ride = Kicked().For(0.3f, 1f);
            ride.Tick(-0.01f);
            ride.For(0.1f);
            Assert.AreEqual(0, ride.State.DriftSide);
            var heading = ride.State.Heading;
            var slip = ride.State.Slip;

            ride.For(0.1f);

            var given = slip - ride.State.Slip;
            Assert.Greater(given, 0f);
            // The assist also turns the heading back a little.
            Assert.That((ride.State.Heading - heading) / given, Is.InRange(-0.3f, 0.35f));
            Assert.Less(MathF.Abs(slip - ride.State.Slip) * Degrees, 45f, "no jump");
        }

        [Test]
        public void Classic_TapOnlyBrakes()
        {
            var ride = new StreetRide(tuning: new TuningSet());

            ride.Tick(1f, brake: 1f);

            Assert.AreEqual(0, ride.State.DriftSide);
            Assert.Less(ride.State.Speed, 24f);
        }

        [Test]
        public void FinishedRider_StopsDrifting()
        {
            var sim = new RaceSimulation(RaceHarness.Config(2, tuning: TuningSet.Street()));
            var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
            ref var r = ref sim.EditRider(0);
            r.Progress = 3f * sim.Config.Track.LapLength - 0.1f;
            r.Speed = 24f;
            inputs[0].Steer = 1f;
            inputs[0].Throttle = 1f;
            inputs[0].Brake = 1f;

            sim.Step(inputs);
            Assert.GreaterOrEqual(sim.Rider(0).FinishTick, 0);

            Assert.AreEqual(0, sim.Rider(0).DriftSide);
            for (var i = 0; i < 60; i++)
            {
                sim.Step(inputs);
                Assert.AreEqual(0, sim.Rider(0).DriftSide);
            }
        }

        [Test]
        public void Race_ReportsTheDriftAndItsPay()
        {
            var sim = new RaceSimulation(RaceHarness.Config(2, tuning: TuningSet.Street()));
            var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
            // Into the oval's right-hand bend.
            ref var r = ref sim.EditRider(0);
            r.S = 195f;
            r.Progress = 195f;
            r.Speed = 24f;
            inputs[0].Steer = 1f;
            inputs[0].Throttle = 1f;
            inputs[0].Brake = 1f;
            var seen = new System.Collections.Generic.List<SimEvent>();

            for (var i = 0; i < 45; i++)
            {
                sim.Step(inputs);
                seen.AddRange(sim.EventsThisTick);
                inputs[0].Brake = 0f;
                // Held in the bend, whatever the drift would do on its own.
                sim.EditRider(0).Lateral = 0f;
                sim.EditRider(0).Heading = 0f;
            }
            inputs[0].Steer = -1f;
            sim.Step(inputs);
            seen.AddRange(sim.EventsThisTick);

            Assert.IsTrue(seen.Exists(e => e.Type == SimEventType.DriftStarted && e.Rider == 0));
            Assert.IsTrue(seen.Exists(e => e.Type == SimEventType.DriftCharged && e.Value == 1));
            Assert.IsTrue(seen.Exists(e => e.Type == SimEventType.DriftEnded && e.Value == 1));
            Assert.IsTrue(seen.Exists(e => e.Type == SimEventType.BoostStarted && e.Rider == 0));
        }
    }
}
