using System;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>Walls hurt: a graze scrapes, a real hit stumbles, a steep one throws the rider off.</summary>
    public class HitTests
    {
        const float Radians = MathF.PI / 180f;

        /// <summary>A rider at 24 m/s just short of the right wall of an 18 m road, travelling at an angle into it.</summary>
        static StreetRide AtTheWall(float degrees, float speed = 24f)
        {
            var ride = new StreetRide(StreetRide.Straight(halfWidth: 9f), speed: speed, lateral: 7.99f);
            ride.State.Heading = degrees * Radians;
            return ride;
        }

        static StreetRide Hit(StreetRide ride)
        {
            for (var i = 0; i < 30 && !ride.Happened(MotorEvents.WallHit); i++) ride.Tick();
            Assert.IsTrue(ride.Happened(MotorEvents.WallHit));
            return ride;
        }

        [Test]
        public void Wall_At10_Scrapes()
        {
            var ride = Hit(AtTheWall(10f));

            Assert.Greater(ride.State.Speed, 24f * 0.9f);
            Assert.IsFalse(ride.Happened(MotorEvents.Stumbled | MotorEvents.Fell));
        }

        [Test]
        public void Wall_At35_Stumbles()
        {
            var ride = Hit(AtTheWall(35f));

            Assert.IsTrue(ride.Happened(MotorEvents.Stumbled));
            Assert.IsFalse(ride.Happened(MotorEvents.Fell));
            Assert.AreEqual(12f, ride.State.Speed, 0.5f);
            Assert.AreEqual(0.4f, ride.State.StumbleTimer, 0.02f);
            Assert.Less(ride.State.Heading, 0f, "points away from the wall");
        }

        [Test]
        public void Wall_At60_Falls()
        {
            var ride = Hit(AtTheWall(60f));

            Assert.IsTrue(ride.Happened(MotorEvents.Fell));
            Assert.AreEqual(4.8f, ride.State.Speed, 0.3f);
            Assert.AreEqual(1f, ride.State.CrashTimer, 0.02f);
        }

        [Test]
        public void SlowIntoAWall_NeverFalls()
        {
            var ride = Hit(AtTheWall(70f, speed: 5f));

            Assert.IsFalse(ride.Happened(MotorEvents.Stumbled | MotorEvents.Fell));
        }

        [TestCase(1.4f, HitResult.Stumble)]
        [TestCase(1.6f, HitResult.Fall)]
        public void AfterAFall_NoFallFor1500ms(float afterGettingUp, HitResult expected)
        {
            var ride = Hit(AtTheWall(60f));
            while (ride.State.CrashTimer > 0f) ride.Tick();
            ride.For(afterGettingUp);
            ride.State.Speed = 24f;

            Assert.AreEqual(expected, HitRules.Hit(ref ride.State, 60f * Radians, ride.Tuning));
        }

        [Test]
        public void GettingUpAtTheWall_CanRideAway()
        {
            var ride = Hit(AtTheWall(60f));
            while (ride.State.CrashTimer > 0f) ride.Tick();

            for (var i = 0; i < 120 && ride.State.Lateral > 3f; i++)
                ride.Tick(ride.State.Heading > -0.6f ? -1f : 0f);

            Assert.LessOrEqual(ride.State.Lateral, 3f);
            Assert.AreEqual(1, ride.Count(MotorEvents.Fell));
        }

        [Test]
        public void Stumbling_DoesNotRestart()
        {
            var ride = Hit(AtTheWall(35f)).For(0.2f);
            var left = ride.State.StumbleTimer;

            var hit = HitRules.Hit(ref ride.State, 35f * Radians, ride.Tuning);

            Assert.AreEqual(HitResult.Scrape, hit);
            Assert.Greater(left, 0.1f);
            Assert.AreEqual(left, ride.State.StumbleTimer);
        }

        [Test]
        public void Stumbling_SteersWeakly()
        {
            var steady = new StreetRide();
            var stumbling = new StreetRide();
            stumbling.State.StumbleTimer = 0.4f;

            steady.For(0.2f, 1f);
            stumbling.For(0.2f, 1f);

            Assert.Less(stumbling.State.YawRate, steady.State.YawRate * 0.4f);
        }

        [Test]
        public void AHit_EndsTheDriftAndClosesTheSlip()
        {
            var ride = new StreetRide();
            ride.Tick(1f, brake: 1f);
            ride.For(0.3f, 1f);
            Assert.AreEqual(1, ride.State.DriftSide);

            HitRules.Hit(ref ride.State, 35f * Radians, ride.Tuning);

            Assert.AreEqual(0, ride.State.DriftSide);
            Assert.AreEqual(0f, ride.State.Slip);
        }

        [Test]
        public void Classic_WallsAsBefore()
        {
            var tuning = new TuningSet();
            var ride = new StreetRide(StreetRide.Straight(halfWidth: 9f), tuning, lateral: 8.49f);
            ride.State.Heading = 60f * Radians;

            Hit(ride);

            Assert.IsFalse(ride.Happened(MotorEvents.Stumbled | MotorEvents.Fell));
            Assert.AreEqual(0f, ride.State.CrashTimer);
        }
    }
}
