using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace GlideZero.Simulation.Tests
{
    public class RaceSimulationTests
    {
        const int CountdownTicks = 180;
        const float Dt = 1f / 60f;

        static RiderInput Throttle(float throttle = 1f)
        {
            var input = RiderInput.Neutral;
            input.Throttle = throttle;
            return input;
        }

        static RiderInput Reverse(RaceSimulation sim, int i)
        {
            var input = TestDrivers.FollowCentre(sim, i, 0f);
            input.Brake = 1f;
            return input;
        }

        static RiderInput[] All(RaceSimulation sim, RiderInput input) =>
            Enumerable.Repeat(input, sim.RiderCount).ToArray();

        /// <summary>A race that has just said Go.</summary>
        static RaceSimulation Started(RaceConfig config)
        {
            var sim = new RaceSimulation(config);
            var idle = All(sim, RiderInput.Neutral);
            for (var i = 0; i < CountdownTicks; i++) sim.Step(idle);
            return sim;
        }

        /// <summary>Runs to the end, keeping every event with the tick it happened on.</summary>
        static List<(int tick, SimEvent e)> Collect(RaceSimulation sim,
            Func<RaceSimulation, int, RiderInput> driver, int maxTicks = 20000)
        {
            var events = new List<(int tick, SimEvent e)>();
            for (var n = 0; n < maxTicks && sim.Phase != RacePhase.Finished; n++)
            {
                RaceHarness.Run(sim, driver, 1);
                foreach (var e in sim.EventsThisTick) events.Add((sim.Tick, e));
            }
            return events;
        }

        [Test]
        public void Countdown_ThreeSeconds_NoMovement_ThenGo()
        {
            var sim = new RaceSimulation(RaceHarness.Config(3));
            var input = Throttle();
            input.Steer = 1f;
            var inputs = All(sim, input);
            var grid = Enumerable.Range(0, 3).Select(i => sim.Rider(i)).ToArray();
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, sim.Standings);

            for (var tick = 1; tick <= 179; tick++)
            {
                sim.Step(inputs);
                Assert.AreEqual(tick, sim.Tick);
                Assert.AreEqual(RacePhase.Countdown, sim.Phase, $"tick {tick}");
                Assert.IsEmpty(sim.EventsThisTick, $"tick {tick}");
                for (var i = 0; i < 3; i++) Assert.AreEqual(0f, sim.Rider(i).Speed, $"tick {tick}");
            }

            sim.Step(inputs);

            Assert.AreEqual(RacePhase.Racing, sim.Phase);
            CollectionAssert.AreEqual(new[] { new SimEvent(SimEventType.Go, -1) }, sim.EventsThisTick);
            Assert.AreEqual(0f, sim.RaceSeconds);
            for (var i = 0; i < 3; i++) Assert.AreEqual(grid[i], sim.Rider(i));

            sim.Step(inputs);

            Assert.Greater(sim.Rider(0).Speed, 0f);
            Assert.AreEqual(Dt, sim.RaceSeconds, 1e-6f);
            Assert.IsEmpty(sim.EventsThisTick);
        }

        [Test]
        public void Solo_SixFollowCentreRiders_AllFinish_OnTestOval()
        {
            var sim = new RaceSimulation(RaceHarness.Config(6));
            Assert.IsNull(sim.Result);

            var events = Collect(sim, (s, i) => TestDrivers.FollowCentre(s, i));

            Assert.AreEqual(RacePhase.Finished, sim.Phase);
            var order = sim.Result.Order;
            Assert.AreEqual(6, order.Count);
            foreach (var r in order)
                TestContext.WriteLine($"rider {r.Rider}: {r.Seconds:F3} s, {r.Progress:F1} m");
            TestContext.WriteLine($"race over on tick {sim.Tick}");
            Assert.IsTrue(order.All(r => !r.Dnf));
            CollectionAssert.AreEqual(order.Select(r => r.Seconds).OrderBy(x => x),
                order.Select(r => r.Seconds));
            CollectionAssert.AreEqual(sim.Standings, order.Select(r => r.Rider));
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 6), order.Select(r => r.Rider));
            foreach (var r in order)
                Assert.AreEqual((sim.Rider(r.Rider).FinishTick - CountdownTicks) * Dt, r.Seconds, 1e-4f);
            Assert.AreEqual(SimEventType.RaceOver, events.Last().e.Type);
        }

        [Test]
        public void LapCompleted_ValuesTwoAndThree_ThenFinished()
        {
            var sim = new RaceSimulation(RaceHarness.Config(6));

            var events = Collect(sim, (s, i) => TestDrivers.FollowCentre(s, i));

            for (var i = 0; i < 6; i++)
            {
                var mine = events.Where(x => x.e.Rider == i
                        && (x.e.Type == SimEventType.LapCompleted || x.e.Type == SimEventType.Finished))
                    .Select(x => (x.e.Type, x.e.Value)).ToArray();
                CollectionAssert.AreEqual(new[]
                {
                    (SimEventType.LapCompleted, 2),
                    (SimEventType.LapCompleted, 3),
                    (SimEventType.Finished, 0),
                }, mine, $"rider {i}");
                Assert.AreEqual(3, sim.Lap(i));
            }
        }

        [Test]
        public void LapCompleted_NotGainedByReversingOverLine()
        {
            var sim = Started(RaceHarness.Config(2));
            var events = new List<(int tick, SimEvent e)>();

            void DriveUntil(Func<bool> done, bool forward)
            {
                for (var n = 0; n < 5000 && !done(); n++)
                {
                    RaceHarness.Run(sim, (s, i) => i == 1 ? RiderInput.Neutral
                        : forward ? TestDrivers.FollowCentre(s, i) : Reverse(s, i), 1);
                    foreach (var e in sim.EventsThisTick) events.Add((sim.Tick, e));
                }
                Assert.IsTrue(done());
            }

            var lap = sim.Config.Track.LapLength;
            // The start line first, then the line again once lap 2 has begun.
            foreach (var (line, laps) in new[] { (0f, 1), (lap, 2) })
            {
                DriveUntil(() => sim.Rider(0).Progress > line + 2f, true);
                DriveUntil(() => sim.Rider(0).Progress < line - 2f, false);
                Assert.AreEqual(1, sim.Lap(0));
                DriveUntil(() => sim.Rider(0).Progress > line + 2f, true);
                Assert.AreEqual(laps, sim.Lap(0));
            }

            var completed = events.Where(x => x.e.Type == SimEventType.LapCompleted).ToArray();
            Assert.AreEqual(1, completed.Length);
            Assert.AreEqual(2, completed[0].e.Value);
        }

        [Test]
        public void FinishTimeout_EndsRace30sAfterFirstFinisher()
        {
            var sim = new RaceSimulation(RaceHarness.Config(3));

            // Rider 2 rolls a little way, so that progress rather than index ranks the two Dnfs.
            Assert.IsNull(sim.SecondsLeft, "nobody has finished");
            var left = new List<float>();
            var events = Collect(sim, (s, i) =>
            {
                if (i == 0 && s.SecondsLeft != null) left.Add(s.SecondsLeft.Value);
                return i == 0 ? TestDrivers.FollowCentre(s, i)
                    : i == 2 && s.Tick < 300 ? Throttle()
                    : RiderInput.Neutral;
            });
            Assert.AreEqual(1800, left.Count);
            Assert.AreEqual(30f, left[0], 1e-3f);
            Assert.AreEqual(Dt, left[1799], 1e-3f);

            var first = events.First(x => x.e.Type == SimEventType.Finished);
            var over = events.Single(x => x.e.Type == SimEventType.RaceOver);
            TestContext.WriteLine($"first finish tick {first.tick}, race over tick {over.tick}");
            Assert.AreEqual(0, first.e.Rider);
            Assert.AreEqual(first.tick + 1800, over.tick);
            Assert.AreEqual(over.tick, sim.Tick);
            var order = sim.Result.Order;
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, order.Select(r => r.Rider));
            CollectionAssert.AreEqual(new[] { false, true, true }, order.Select(r => r.Dnf));
            Assert.AreEqual(0f, order[2].Seconds);
            Assert.AreEqual(sim.Rider(1).Progress, order[2].Progress);
            Assert.Greater(order[1].Progress, order[2].Progress);
        }

        [Test]
        public void TimeAttack_SingleRider_NoItemBoxes_ResultHasTime()
        {
            var sim = new RaceSimulation(RaceHarness.Config(1, RaceMode.TimeAttack,
                TrackFixtures.TestOval(withItemBoxes: true)));
            Assert.IsFalse(sim.Items.BoxActive(0));

            var events = Collect(sim, (s, i) => TestDrivers.FollowCentre(s, i));

            Assert.AreEqual(RacePhase.Finished, sim.Phase);
            Assert.IsFalse(events.Any(x => x.e.Type == SimEventType.ItemPicked));
            Assert.AreEqual(ItemType.None, sim.Rider(0).HeldItem);
            var result = sim.Result.Order.Single();
            TestContext.WriteLine($"time attack: {result.Seconds:F3} s");
            Assert.IsFalse(result.Dnf);
            Assert.Greater(result.Seconds, 60f);
        }

        [Test]
        public void TimeAttack_Cap_EndsRaceAsDnf()
        {
            var tuning = new TuningSet { TimeAttackCapSeconds = 5f };
            var sim = new RaceSimulation(RaceHarness.Config(1, RaceMode.TimeAttack, tuning: tuning));

            Collect(sim, (s, i) => RiderInput.Neutral);

            Assert.AreEqual(CountdownTicks + 300, sim.Tick);
            Assert.IsTrue(sim.Result.Order.Single().Dnf);
        }

        [Test]
        public void Step_AfterFinished_DoesNothing()
        {
            var tuning = new TuningSet { TimeAttackCapSeconds = 1f };
            var sim = new RaceSimulation(RaceHarness.Config(1, RaceMode.TimeAttack, tuning: tuning));
            Collect(sim, (s, i) => Throttle());
            var tick = sim.Tick;
            var hash = sim.ComputeHash();
            var result = sim.Result;

            sim.Step(All(sim, Throttle()));

            Assert.AreEqual(tick, sim.Tick);
            Assert.AreEqual(hash, sim.ComputeHash());
            Assert.AreSame(result, sim.Result);
            Assert.IsEmpty(sim.EventsThisTick);
        }

        static void AssertRejected(RaceConfig config, string named)
        {
            var error = Assert.Throws<ArgumentException>(() => config.Validate());
            StringAssert.Contains(named, error.Message);
            Assert.Throws<ArgumentException>(() => new RaceSimulation(config));
        }

        [Test]
        public void Config_Rejects_BadRiderCounts_AndLoadouts()
        {
            Assert.DoesNotThrow(() => RaceHarness.Config(2).Validate());
            Assert.DoesNotThrow(() => RaceHarness.Config(6).Validate());
            Assert.DoesNotThrow(() => RaceHarness.Config(1, RaceMode.TimeAttack).Validate());
            AssertRejected(RaceHarness.Config(1), "Solo");
            AssertRejected(RaceHarness.Config(7), "Solo");
            AssertRejected(RaceHarness.Config(2, RaceMode.TimeAttack), "Time Attack");

            var bot = RaceHarness.Config(1, RaceMode.TimeAttack);
            bot.Riders[0].IsBot = true;
            AssertRejected(bot, "bot");

            var loadout = RaceHarness.Config(2);
            loadout.Riders[1].Loadout = new[] { 0, 0, 1, 2 };
            AssertRejected(loadout, "loadout");

            var board = RaceHarness.Config(2);
            board.Riders[1].Board = null;
            AssertRejected(board, "board");
        }

        [Test]
        public void Step_WrongInputCount_Throws()
        {
            var sim = new RaceSimulation(RaceHarness.Config(2));

            Assert.Throws<ArgumentException>(() => sim.Step(new RiderInput[1]));
            Assert.Throws<ArgumentException>(() => sim.Step(new RiderInput[3]));
            Assert.AreEqual(0, sim.Tick);
        }

        static void Place(RaceSimulation sim, int i, float s, float lateral)
        {
            ref var r = ref sim.EditRider(i);
            r.S = s;
            r.Lateral = lateral;
            r.Progress = s > sim.Config.Track.LapLength / 2f ? s - sim.Config.Track.LapLength : s;
        }

        [Test]
        public void Bumping_SeparatesOverlappingRiders()
        {
            var sim = Started(RaceHarness.Config(2));
            Place(sim, 0, 30f, 1f);
            Place(sim, 1, 30f, 1f);

            sim.Step(All(sim, RiderInput.Neutral));

            var a = sim.Rider(0);
            var b = sim.Rider(1);
            Assert.GreaterOrEqual(Math.Abs(b.Lateral - a.Lateral), 1.6f - 0.01f);
            Assert.AreEqual(0.2f, a.Lateral, 1e-4f);
            Assert.AreEqual(1.8f, b.Lateral, 1e-4f);
            // Each is turned away from the other, as a 2 m/s sideways shove at walking pace would.
            Assert.AreEqual(-MathF.Atan2(2f, 4f), a.Heading, 1e-4f);
            Assert.AreEqual(MathF.Atan2(2f, 4f), b.Heading, 1e-4f);
        }

        [Test]
        public void Bumping_RidersPinnedTogetherAtAStandstill_AreTurnedOnlyOnce()
        {
            var sim = Started(RaceHarness.Config(2));

            // Held overlapping, still, tick after tick, as two boards wedged together are.
            for (var n = 0; n < 120; n++)
            {
                Place(sim, 0, 30f, 4f);
                Place(sim, 1, 30f, 4.8f);
                sim.Step(All(sim, RiderInput.Neutral));
            }

            var knock = MathF.Atan2(2f, 4f);
            for (var i = 0; i < 2; i++)
            {
                TestContext.WriteLine($"rider {i}: heading {sim.Rider(i).Heading * 180f / MathF.PI:F1}°, speed {sim.Rider(i).Speed}");
                Assert.LessOrEqual(Math.Abs(sim.Rider(i).Heading), knock + 1e-4f, $"rider {i} turned by one knock at most");
            }
        }

        [Test]
        public void Bumping_AcrossTheLine_PushesAlongTheLine_AndKeepsProgress()
        {
            var sim = Started(RaceHarness.Config(2));
            var lap = sim.Config.Track.LapLength;
            Place(sim, 0, lap - 0.2f, 0f);
            Place(sim, 1, 0.2f, 0f);

            sim.Step(All(sim, RiderInput.Neutral));

            var a = sim.Rider(0);
            var b = sim.Rider(1);
            Assert.AreEqual(lap - 0.8f, a.S, 1e-3f);
            Assert.AreEqual(0.8f, b.S, 1e-3f);
            Assert.AreEqual(-0.8f, a.Progress, 1e-3f);
            Assert.AreEqual(0.8f, b.Progress, 1e-3f);
        }

        [Test]
        public void Bumping_SkipsRespawningRiders_AndOtherPaths()
        {
            var sim = Started(RaceHarness.Config(3,
                track: TrackFixtures.TestOval(withShortcut: true)));
            Place(sim, 0, 30f, 0f);
            Place(sim, 1, 30f, 0f);
            Place(sim, 2, 30f, 0f);
            sim.EditRider(1).PathId = 1;
            sim.EditRider(2).PathId = 1;
            sim.EditRider(2).RespawnTimer = 0.5f;

            sim.Step(All(sim, RiderInput.Neutral));

            for (var i = 0; i < 3; i++) Assert.AreEqual(0f, sim.Rider(i).Lateral, $"rider {i}");
        }

        /// <summary>Rider 1 runs into the back of rider 0, who is just short of s.</summary>
        static RaceSimulation RearEnd(TrackDefinition track, float s, float lateral)
        {
            var sim = Started(RaceHarness.Config(2, track: track));
            Place(sim, 0, s - 0.3f, lateral);
            Place(sim, 1, s - 1f, lateral);
            sim.EditRider(0).Speed = 10f;
            sim.EditRider(1).Speed = 10f;
            return sim;
        }

        [Test]
        public void Bump_AtRampLip_DoesNotCancelJump()
        {
            var track = TrackFixtures.TestOval();
            var sim = RearEnd(track, track.Ramps[0].SLip, 0f);
            var inputs = All(sim, RiderInput.Neutral);
            inputs[0].TrickSlot = 2;
            inputs[0].TrickTaps = 1;

            var events = new List<SimEvent>();
            for (var n = 0; n < 3; n++)
            {
                sim.Step(inputs);
                events.AddRange(sim.EventsThisTick);
                inputs = All(sim, RiderInput.Neutral);
            }

            CollectionAssert.Contains(events, new SimEvent(SimEventType.Launched, 0));
            var trick = sim.Rider(0).Trick;
            Assert.IsTrue(trick.Performing);
            Assert.AreEqual(2, trick.TrickIndex);
        }

        [Test]
        public void Bump_AtShortcutEntry_DoesNotSkipGate()
        {
            var track = TrackFixtures.TestOval(withShortcut: true);
            // Well inside the opening: a shove along the road can't carry the rider past it.
            var sim = RearEnd(track, track.Shortcuts[0].EntryS, 6f);

            var events = new List<SimEvent>();
            for (var n = 0; n < 3; n++)
            {
                sim.Step(All(sim, RiderInput.Neutral));
                events.AddRange(sim.EventsThisTick);
            }

            CollectionAssert.Contains(events, new SimEvent(SimEventType.EnteredShortcut, 0));
            Assert.AreEqual(1, sim.Rider(0).PathId);
        }

        [Test]
        public void FinishedRider_CoastsAtHalfThrottle_AndIgnoresInput()
        {
            var sim = Started(RaceHarness.Config(2));
            ref var r = ref sim.EditRider(0);
            r.FinishTick = sim.Tick;
            r.BoostStored = 3f;
            r.HeldItem = ItemType.Boost;
            r.Heading = 0.2f;
            var input = RiderInput.Neutral;
            input.Brake = 1f;
            input.Steer = 1f;
            input.Boost = true;
            input.UseItem = true;

            sim.Step(All(sim, input));

            Assert.AreEqual(3f, sim.Rider(0).BoostStored);
            Assert.AreEqual(ItemType.Boost, sim.Rider(0).HeldItem);
            Assert.AreEqual(0.5f * sim.Tuning(0).Accel * Dt, sim.Rider(0).Speed, 1e-5f);
            Assert.Less(sim.Rider(0).Heading, 0.2f, "turned back along the road, not by the steer pressed");
        }

        [Test]
        public void BoostStarted_OncePerStart_FromPressOrItem()
        {
            var sim = Started(RaceHarness.Config(2));
            sim.EditRider(0).BoostStored = 3f;
            sim.EditRider(1).HeldItem = ItemType.Boost;
            var inputs = All(sim, RiderInput.Neutral);
            inputs[0].Boost = true;
            inputs[1].UseItem = true;

            sim.Step(inputs);

            CollectionAssert.AreEqual(new[]
            {
                new SimEvent(SimEventType.ItemUsed, 1, -1, (int)ItemType.Boost),
                new SimEvent(SimEventType.BoostStarted, 0),
                new SimEvent(SimEventType.BoostStarted, 1),
            }, sim.EventsThisTick);

            sim.Step(inputs);

            Assert.IsEmpty(sim.EventsThisTick, "both are already boosting");
        }

        [TestCase(0.06f, SimEventType.TrickLanded)]
        [TestCase(5f, SimEventType.Crashed)]
        public void Touchdown_ReportsTheTrickByItsCatalogIndex(float duration, SimEventType expected)
        {
            var sim = Started(RaceHarness.Config(2));
            ref var r = ref sim.EditRider(0);
            r.Airborne = true;
            r.Height = 0.001f;
            r.VerticalVelocity = -5f;
            r.Trick = new TrickAttempt { Slot = 2, TrickIndex = 6, Duration = duration, Performing = true };

            sim.Step(All(sim, RiderInput.Neutral));

            CollectionAssert.AreEqual(new[] { new SimEvent(expected, 0, -1, 6) }, sim.EventsThisTick);
        }

        [Test]
        public void MotorEvents_AreReportedForTheRider()
        {
            var sim = Started(RaceHarness.Config(2, track: TrackFixtures.TestOval(withShortcut: true)));
            var idle = All(sim, RiderInput.Neutral);

            SimEvent[] StepOnce()
            {
                sim.Step(idle);
                return sim.EventsThisTick.ToArray();
            }

            Place(sim, 1, 30f, 7.9f);
            CollectionAssert.AreEqual(new[] { new SimEvent(SimEventType.WallHit, 1) }, StepOnce());

            // Just past the gate line, at the gate's centre: inside the opening's inner edge.
            Place(sim, 1, 220.1f, 5f);
            sim.EditRider(1).Speed = 20f;
            CollectionAssert.AreEqual(new[] { new SimEvent(SimEventType.EnteredShortcut, 1) }, StepOnce());

            // Off its edge halfway along, over the infield: near the mouth the main road would
            // be underneath, and the rider would be put back on it.
            sim.EditRider(1).S = 35f;
            sim.EditRider(1).Lateral = 4f;
            CollectionAssert.AreEqual(new[] { new SimEvent(SimEventType.FellOff, 1) }, StepOnce());

            var after = new List<SimEvent>();
            for (var n = 0; n < 60; n++) after.AddRange(StepOnce());
            CollectionAssert.AreEqual(new[] { new SimEvent(SimEventType.Respawned, 1) }, after);
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            var config = RaceHarness.Config(6,
                track: TrackFixtures.TestOval(withShortcut: true, withBoostPad: true, withItemBoxes: true));
            var sim = Started(config);
            var inputs = new RiderInput[6];

            void Sixty()
            {
                for (var n = 0; n < 60; n++)
                {
                    for (var i = 0; i < 6; i++)
                    {
                        inputs[i] = TestDrivers.FollowCentre(sim, i);
                        inputs[i].UseItem = n % 20 == 0;
                        inputs[i].Boost = n == 30;
                        inputs[i].TrickSlot = 0;
                        inputs[i].TrickTaps = 1;
                    }
                    sim.Step(inputs);
                }
            }

            // The first calls let the runtime set itself up.
            Sixty();
            Sixty();

            // Unity's Mono may not move this counter: the control array shows whether it does.
            var before = GC.GetAllocatedBytesForCurrentThread();
            Sixty();
            var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            before = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(new byte[4096]);
            var control = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.WriteLine($"60 racing steps: {bytes} bytes; a 4096-byte control array: {control}");
            Assert.AreEqual(0L, bytes);

            // So Unity's allocation recorder is the real check, shown first to catch an allocation.
            TestDelegate allocate = () => GC.KeepAlive(new byte[4096]);
            Assert.That(allocate, new AllocatingGCMemoryConstraint());
            TestDelegate step = Sixty;
            Assert.That(step, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
