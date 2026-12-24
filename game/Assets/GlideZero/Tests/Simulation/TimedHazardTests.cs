using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using AllocatingGCMemoryConstraint = UnityEngine.TestTools.Constraints.AllocatingGCMemoryConstraint;

namespace GlideZero.Simulation.Tests
{
    /// <summary>Laser gates and sliding barriers: where they are and what they do follows the race clock.</summary>
    public class TimedHazardTests
    {
        const float At = 60f;
        const float Tolerance = 0.001f;

        readonly List<SimEvent> _seen = new List<SimEvent>();
        RiderInput[] _inputs;

        /// <summary>Across the whole road, on for 1.5 s of every 4.</summary>
        static TrackObstacle Beam(float phase = 0f) => TrackObstacle.LaserBeam(At, -8f, 8f, 4f, 1.5f, phase);

        static TrackObstacle Slider(float phase = 0f) => TrackObstacle.Slider(At, 0f, 3.5f, 6f, phase);

        static TrackDefinition With(params TrackObstacle[] obstacles)
        {
            var oval = TrackFixtures.TestOval();
            return new TrackDefinition("test", "Test", false, oval.Main, 3, new Ramp[0], new BoostPad[0],
                new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f }, obstacles);
        }

        /// <summary>The first moment of the race, with rider 0 set down at s and lateral, and rider 1 far away.</summary>
        RaceSimulation Racing(TrackDefinition track, float s, float lateral = 0f, float speed = 12f)
        {
            _seen.Clear();
            _inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            var sim = new RaceSimulation(RaceHarness.Config(2, track: track, tuning: TuningSet.Street()));
            while (sim.Phase == RacePhase.Countdown) sim.Step(_inputs);
            Place(sim, 1, 400f, 5f, 0f);
            Place(sim, 0, s, lateral, speed);
            return sim;
        }

        static void Place(RaceSimulation sim, int i, float s, float lateral, float speed)
        {
            ref var r = ref sim.EditRider(i);
            r.S = s;
            r.Progress = s;
            r.Lateral = lateral;
            r.Speed = speed;
            r.Heading = 0f;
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

        int Count(SimEventType type) => _seen.FindAll(e => e.Type == type && e.Rider == 0).Count;

        [TestCase(0f, true)]
        [TestCase(1.49f, true)]
        [TestCase(1.5f, false)]
        [TestCase(3.99f, false)]
        [TestCase(4f, true)]
        public void Laser_IsOnForItsShareOfThePeriod(float seconds, bool on)
        {
            Assert.AreEqual(on, Beam().IsOn(seconds));
            Assert.IsTrue(Beam().IsTimed);
            Assert.IsTrue(Slider().IsTimed);
            Assert.IsTrue(Slider().IsOn(seconds), "a barrier is always hard");
            Assert.IsFalse(new TrackObstacle(ObstacleKind.Barrel, At, 0f, 1f, 1f, 1f).IsTimed);
        }

        [Test]
        public void Laser_SaysWhenItComesOn()
        {
            Assert.AreEqual(0.5f, Beam().SecondsUntilOn(3.5f), Tolerance);
            Assert.AreEqual(0f, Beam().SecondsUntilOn(1f));
            Assert.AreEqual(1.5f, Beam(phase: 1f).SecondsUntilOn(1.5f), Tolerance);
        }

        [Test]
        public void Laser_CoversTheRoadBetweenItsEnds()
        {
            var beam = TrackObstacle.LaserBeam(At, -8f, 2f, 4f, 1.5f, 0f);

            Assert.AreEqual(-3f, beam.Lateral);
            Assert.AreEqual(5f, beam.HalfWidth);
            Assert.AreEqual(2.6f, beam.Height);
        }

        [Test]
        public void LaserThatIsOn_Stumbles()
        {
            var sim = Racing(With(Beam()), At - 5f);

            Run(sim, 1.2f);

            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
            Assert.AreEqual(1, Count(SimEventType.Stumbled));
            Assert.AreEqual(0, Count(SimEventType.Fell));
            Assert.Greater(sim.Rider(0).S, At + 2f, "rides through it");
        }

        [Test]
        public void LaserThatIsOff_DoesNothing()
        {
            var plain = Racing(With(), At - 5f);
            Run(plain, 1f);
            var sim = Racing(With(Beam(phase: 1.5f)), At - 5f);
            Run(sim, 1f);

            Assert.AreEqual(0, _seen.Count);
            Assert.Greater(sim.Rider(0).S, At + 2f);
            Assert.AreEqual(plain.Rider(0).Speed, sim.Rider(0).Speed);
        }

        [Test]
        public void LaserComesOnUnderARider_HitsOnce()
        {
            var beam = Beam(phase: 2f);
            var sim = Racing(With(beam), At, speed: 0f);
            int cameOn = 0, stumbles = 0;
            var on = false;

            Run(sim, 20f, () =>
            {
                var now = beam.IsOn(sim.RaceSeconds);
                if (now && !on) cameOn++;
                on = now;
                if (sim.Rider(0).StumbleTimer > 0f) stumbles++;
            });

            Assert.AreEqual(5, cameOn);
            Assert.AreEqual(cameOn, Count(SimEventType.ObstacleHit));
            Assert.AreEqual(0, stumbles, "too slow to be hurt");
        }

        [Test]
        public void FallenRiderOnTheLine_IsLeftAlone()
        {
            var beam = Beam(phase: 3.5f);
            var sim = Racing(With(beam), At, speed: 0f);
            sim.EditRider(0).CrashTimer = 1.2f;

            Run(sim, 1.8f, () =>
            {
                // Up again while the light is still on, and riding off at speed.
                if (sim.Rider(0).CrashTimer <= 0f && sim.Rider(0).Speed < 10f) sim.EditRider(0).Speed = 10f;
            });

            Assert.IsEmpty(_seen);
            Assert.Greater(sim.Rider(0).S, At + 2f);
        }

        [Test]
        public void Laser_CanBeJumped()
        {
            var sim = Racing(With(Beam()), At - 1.5f, speed: 20f);
            ref var r = ref sim.EditRider(0);
            r.Airborne = true;
            r.Height = 2.7f;
            r.VerticalVelocity = 2f;

            Run(sim, 0.2f);

            Assert.Greater(sim.Rider(0).S, At + 1.5f);
            Assert.AreEqual(0, Count(SimEventType.ObstacleHit));
        }

        [TestCase(0f, 0f)]
        [TestCase(1.5f, 3.5f)]
        [TestCase(4.5f, -3.5f)]
        [TestCase(7.5f, 3.5f)]
        public void Slider_IsWhereTheClockSays(float seconds, float lateral)
        {
            Assert.AreEqual(lateral, Slider().At(seconds).Lateral, Tolerance);
            Assert.AreEqual(lateral, Slider(phase: 1f).At(seconds - 1f).Lateral, Tolerance);
            Assert.AreEqual(2f, Slider().At(seconds).HalfWidth);
            Assert.AreEqual(At, Slider().At(seconds).S);
        }

        [Test]
        public void Slider_IsHardFromTheFront()
        {
            var sim = Racing(With(Slider()), At - 5f, speed: 20f);

            Run(sim, 0.5f);

            Assert.AreEqual(1, Count(SimEventType.ObstacleHit));
            Assert.AreEqual(1, Count(SimEventType.Fell));
        }

        [TestCase(2.5f, 0f)]
        [TestCase(-2.5f, 3f)]
        public void Slider_PushesAStandingRiderAside(float beside, float phase)
        {
            var slider = Slider(phase);
            var track = With(slider);
            // 2.5 m from its middle, plus half a rider: just clear of it.
            var sim = Racing(track, At, slider.At(0f).Lateral + beside + MathF.Sign(beside) * 0.6f, speed: 0f);
            var start = sim.Rider(0).Lateral;
            var most = 0f;

            Run(sim, 12f, () =>
            {
                ref readonly var r = ref sim.Rider(0);
                var barrier = slider.At(sim.RaceSeconds);
                Assert.AreEqual(At, r.S, 0.05f, "thrown along the road");
                Assert.IsFalse(MathF.Abs(r.S - At) < 0.8f && MathF.Abs(r.Lateral - barrier.Lateral) < 2f, "inside it");
                Assert.Less(MathF.Abs(r.Lateral), track.Main.Sample(At).HalfWidth, "in the wall");
                most = MathF.Max(most, MathF.Abs(r.Lateral - start));
            });

            Assert.Greater(most, 1.5f, "moved along");
            Assert.AreEqual(0, Count(SimEventType.Fell) + Count(SimEventType.Stumbled));
        }

        /// <summary>Whenever they set off, also as the barrier turns round, nothing puts them back or stops them.</summary>
        [TestCase(2.5f, 0f)]
        [TestCase(-2.5f, 3f)]
        public void ARiderBesideIt_CanSetOffAtAnyMoment(float beside, float phase)
        {
            for (var wait = 0f; wait < 6f; wait += 0.25f)
            {
                var slider = Slider(phase);
                var sim = Racing(With(slider), At, slider.At(0f).Lateral + beside + MathF.Sign(beside) * 0.6f, speed: 0f);
                _inputs[0].Throttle = 0f;
                Run(sim, wait);
                _inputs[0].Throttle = 1f;
                var (s, speed) = (sim.Rider(0).S, sim.Rider(0).Speed);
                Run(sim, 1.5f, () =>
                {
                    ref readonly var r = ref sim.Rider(0);
                    Assert.GreaterOrEqual(r.S, s - 0.05f, $"put back, having waited {wait} s");
                    Assert.Less(r.S - s, 0.6f, $"thrown on, having waited {wait} s");
                    Assert.GreaterOrEqual(r.Speed, speed - 0.5f, $"stopped, having waited {wait} s");
                    (s, speed) = (r.S, r.Speed);
                });
                Assert.Greater(sim.Rider(0).S, At + 3f, $"away, having waited {wait} s");
            }
        }

        [Test]
        public void ARiderStoppedAtItsFront_IsNeverThrownSideways()
        {
            var slider = Slider();
            var sim = Racing(With(slider), At - 1.85f, speed: 1f);
            _inputs[0].Throttle = 1f;
            var last = sim.Rider(0).Lateral;

            Run(sim, 6f, () =>
            {
                Assert.Less(MathF.Abs(sim.Rider(0).Lateral - last), 0.6f, "in one tick");
                last = sim.Rider(0).Lateral;
            });

            Assert.Greater(sim.Rider(0).S, At + 5f, "got round it");
        }

        [Test]
        public void PushedRider_CanRideAway()
        {
            var sim = Racing(With(Slider()), At, 3.2f, speed: 0f);
            Run(sim, 1f);
            var before = sim.Rider(0).S;

            _inputs[0].Throttle = 1f;
            Run(sim, 2f);

            Assert.Greater(sim.Rider(0).S, before + 5f);
        }

        [TestCase(0f)]
        [TestCase(1.5f)]
        [TestCase(3f)]
        [TestCase(4.5f)]
        public void RiderWhoFellAtIt_GetsUpAndRidesOn(float phase)
        {
            var slider = Slider(phase);
            var sim = Racing(With(slider), At - 3f, slider.At(0.1f).Lateral + 0.3f, speed: 24f);
            _inputs[0].Throttle = 1f;

            Run(sim, 6f, () =>
            {
                ref readonly var r = ref sim.Rider(0);
                Assert.IsFalse(MathF.Abs(r.S - At) < 0.8f &&
                               MathF.Abs(r.Lateral - slider.At(sim.RaceSeconds).Lateral) < 2f, "inside it");
            });

            Assert.AreEqual(1, Count(SimEventType.Fell));
            Assert.Greater(sim.Rider(0).S, At + 10f);
        }

        [Test]
        public void SameSeed_SameHazards()
        {
            var track = With(Beam(), TrackObstacle.Slider(At + 20f, 0f, 3.5f, 6f, 1f));
            var a = Racing(track, At - 30f);
            var b = Racing(track, At - 30f);
            var hits = 0;

            for (var i = 0; i < 1200; i++)
            {
                _inputs[0] = TestDrivers.FollowCentre(a, 0);
                a.Step(_inputs);
                b.Step(_inputs);
                foreach (var e in a.EventsThisTick) if (e.Type == SimEventType.ObstacleHit) hits++;
                Assert.AreEqual(a.ComputeHash(), b.ComputeHash(), $"tick {i}");
            }

            Assert.Greater(hits, 0);
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            var obstacles = new TrackObstacle[12];
            for (var i = 0; i < obstacles.Length; i++)
                obstacles[i] = i % 2 == 0
                    ? TrackObstacle.LaserBeam(40f + i * 30f, -8f, 2f, 4f, 1.5f, i)
                    : TrackObstacle.Slider(40f + i * 30f, 0f, 3.5f, 6f, i);
            var sim = Racing(With(obstacles), 20f);

            void Sixty()
            {
                for (var n = 0; n < 60; n++)
                {
                    _inputs[0] = TestDrivers.FollowCentre(sim, 0);
                    sim.Step(_inputs);
                }
            }

            for (var i = 0; i < 60; i++) Sixty();
            TestDelegate step = Sixty;
            Assert.That(step, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
