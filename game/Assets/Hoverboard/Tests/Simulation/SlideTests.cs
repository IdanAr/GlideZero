using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>The nose leads, and the travel follows. Targets from docs/research/hoverboard-asdf-riding.md.</summary>
    public class SlideTests
    {
        [Test]
        public void Defaults_NeverSlip()
        {
            var ride = new StreetRide(tuning: new TuningSet());

            ride.For(2f, steer: 1f, each: () => Assert.AreEqual(0f, ride.State.Slip));
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void FullSteer_NoseLeadsTravel(float steer)
        {
            var ride = new StreetRide().For(0.6f, steer);

            Assert.That(ride.SlipDegrees * steer, Is.InRange(15f, 30f));
            Assert.AreEqual(ride.State.Heading + ride.State.Slip, ride.State.NoseHeading);
        }

        [Test]
        public void FullSteer_TurnsAtNinety()
        {
            // Round a bend as tight as the turn, or the heading would run into its limit.
            var ride = new StreetRide(StreetRide.Bend(14f, 200f)).For(0.6f, 1f);
            var turned = 0f;

            ride.For(0.5f, 1f, each: () =>
            {
                var frame = ride.Track.SampleRider(0, ride.State.S);
                turned += frame.Curvature * RiderMotor.AlongSpeed(in ride.State, frame.Curvature) * StreetRide.Dt;
            });
            var before = new StreetRide(StreetRide.Bend(14f, 200f)).For(0.6f, 1f).State.Heading;

            var rate = (turned + ride.State.Heading - before) * 180f / MathF.PI / 0.5f;
            TestContext.WriteLine($"travel turns {rate} degrees/s");
            Assert.That(rate, Is.InRange(80f, 105f));
        }

        [Test]
        public void Release_TravelCatchesUp()
        {
            var ride = new StreetRide().For(0.5f, 1f);

            ride.For(0.5f);

            Assert.Less(MathF.Abs(ride.SlipDegrees), 5f);
        }

        [Test]
        public void Slippery_SlidesFurther()
        {
            var tuning = TuningSet.Street();
            var r = new RiderState { Speed = 24f, YawRate = 1.58f };

            for (var i = 0; i < 90; i++) SlideRules.Turn(ref r, 0f, 0f, true, tuning, StreetRide.Dt);

            Assert.That(r.Slip * 180f / MathF.PI, Is.InRange(40f, 50f));
        }

        [Test]
        public void CleanCorner_CostsAboutFifteenPercent()
        {
            var ride = new StreetRide(StreetRide.Bend(20f), s: 0f);
            var quarter = MathF.PI / 2f * 20f;

            while (ride.State.S < quarter)
            {
                // Hold the middle of the road.
                var wanted = (MathF.Atan2(-ride.State.Lateral, 10f) - ride.State.NoseHeading) * 6f + ride.State.Speed / 20f;
                ride.Tick(Math.Clamp(wanted / RiderMotor.FullSteerRate(in ride.State, in ride.Rider, ride.Tuning), -1f, 1f));
            }

            TestContext.WriteLine($"exit at {ride.State.Speed} m/s");
            Assert.IsFalse(ride.Happened(MotorEvents.WallHit));
            Assert.That(ride.State.Speed / 24f, Is.InRange(0.8f, 0.9f));
        }

        [Test]
        public void Reversing_DoesNotSlip()
        {
            var ride = new StreetRide(speed: 0f);

            ride.For(1f, steer: 1f, brake: 1f);

            Assert.Less(ride.State.Speed, 0f);
            Assert.AreEqual(0f, ride.State.Slip);
        }

        [Test]
        public void Hash_ChangesWithSlip()
        {
            var a = new RaceSimulation(RaceHarness.Config(2));
            var b = new RaceSimulation(RaceHarness.Config(2));
            Assert.AreEqual(a.ComputeHash(), b.ComputeHash());

            b.EditRider(0).Slip = 0.1f;

            Assert.AreNotEqual(a.ComputeHash(), b.ComputeHash());
        }
    }
}
