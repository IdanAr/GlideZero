using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// Ice and water have to be felt at race speed, where a patch the size of those on Back
    /// Alleys is crossed in half a second.
    /// </summary>
    public class SlickTests
    {
        const float At = 60f;
        const float Fast = 26f;

        static StreetRide Ride(ObstacleKind? kind, float lateral = 0f, float speed = Fast)
        {
            var bare = StreetRide.Straight();
            var obstacles = new List<TrackObstacle>();
            // The sizes on Back Alleys.
            if (kind == ObstacleKind.Ice) obstacles.Add(new TrackObstacle(ObstacleKind.Ice, At, 0f, 7f, 3f, 0f));
            if (kind == ObstacleKind.Puddle) obstacles.Add(new TrackObstacle(ObstacleKind.Puddle, At, 0f, 5f, 3f, 0f));
            var track = new TrackDefinition("slick", "Slick", false, bare.Main, 1, new Ramp[0], new BoostPad[0],
                new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f }, obstacles);
            return new StreetRide(track, speed: speed, s: At - 12f, lateral: lateral);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void Ice_SwingsTheBoardOut_EvenGoingStraight(float side)
        {
            var ride = Ride(ObstacleKind.Ice, side);
            var most = 0f;
            ride.For(1.8f, each: () => most = MathF.Max(most, ride.SlipDegrees * side));
            Assert.That(most, Is.InRange(25f, 50.1f));
            Assert.That((ride.State.Lateral - side) * side, Is.InRange(2f, 6f), "metres pushed toward the nearer edge");
        }

        [Test]
        public void Ice_CanBeSteeredAgainst()
        {
            var left = Ride(ObstacleKind.Ice, 1f).For(1.8f);
            var held = Ride(ObstacleKind.Ice, 1f).For(0.3f).For(1f, -0.6f).For(0.5f);
            Assert.Less(MathF.Abs(held.State.Lateral - 1f), 0.6f * MathF.Abs(left.State.Lateral - 1f));
        }

        [Test]
        public void Ice_SteersFarLessForAWhileAfter()
        {
            float Turned(ObstacleKind? kind)
            {
                var ride = Ride(kind);
                while (ride.State.S < At + 8f) ride.Tick();
                var from = ride.State.Heading;
                return MathF.Abs(ride.For(0.6f, 1f).State.Heading - from);
            }

            Assert.Less(Turned(ObstacleKind.Ice), 0.6f * Turned(null));
        }

        [Test]
        public void Ice_IsOverInTwoSeconds()
        {
            var ride = Ride(ObstacleKind.Ice, 1f).For(2.6f);
            Assert.Less(MathF.Abs(ride.SlipDegrees), 5f);
            Assert.AreEqual(0f, ride.State.IceTimer);
            Assert.AreEqual(1, ride.Count(MotorEvents.SlidOnIce), "told once a crossing");
        }

        [Test]
        public void Ice_WidensADrift()
        {
            float Turned(ObstacleKind? kind)
            {
                var ride = Ride(kind);
                ride.For(0.1f, 1f, 1f);
                Assert.AreEqual(1, ride.State.DriftSide);
                var before = ride.State.Heading;
                while (ride.State.S < At + 6f) ride.Tick(1f);
                return ride.State.Heading - before;
            }

            Assert.Less(Turned(ObstacleKind.Ice), 0.8f * Turned(null));
        }

        [Test]
        public void Water_TakesAQuarterOfTheSpeed()
        {
            var dry = Ride(null);
            var wet = Ride(ObstacleKind.Puddle);
            var least = Fast;
            dry.For(1f);
            wet.For(1f, each: () => least = MathF.Min(least, wet.State.Speed));
            Assert.That(least / dry.State.Speed, Is.InRange(0.6f, 0.78f));
            Assert.AreEqual(1, wet.Count(MotorEvents.HitWater));
            Assert.Greater(dry.State.S - wet.State.S, 2f, "metres lost");
        }

        [Test]
        public void Water_NeverStopsASlowRider()
        {
            var ride = Ride(ObstacleKind.Puddle, speed: 6f);
            ride.For(3f);
            Assert.Greater(ride.State.S, At + 5f);
        }

        [TestCase(ObstacleKind.Ice)]
        [TestCase(ObstacleKind.Puddle)]
        public void InTheAir_NothingHappens(ObstacleKind kind)
        {
            var ride = Ride(kind);
            ride.State.Airborne = true;
            ride.State.Height = 20f;
            ride.For(0.8f);
            Assert.IsFalse(ride.Happened(MotorEvents.SlidOnIce | MotorEvents.HitWater));
        }

        [Test]
        public void TheRace_TellsOfBoth()
        {
            foreach (var (kind, type) in new[] { (ObstacleKind.Ice, SimEventType.SlidOnIce), (ObstacleKind.Puddle, SimEventType.HitWater) })
            {
                var oval = TrackFixtures.TestOval();
                var track = new TrackDefinition("t", "T", false, oval.Main, 3, new Ramp[0], new BoostPad[0], new ItemBoxSlot[0],
                    new Shortcut[0], new[] { 1f, 2f, 3f }, new[] { new TrackObstacle(kind, 40f, 0f, 7f, 9f, 0f) });
                var sim = new RaceSimulation(RaceHarness.Config(2, track: track, tuning: TuningSet.Street()));
                var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
                inputs[0].Throttle = 1f;
                var told = 0;
                for (var i = 0; i < 900 && told == 0; i++)
                {
                    sim.Step(inputs);
                    foreach (var e in sim.EventsThisTick) if (e.Type == type && e.Rider == 0) told++;
                }
                Assert.AreEqual(1, told, $"{kind}");
            }
        }
    }
}
