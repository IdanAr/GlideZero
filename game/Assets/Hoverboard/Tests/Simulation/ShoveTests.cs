using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>Riders lean on each other, and the harder sideways push throws the other aside.</summary>
    public class ShoveTests
    {
        readonly List<SimEvent> _seen = new List<SimEvent>();
        RiderInput[] _inputs;

        /// <summary>Two riders side by side on the oval's first straight at 20 m/s, rider 1 on the right.</summary>
        RaceSimulation Pair(float push0, float push1, float gap = 1.8f, float middle = 0f, TuningSet tuning = null)
        {
            _seen.Clear();
            _inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            var sim = new RaceSimulation(RaceHarness.Config(2, tuning: tuning ?? TuningSet.Street()));
            while (sim.Phase == RacePhase.Countdown) sim.Step(_inputs);
            Place(sim, 0, middle - gap / 2f, push0);
            Place(sim, 1, middle + gap / 2f, -push1);
            return sim;
        }

        static void Place(RaceSimulation sim, int i, float lateral, float sideways)
        {
            ref var r = ref sim.EditRider(i);
            r.S = 40f;
            r.Progress = 40f;
            r.Lateral = lateral;
            r.Speed = 20f;
            r.Heading = MathF.Asin(sideways / 20f);
            r.LateralVelocity = sideways;
        }

        void Run(RaceSimulation sim, float seconds)
        {
            for (var i = 0; i < seconds * 60f; i++)
            {
                sim.Step(_inputs);
                _seen.AddRange(sim.EventsThisTick);
            }
        }

        bool Saw(SimEventType type, int rider) => _seen.Exists(e => e.Type == type && e.Rider == rider);

        [Test]
        public void SideBySide_OnlyLeans()
        {
            var sim = Pair(1f, 1f);
            _inputs[0].Steer = 0.05f;
            _inputs[1].Steer = -0.05f;

            Run(sim, 0.5f);

            Assert.IsEmpty(_seen);
            Assert.AreEqual(sim.Rider(0).Speed, sim.Rider(1).Speed, 0.4f);
            Assert.That(sim.Rider(1).Lateral - sim.Rider(0).Lateral, Is.InRange(1.6f, 2.6f), "still touching");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FasterPush_Wins(bool leftPushes)
        {
            var sim = leftPushes ? Pair(5f, 1f) : Pair(1f, 5f);
            var winner = leftPushes ? 0 : 1;
            var loser = 1 - winner;
            var before = sim.Rider(loser).Lateral;

            Run(sim, 0.3f);

            Assert.IsTrue(_seen.Exists(e => e.Type == SimEventType.Shoved && e.Rider == loser && e.Other == winner));
            Assert.IsTrue(Saw(SimEventType.Stumbled, loser));
            Assert.IsFalse(Saw(SimEventType.Shoved, winner) || Saw(SimEventType.Stumbled, winner));
            Assert.Greater((sim.Rider(loser).Lateral - before) * (leftPushes ? 1f : -1f), 1f);
            Assert.Greater(sim.Rider(winner).Speed, 19f);
            Assert.Less(sim.Rider(loser).Speed, sim.Rider(winner).Speed);
        }

        [Test]
        public void Drift_PushesHarder()
        {
            var sim = Pair(5f, 5f);
            sim.EditRider(1).DriftSide = -1;
            sim.EditRider(1).Slip = -0.7f;
            _inputs[1].Steer = -1f;

            Run(sim, 0.1f);

            Assert.IsTrue(Saw(SimEventType.Shoved, 0));
            Assert.IsFalse(Saw(SimEventType.Shoved, 1));
        }

        [Test]
        public void EqualPush_NobodyFalls()
        {
            var sim = Pair(5f, 5f);

            Run(sim, 0.4f);

            Assert.IsEmpty(_seen);
            Assert.Greater(sim.Rider(1).Lateral - sim.Rider(0).Lateral, 2f);
        }

        [Test]
        public void ShovedIntoAWall_Falls()
        {
            // The oval is 16 m wide: the wall stops a rider at 7 m.
            var sim = Pair(5f, 0f, middle: 5f);

            Run(sim, 0.6f);

            Assert.IsTrue(Saw(SimEventType.Fell, 1));
            Assert.IsFalse(Saw(SimEventType.Fell, 0));
        }

        [Test]
        public void ShovedSlowly_IntoAWall_StaysUp()
        {
            var sim = Pair(3f, 0f, middle: 5f);
            sim.EditRider(0).Speed = sim.EditRider(1).Speed = 9f;
            sim.EditRider(0).Heading = MathF.Asin(3f / 9f);

            Run(sim, 0.6f);

            Assert.IsTrue(Saw(SimEventType.Shoved, 1));
            Assert.IsFalse(Saw(SimEventType.Fell, 1));
        }

        [Test]
        public void FallenRider_IsNotInTheWay()
        {
            var sim = Pair(0f, 0f, gap: 0f);
            ref var down = ref sim.EditRider(1);
            down.S = 45f;
            down.Speed = 0f;
            down.CrashTimer = 1f;

            Run(sim, 0.5f);

            Assert.IsEmpty(_seen);
            Assert.AreEqual(0f, sim.Rider(0).Lateral, 0.05f);
            Assert.Greater(sim.Rider(0).S, 49f);
        }

        [Test]
        public void JumpingOver_DoesNotTouch()
        {
            var sim = Pair(5f, 0f);
            ref var above = ref sim.EditRider(0);
            above.Airborne = true;
            above.Height = 3f;
            above.VerticalVelocity = 3f;

            Run(sim, 0.1f);

            Assert.IsEmpty(_seen);
        }

        [Test]
        public void Shoved_EndsTheDrift_AndSaysSo()
        {
            var sim = Pair(8f, 0f);
            sim.EditRider(1).DriftSide = 1;
            _inputs[1].Steer = 1f;

            Run(sim, 0.1f);

            Assert.IsTrue(_seen.Exists(e => e.Type == SimEventType.DriftEnded && e.Rider == 1 && e.Value == 0));
            Assert.AreEqual(0, sim.Rider(1).DriftSide);
        }

        [Test]
        public void Defaults_BumpAsBefore()
        {
            var sim = Pair(5f, 1f, gap: 1.5f, tuning: new TuningSet());

            Run(sim, 0.2f);

            Assert.IsFalse(Saw(SimEventType.Shoved, 1) || Saw(SimEventType.Stumbled, 1));
            Assert.Less(sim.Rider(0).Heading, MathF.Asin(5f / 20f) - 0.05f, "turned back");
            Assert.Greater(sim.Rider(1).Heading, 0f);
            Assert.Greater(sim.Rider(1).Speed, 19f);
        }

        [Test]
        public void Hash_ChangesWithTheHitTimers()
        {
            foreach (var edit in new Action<RaceSimulation>[]
                     {
                         s => s.EditRider(0).StumbleTimer = 0.1f, s => s.EditRider(0).FallProtection = 0.1f,
                         s => s.EditRider(0).ShovedTimer = 0.1f, s => s.EditRider(0).DriftSide = 1,
                         s => s.EditRider(0).DriftCharge = 0.1f, s => s.EditRider(0).KickWindow = 0.1f,
                     })
            {
                var sim = new RaceSimulation(RaceHarness.Config(2));
                var before = sim.ComputeHash();
                edit(sim);
                Assert.AreNotEqual(before, sim.ComputeHash());
            }
        }
    }
}
