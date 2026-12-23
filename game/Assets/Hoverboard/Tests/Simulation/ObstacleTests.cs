using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using AllocatingGCMemoryConstraint = UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>Things on the road: barrels tip, tyres bounce, concrete stops, puddles and ice slide.</summary>
    public class ObstacleTests
    {
        const float At = 60f;

        readonly List<SimEvent> _seen = new List<SimEvent>();
        RiderInput[] _inputs;

        static readonly TrackObstacle Barrel = new TrackObstacle(ObstacleKind.Barrel, At, 0f, 0.6f, 0.6f, 1.8f);
        static readonly TrackObstacle Tyres = new TrackObstacle(ObstacleKind.TyreStack, At, 0f, 1f, 1f, 1.5f);
        static readonly TrackObstacle Block = new TrackObstacle(ObstacleKind.ConcreteBlock, At, 0f, 0.8f, 2f, 1.6f);

        static TrackDefinition With(params TrackObstacle[] obstacles)
        {
            var oval = TrackFixtures.TestOval();
            return new TrackDefinition("test", "Test", false, oval.Main, 3, new Ramp[0], new BoostPad[0],
                new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f }, obstacles);
        }

        /// <summary>Racing, with rider 0 set down at s and lateral, and rider 1 far away.</summary>
        RaceSimulation Racing(TrackDefinition track, float s, float lateral = 0f, float speed = 24f,
            float heading = 0f)
        {
            _seen.Clear();
            _inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            var sim = new RaceSimulation(RaceHarness.Config(2, track: track, tuning: TuningSet.Street()));
            while (sim.Phase == RacePhase.Countdown) sim.Step(_inputs);
            Place(sim, 1, 400f, 5f, 0f, 0f);
            Place(sim, 0, s, lateral, speed, heading);
            _inputs[0].Throttle = 1f;
            return sim;
        }

        static void Place(RaceSimulation sim, int i, float s, float lateral, float speed, float heading)
        {
            ref var r = ref sim.EditRider(i);
            r.S = s;
            r.Progress = s;
            r.Lateral = lateral;
            r.Speed = speed;
            r.Heading = heading;
        }

        void Run(RaceSimulation sim, float seconds, Action each = null)
        {
            for (var i = 0; i < (int)MathF.Round(seconds * 60f); i++)
            {
                sim.Step(_inputs);
                _seen.AddRange(sim.EventsThisTick);
                each?.Invoke();
            }
        }

        int Count(SimEventType type, int rider = 0) => _seen.FindAll(e => e.Type == type && e.Rider == rider).Count;

        [Test]
        public void Barrel_TipsAndStumbles()
        {
            var sim = Racing(With(Barrel), At - 5f);

            Run(sim, 0.5f);

            Assert.IsTrue(sim.Obstacles.IsTipped(0));
            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
            Assert.AreEqual(1, Count(SimEventType.Stumbled));
            Assert.AreEqual(0, Count(SimEventType.Fell));

            _seen.Clear();
            Place(sim, 1, At - 5f, 0f, 24f, 0f);
            Run(sim, 0.5f);
            Assert.AreEqual(0, Count(SimEventType.ObstacleHit, 1));
            Assert.Greater(sim.Rider(1).Speed, 20f);
        }

        [Test]
        public void Barrel_StandsUpAfter10s()
        {
            var sim = Racing(With(Barrel), At - 5f);
            Run(sim, 0.5f);

            Run(sim, 9f);
            Assert.IsTrue(sim.Obstacles.IsTipped(0));
            Run(sim, 1f);
            Assert.IsFalse(sim.Obstacles.IsTipped(0));
        }

        [Test]
        public void Barrel_WaitsForTheRiderOnIt()
        {
            var sim = Racing(With(Barrel), At - 5f);
            Run(sim, 0.5f);
            _inputs[0].Throttle = 0f;
            Place(sim, 0, At, 0.5f, 0f, 0f);

            Run(sim, 12f);
            Assert.IsTrue(sim.Obstacles.IsTipped(0));
            Place(sim, 0, At + 3.5f, 0f, 0f, 0f);
            Run(sim, 0.1f);
            Assert.IsFalse(sim.Obstacles.IsTipped(0));
        }

        [TestCase(0f)]
        [TestCase(1.2f)]
        [TestCase(-1.2f)]
        public void Tyres_BounceBack(float lateral)
        {
            var sim = Racing(With(Tyres), At - 5f, lateral);
            var before = 0f;

            for (var i = 0; i < 60 && Count(SimEventType.ObstacleHit) == 0; i++)
            {
                before = sim.Rider(0).Speed;
                Run(sim, SimConstants.Dt);
            }

            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
            Assert.AreEqual(0, Count(SimEventType.Fell));
            Assert.LessOrEqual(MathF.Abs(sim.Rider(0).Speed), before * 0.7f + 0.01f);
            Assert.Less(sim.Rider(0).S, At);
            Assert.GreaterOrEqual(sim.Rider(0).Lateral * MathF.Sign(lateral), 0f, "same side");
            if (lateral != 0f) Assert.Greater(sim.Rider(0).Heading * sim.Rider(0).Speed * lateral, 0f, "leaves outward");
            else Assert.Less(sim.Rider(0).Speed, 0f);
        }

        [Test]
        public void Block_HeadOn_Falls_AndTheRiderGetsRoundIt()
        {
            var sim = Racing(With(Block), At - 5f, 0.4f);

            Run(sim, 5f);

            Assert.AreEqual(1, Count(SimEventType.Fell));
            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
            Assert.Greater(sim.Rider(0).S, At + 10f, "rode on past it");
        }

        [Test]
        public void Block_SlowlyHeadOn_IsRiddenRound()
        {
            var sim = Racing(With(Block), At - 3f, 0f, speed: 2f);

            Run(sim, 4f);

            Assert.AreEqual(0, Count(SimEventType.Fell));
            Assert.Greater(sim.Rider(0).S, At + 5f);
        }

        [Test]
        public void Block_Side_Scrapes()
        {
            var sim = Racing(With(new TrackObstacle(ObstacleKind.ConcreteBlock, At, 0f, 8f, 1f, 1.6f)),
                At - 4f, 2.3f, heading: -10f * MathF.PI / 180f);

            Run(sim, 0.2f);

            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
            Assert.AreEqual(0, Count(SimEventType.Stumbled) + Count(SimEventType.Fell));
            Assert.Greater(sim.Rider(0).Speed, 21f);
        }

        [Test]
        public void Block_NobodyPassesThrough()
        {
            var track = With(Block);
            for (var k = 0; k < 200; k++)
            {
                var heading = (k % 20 - 9.5f) * 6f * MathF.PI / 180f;
                var sim = Racing(track, At - 6f - k % 3 * 0.17f, -6f * MathF.Tan(heading) + (k / 20 - 4.5f) * 0.4f,
                    24f + k % 7, heading);

                Run(sim, 1f, () =>
                {
                    ref readonly var r = ref sim.Rider(0);
                    Assert.IsFalse(MathF.Abs(r.S - At) < 0.8f && MathF.Abs(r.Lateral) < 2f, $"ride {k} is inside");
                });
            }
        }

        [TestCase(ObstacleKind.Barrel)]
        [TestCase(ObstacleKind.TyreStack)]
        [TestCase(ObstacleKind.ConcreteBlock)]
        public void Shoved_IntoAnObstacle_Falls(ObstacleKind kind)
        {
            var sim = Racing(With(new TrackObstacle(kind, At, 0f, 1f, 1f, 1.6f)), At - 3f, 1.5f,
                heading: -15f * MathF.PI / 180f);
            sim.EditRider(0).ShovedTimer = 0.6f;

            Run(sim, 0.3f);

            Assert.AreEqual(1, Count(SimEventType.Fell));
        }

        [Test]
        public void Jumping_ClearsABarrel()
        {
            var sim = Racing(With(Barrel), At - 3f);
            ref var r = ref sim.EditRider(0);
            r.Airborne = true;
            r.Height = 2.5f;
            r.VerticalVelocity = 3f;

            Run(sim, 0.25f);

            Assert.Greater(sim.Rider(0).S, At + 1.7f);
            Assert.AreEqual(0, Count(SimEventType.ObstacleHit));
            Assert.IsFalse(sim.Obstacles.IsTipped(0));
        }

        [TestCase(ObstacleKind.Puddle)]
        [TestCase(ObstacleKind.Ice)]
        public void Ice_And_Puddle_AreSlippery(ObstacleKind kind)
        {
            float Slip(TrackDefinition track, bool airborne)
            {
                var sim = Racing(track, At - 14f);
                sim.EditRider(0).Airborne = airborne;
                sim.EditRider(0).Height = airborne ? 20f : 0f;
                _inputs[0].Steer = 1f;
                var most = 0f;
                Run(sim, 0.8f, () => most = MathF.Max(most, sim.Rider(0).Slip * 180f / MathF.PI));
                Assert.AreEqual(0, Count(SimEventType.ObstacleHit));
                return most;
            }

            var patch = With(new TrackObstacle(kind, At, 0f, 20f, 8f, 0f));
            Assert.That(Slip(patch, false), Is.InRange(35f, 50.1f));
            Assert.Less(Slip(With(), false), 30f);
            Assert.AreEqual(Slip(With(), true), Slip(patch, true));
        }

        [Test]
        public void SlipperyPatch_IsAnOval()
        {
            var track = With(new TrackObstacle(ObstacleKind.Puddle, At, 1f, 3f, 2f, 0f));

            Assert.AreEqual(0, track.FlatAt(0, At + 2.9f, 1f));
            Assert.AreEqual(0, track.FlatAt(0, At, 2.9f));
            Assert.AreEqual(-1, track.FlatAt(0, At + 2.9f, 2.9f));
            Assert.AreEqual(-1, track.FlatAt(1, At, 1f));
            Assert.AreEqual(0, track.FlatAt(0, At + track.LapLength, 1f), "round the lap");
        }

        [Test]
        public void OverTheLapLine_IsHit()
        {
            var track = With(new TrackObstacle(ObstacleKind.Barrel, 0.5f, 0f, 0.6f, 0.6f, 1.8f));
            var sim = Racing(track, track.LapLength - 5f);

            Run(sim, 0.4f);

            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
        }

        [Test]
        public void ADriftIntoABarrel_EndsUnpaid()
        {
            var sim = Racing(With(Barrel), At - 1.9f);
            sim.EditRider(0).DriftSide = 1;
            _inputs[0].Steer = 1f;

            Run(sim, 0.1f);

            Assert.AreEqual(1, Count(SimEventType.DriftEnded));
            Assert.AreEqual(0, _seen.Find(e => e.Type == SimEventType.DriftEnded).Value);
        }

        [Test]
        public void Hash_ChangesWithATippedBarrel()
        {
            var track = With(Barrel);
            var a = Racing(track, At - 5f);
            var b = Racing(With(new TrackObstacle(ObstacleKind.Barrel, At, 0f, 0.6f, 0.6f, 1.8f)), At - 5f);
            Assert.AreEqual(a.ComputeHash(), b.ComputeHash());

            b.Obstacles.Tip(0);

            Assert.AreNotEqual(a.ComputeHash(), b.ComputeHash());
        }

        [Test]
        public void WithLaps_KeepsTheObstacles()
        {
            Assert.AreEqual(1, With(Barrel).WithLaps(1).Obstacles.Count);
            Assert.IsEmpty(TrackFixtures.TestOval().Obstacles);
        }

        [Test]
        public void TwentyObstacles_AllocateNothing()
        {
            var obstacles = new TrackObstacle[20];
            for (var i = 0; i < obstacles.Length; i++)
                obstacles[i] = new TrackObstacle((ObstacleKind)(i % 5), 40f + i * 25f, i % 7 - 3f, 1f, 1f, 1.5f);
            var sim = Racing(With(obstacles), 20f);

            void Sixty()
            {
                for (var n = 0; n < 60; n++)
                {
                    _inputs[0] = TestDrivers.FollowCentre(sim, 0);
                    sim.Step(_inputs);
                }
            }

            // More than a lap, so that every kind has been hit once.
            for (var i = 0; i < 60; i++) Sixty();
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 10; i++) Sixty();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, bytes);
            Assert.Greater(sim.Lap(0), 1);

            // Unity's runtime doesn't count for the current thread, so its own recorder is the real check.
            TestDelegate allocate = () => GC.KeepAlive(new byte[4096]);
            Assert.That(allocate, new AllocatingGCMemoryConstraint());
            TestDelegate step = Sixty;
            Assert.That(step, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
