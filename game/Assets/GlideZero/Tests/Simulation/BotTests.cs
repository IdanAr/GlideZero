using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace GlideZero.Simulation.Tests
{
    public class BotTests
    {
        const int Seeds = 10;
        const int MaxTicks = 20000;
        const int CountdownTicks = 180;

        static readonly BotDifficulty E = BotDifficulty.Easy;
        static readonly BotDifficulty N = BotDifficulty.Normal;
        static readonly BotDifficulty H = BotDifficulty.Hard;

        /// <summary>What one bot race did.</summary>
        sealed class RaceRun
        {
            public RaceConfig Config;
            public RaceSimulation Sim;
            public readonly List<SimEvent> Events = new List<SimEvent>();
            public readonly List<ulong> Hashes = new List<ulong>();

            public BotDifficulty DifficultyOf(int rider) => Config.Riders[rider].Difficulty;

            public int Count(SimEventType type, BotDifficulty d) =>
                Events.Count(e => e.Type == type && e.Rider >= 0 && DifficultyOf(e.Rider) == d);

            public IEnumerable<float> FinishSeconds(BotDifficulty d) =>
                Sim.Result.Order.Where(o => DifficultyOf(o.Rider) == d).Select(o => o.Seconds);
        }

        static RaceConfig BotConfig(uint seed, TrackDefinition track, params BotDifficulty[] grid)
        {
            var config = RaceHarness.Config(grid.Length, track: track ?? TrackFixtures.TestOval(), seed: seed);
            for (var i = 0; i < grid.Length; i++)
            {
                config.Riders[i].IsBot = true;
                config.Riders[i].Difficulty = grid[i];
            }
            return config;
        }

        static RaceRun Run(RaceConfig config, int maxTicks = MaxTicks, Action<RaceSimulation> eachTick = null)
        {
            var run = new RaceRun { Config = config, Sim = new RaceSimulation(config) };
            var bots = new BotController(config);
            var inputs = new RiderInput[config.Riders.Count];
            for (var n = 0; n < maxTicks && run.Sim.Phase != RacePhase.Finished; n++)
            {
                bots.FillInputs(run.Sim, inputs);
                run.Sim.Step(inputs);
                // A finished rider is coasted by the race, not ridden by its bot.
                foreach (var e in run.Sim.EventsThisTick)
                    if (e.Rider < 0 || !FinishedBefore(run.Sim, e.Rider)) run.Events.Add(e);
                run.Hashes.Add(run.Sim.ComputeHash());
                eachTick?.Invoke(run.Sim);
            }
            return run;
        }

        /// <summary>What a rider wears is for the eye alone.</summary>
        [Test]
        public void Look_ChangesNothingInTheRace()
        {
            var ends = new List<ulong>();
            foreach (var (outfit, colours) in new[] { (0, 0), (3, 1) })
            {
                var config = BotConfig(3, TrackLibrary.BackAlleys(), H, N, E, H, N, E);
                config.Tuning = TuningSet.Street();
                config.Riders[0].Outfit = outfit;
                config.Riders[0].Colours = colours;
                ends.Add(Run(config, 40 * 60).Hashes.Last());
            }
            Assert.AreEqual(ends[0], ends[1]);
        }

        static bool FinishedBefore(RaceSimulation sim, int rider)
        {
            var finish = sim.Rider(rider).FinishTick;
            return finish >= 0 && finish < sim.Tick;
        }

        /// <summary>
        /// A loadout for the races that compare crashes. The TestOval ramp gives about 1.2 s of
        /// air at Easy's cruising speed and 1.3 s at Hard's, and every option of the default
        /// loadout (1.0 s at most) fits into that: there is no "one step too long" pick, so
        /// TrickErrorChance could never crash a bot. Nor could it with options only a tenth of a
        /// second apart, which the landing tolerance covers. With these (0.35 to 1.7 s), the
        /// longest fitting pick at either speed is the 1.0 s one, and the next, 1.35 s, crashes
        /// at Easy's speed.
        /// </summary>
        static readonly int[] LongTricks = { 0, 2, 5, 7 };

        // Easy and Hard side by side, a pair to each grid row so that neither starts ahead.
        static List<RaceRun> _easyVsHard;
        static List<RaceRun> EasyVsHard => _easyVsHard ??= Enumerable.Range(1, Seeds)
            .Select(seed =>
            {
                var config = BotConfig((uint)seed, null, E, H, H, E, E, H);
                foreach (var rider in config.Riders) rider.Loadout = (int[])LongTricks.Clone();
                return Run(config);
            })
            .ToList();

        static int Total(IEnumerable<RaceRun> runs, SimEventType type, BotDifficulty d) =>
            runs.Sum(r => r.Count(type, d));

        [Test]
        public void Profiles_MatchTheTable()
        {
            var easy = BotProfile.For(E);
            Assert.AreEqual(0.90f, easy.Throttle);
            Assert.AreEqual(2.0f, easy.LineNoise);
            Assert.AreEqual(0.30f, easy.DecisionInterval);
            Assert.AreEqual(0.85f, easy.CornerSafety);
            Assert.AreEqual(0.30f, easy.TrickErrorChance);
            Assert.AreEqual(0.5f, easy.ItemUseChance);
            Assert.AreEqual(3.0f, easy.ItemMaxDelay);
            Assert.AreEqual(0.4f, easy.ShortcutChance);

            var normal = BotProfile.For(N);
            Assert.AreEqual(0.95f, normal.Throttle);
            Assert.AreEqual(1.5f, normal.LineNoise);
            Assert.AreEqual(0.20f, normal.DecisionInterval);
            Assert.AreEqual(0.95f, normal.CornerSafety);
            Assert.AreEqual(0.10f, normal.TrickErrorChance);
            Assert.AreEqual(0.8f, normal.ItemUseChance);
            Assert.AreEqual(1.5f, normal.ItemMaxDelay);
            Assert.AreEqual(0.7f, normal.ShortcutChance);

            var hard = BotProfile.For(H);
            Assert.AreEqual(1.0f, hard.Throttle);
            Assert.AreEqual(0.6f, hard.LineNoise);
            Assert.AreEqual(0.10f, hard.DecisionInterval);
            Assert.AreEqual(1.0f, hard.CornerSafety);
            Assert.AreEqual(0.03f, hard.TrickErrorChance);
            Assert.AreEqual(1.0f, hard.ItemUseChance);
            Assert.AreEqual(0.5f, hard.ItemMaxDelay);
            Assert.AreEqual(1.0f, hard.ShortcutChance);
        }

        [Test]
        public void FillInputs_WritesOnlyTheBotSlots()
        {
            var config = BotConfig(3, null, H, H, H);
            config.Riders[1].IsBot = false;
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[3];
            var marker = RiderInput.Neutral;
            marker.Brake = 0.123f;

            for (var n = 0; n < CountdownTicks + 30; n++)
            {
                inputs[1] = marker;
                bots.FillInputs(sim, inputs);
                Assert.AreEqual(marker, inputs[1], $"tick {sim.Tick}");
                sim.Step(inputs);
            }
            Assert.Greater(inputs[0].Throttle, 0f);
            Assert.Greater(inputs[2].Throttle, 0f);
        }

        [Test]
        public void Countdown_BotsSendNeutral()
        {
            var config = BotConfig(3, null, E, N, H);
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[3];
            while (sim.Phase == RacePhase.Countdown)
            {
                bots.FillInputs(sim, inputs);
                foreach (var input in inputs) Assert.AreEqual(RiderInput.Neutral, input);
                sim.Step(inputs);
            }
        }

        [Test]
        public void EveryDifficulty_FinishesThreeLaps()
        {
            var run = Run(BotConfig(7, null, E, N, H, E, N, H));

            Assert.AreEqual(RacePhase.Finished, run.Sim.Phase);
            Assert.That(run.Sim.Result.Order.Select(o => o.Dnf), Has.All.False);
            Assert.AreEqual(6, run.Events.Count(e => e.Type == SimEventType.Finished));
        }

        [Test]
        public void Hard_BeatsEasy_OnAverage_Over10Seeds()
        {
            var easy = EasyVsHard.SelectMany(r => r.FinishSeconds(E)).Average();
            var hard = EasyVsHard.SelectMany(r => r.FinishSeconds(H)).Average();
            TestContext.WriteLine($"mean finish: Easy {easy:F2} s, Hard {hard:F2} s");

            Assert.Less(hard, easy * 0.97f);
        }

        [Test]
        public void Hard_CrashesOnUnder10PercentOfJumps_EasyMoreThanHard()
        {
            var hardJumps = Total(EasyVsHard, SimEventType.Launched, H);
            var hardCrashes = Total(EasyVsHard, SimEventType.Crashed, H);
            var easyJumps = Total(EasyVsHard, SimEventType.Launched, E);
            var easyCrashes = Total(EasyVsHard, SimEventType.Crashed, E);
            TestContext.WriteLine(
                $"crashes: Easy {easyCrashes}/{easyJumps} jumps, Hard {hardCrashes}/{hardJumps} jumps");

            Assert.Greater(hardJumps, 0);
            Assert.Less(hardCrashes, 0.1 * hardJumps);
            Assert.Greater((double)easyCrashes / easyJumps, (double)hardCrashes / hardJumps);
        }

        [Test]
        public void Hard_TricksOnAtLeast80PercentOfJumps()
        {
            var jumps = Total(EasyVsHard, SimEventType.Launched, H);
            var tricks = Total(EasyVsHard, SimEventType.TrickLanded, H)
                + Total(EasyVsHard, SimEventType.Crashed, H);
            TestContext.WriteLine($"Hard tricks: {tricks}/{jumps} jumps");

            Assert.Greater(jumps, 0);
            Assert.GreaterOrEqual(tricks, 0.8 * jumps);
        }

        [Test]
        public void Normal_UsesAtLeast60PercentOfItemsPicked()
        {
            var track = TrackFixtures.TestOval(withItemBoxes: true);
            var runs = Enumerable.Range(1, Seeds)
                .Select(seed => Run(BotConfig((uint)seed, track, N, N, N, N, N, N)))
                .ToList();
            var picked = Total(runs, SimEventType.ItemPicked, N);
            var used = Total(runs, SimEventType.ItemUsed, N);
            TestContext.WriteLine($"Normal items: used {used} of {picked} picked");

            Assert.Greater(picked, 0);
            Assert.GreaterOrEqual(used, 0.6 * picked);
        }

        [Test]
        public void SameDifficulty_DifferentSeeds_RideDifferentLines()
        {
            var lateral = new List<float>[2];
            for (var k = 0; k < 2; k++)
            {
                var laterals = lateral[k] = new List<float>();
                Run(BotConfig((uint)(11 + k), null, N, N), eachTick: sim =>
                {
                    if (sim.Phase == RacePhase.Racing && sim.Lap(0) == 2) laterals.Add(sim.Rider(0).Lateral);
                });
            }

            var ticks = Math.Min(lateral[0].Count, lateral[1].Count);
            Assert.Greater(ticks, 0);
            var meanGap = Enumerable.Range(0, ticks).Average(t => Math.Abs(lateral[0][t] - lateral[1][t]));
            TestContext.WriteLine($"mean |dLateral| over lap 2: {meanGap:F2} m");

            Assert.Greater(meanGap, 0.5);
        }

        /// <summary>How often Easy skips the shortcut is measured on the real tracks, in BotLevelTests.</summary>
        [Test]
        public void Hard_TakesShortcut_NobodyFallsOff()
        {
            var run = Run(BotConfig(5, TrackFixtures.TestOval(withShortcut: true), H, E, E, H));

            for (var i = 0; i < 4; i++)
            {
                var entered = run.Events.Count(e => e.Type == SimEventType.EnteredShortcut && e.Rider == i);
                TestContext.WriteLine($"rider {i} ({run.DifficultyOf(i)}): {entered} shortcuts");
                if (run.DifficultyOf(i) == H) Assert.GreaterOrEqual(entered, 2, $"rider {i}");
            }
            Assert.AreEqual(0, run.Events.Count(e => e.Type == SimEventType.FellOff), "nobody falls off the shortcut");
        }

        /// <summary>
        /// A line decided on the main path is across the main path; held onto a shortcut, it
        /// would steer for the gate's offset there, off the shortcut's edge. So the brain
        /// decides again on entering, and rides the shortcut's own centreline.
        /// </summary>
        [Test]
        public void EnteringShortcut_DecidesAfresh_OnThatTick()
        {
            // Slow decisions and no wander, so a held line would still be the gate's.
            var profile = new BotProfile(1f, 0f, 1f, 1f, 0f, 0f, 0f, 1f);
            var config = RaceHarness.Config(1, RaceMode.TimeAttack, TrackFixtures.TestOval(withShortcut: true));
            var gate = config.Track.Shortcuts[0];
            Assert.Greater(gate.GateLateralMin, 2f, "the gate is well off the centreline");
            var sim = new RaceSimulation(config);
            var brain = new BotBrain(0, profile, 1);
            var inputs = new RiderInput[1];

            for (var n = 0; n < MaxTicks && sim.Rider(0).PathId == 0; n++)
            {
                inputs[0] = brain.Think(sim);
                sim.Step(inputs);
            }
            Assert.AreEqual(1, sim.Rider(0).PathId, "took the shortcut");

            // Toward the shortcut's own centreline, not the gate's offset across the main path.
            var fell = false;
            for (var n = 0; n < 60 && sim.Rider(0).PathId == 1; n++)
            {
                inputs[0] = brain.Think(sim);
                sim.Step(inputs);
                fell |= sim.EventsThisTick.Any(e => e.Type == SimEventType.FellOff);
            }
            TestContext.WriteLine($"lateral {sim.Rider(0).Lateral:F2} m a second into the shortcut");
            Assert.IsFalse(fell);
            Assert.Less(MathF.Abs(sim.Rider(0).Lateral), 1.5f);
        }

        [TestCase(BotDifficulty.Easy)]
        [TestCase(BotDifficulty.Normal)]
        [TestCase(BotDifficulty.Hard)]
        public void StuckBot_FacingWall_RecoversWithin3s(BotDifficulty d)
        {
            var config = BotConfig(9, null, d, d);
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[2];
            for (var n = 0; n < CountdownTicks; n++)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
            }
            Assert.AreEqual(RacePhase.Racing, sim.Phase);

            // Halfway round the first curve, at a standstill against its wall.
            const float curveS = 260f;
            ref var r = ref sim.EditRider(0);
            const float before = curveS;
            r.S = curveS;
            r.Progress = before;
            r.Lateral = 7.5f;
            r.LateralVelocity = 0f;
            r.Heading = 0f;
            r.Speed = 0f;
            r.WallContact = true;
            Assert.Greater(MathF.Abs(sim.Config.Track.SampleRider(0, curveS).Curvature), 0.01f);

            for (var n = 0; n < 180; n++)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
            }

            Assert.Greater(sim.Rider(0).Progress - before, 10f);
        }

        [Test]
        public void StuckBot_ReversesFor0Point6s_AfterStanding1Point5s()
        {
            var config = BotConfig(9, null, N, N);
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[2];
            while (sim.Phase == RacePhase.Countdown)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
            }

            // Held at a standstill, as if blocked.
            var ridden = new List<RiderInput>();
            for (var n = 0; n < 150; n++)
            {
                sim.EditRider(0).Speed = 0f;
                bots.FillInputs(sim, inputs);
                ridden.Add(inputs[0]);
                sim.Step(inputs);
            }

            var firstReverse = ridden.FindIndex(i => i.Brake == 1f);
            Assert.AreEqual(89, firstReverse, "1.5 s standing, the 90th tick reverses");
            Assert.That(ridden.Take(firstReverse).Select(i => i.Throttle), Has.All.GreaterThan(0f));
            var reversing = ridden.Skip(firstReverse).TakeWhile(i => i.Brake == 1f).ToList();
            Assert.AreEqual(36, reversing.Count, "0.6 s of reversing");
            Assert.That(reversing.Select(i => i.Throttle), Has.All.EqualTo(0f));
            // Grid slot 0 is left of the centreline, so it steers right, toward it.
            Assert.Less(sim.Rider(0).Lateral, 0f);
            Assert.That(reversing.Select(i => i.Steer), Has.All.GreaterThan(0f));
            Assert.Greater(ridden[firstReverse + 36].Throttle, 0f, "then drives on");
        }

        [Test]
        public void Bots_AreDeterministic()
        {
            var track = TrackFixtures.TestOval(withShortcut: true, withItemBoxes: true);
            var first = Run(BotConfig(42, track, E, N, H, E, N, H));
            var second = Run(BotConfig(42, track, E, N, H, E, N, H));

            Assert.Greater(first.Hashes.Count, CountdownTicks);
            CollectionAssert.AreEqual(first.Hashes, second.Hashes);
        }

        [Test]
        public void FillInputs_AllocatesNothing()
        {
            var config = BotConfig(4, TrackFixtures.TestOval(withShortcut: true, withItemBoxes: true),
                E, N, H, E, N, H);
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[6];

            void Sixty()
            {
                for (var n = 0; n < 60; n++)
                {
                    bots.FillInputs(sim, inputs);
                    sim.Step(inputs);
                }
            }

            // Through the countdown and well into the race, so that every brain is set up.
            for (var k = 0; k < 15; k++) Sixty();
            Assert.AreEqual(RacePhase.Racing, sim.Phase);

            TestDelegate allocate = () => GC.KeepAlive(new byte[4096]);
            Assert.That(allocate, new AllocatingGCMemoryConstraint());
            TestDelegate step = Sixty;
            Assert.That(step, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
