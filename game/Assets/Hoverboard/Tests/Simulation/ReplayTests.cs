using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    public class ReplayTests
    {
        const int MaxTicks = 15000;

        static RaceConfig Config(uint seed) => RaceHarness.Config(6, seed: seed,
            track: TrackFixtures.TestOval(withShortcut: true, withBoostPad: true, withItemBoxes: true));

        /// <summary>Mostly forward and central, with seeded noise, trick taps at the ramp, boost and items.</summary>
        static Func<RaceSimulation, int, RiderInput> NoisyDriver(uint seed)
        {
            var rng = new SimRandom(seed);
            return (sim, i) =>
            {
                var input = TestDrivers.FollowCentre(sim, i);
                input.Steer += rng.Range(-0.6f, 0.6f);
                if (rng.Range(0, 100) < 3) input.Brake = rng.NextFloat();
                var s = sim.Rider(i).S;
                if (s > 100f && s < 112f && rng.Range(0, 100) < 20)
                {
                    input.TrickSlot = (sbyte)rng.Range(0, 4);
                    input.TrickTaps = (byte)rng.Range(1, 3);
                }
                input.Boost = rng.Range(0, 100) < 2;
                input.UseItem = rng.Range(0, 100) < 2;
                return input;
            };
        }

        [Test]
        public void Replay_SameConfigAndInputs_IdenticalHashEveryTick()
        {
            var sim = new RaceSimulation(Config(7));
            var record = new List<RiderInput[]>();
            var driver = NoisyDriver(42);
            var seen = new int[Enum.GetValues(typeof(SimEventType)).Length];
            var live = new List<ulong>();

            for (var tick = 0; tick < MaxTicks && sim.Phase != RacePhase.Finished; tick++)
            {
                RaceHarness.Run(sim, driver, 1, record);
                live.Add(sim.ComputeHash());
                foreach (var e in sim.EventsThisTick) seen[(int)e.Type]++;
            }

            TestContext.WriteLine($"{record.Count} ticks: " + string.Join(", ",
                Enum.GetNames(typeof(SimEventType)).Select((n, k) => $"{n} {seen[k]}")));
            Assert.AreEqual(RacePhase.Finished, sim.Phase);
            foreach (var type in new[]
            {
                SimEventType.TrickLanded, SimEventType.BoostStarted, SimEventType.ItemPicked,
                SimEventType.ItemUsed, SimEventType.LapCompleted, SimEventType.Finished,
            })
                Assert.Greater(seen[(int)type], 0, $"the race should exercise {type}");

            var first = RaceHarness.Replay(Config(7), record);
            var second = RaceHarness.Replay(Config(7), record);
            CollectionAssert.AreEqual(live, first);
            CollectionAssert.AreEqual(first, second);
            Assert.Greater(first.Distinct().Count(), first.Count / 2);
        }

        [Test]
        public void DifferentSeed_ChangesItemOutcome()
        {
            var one = new RaceSimulation(Config(1));
            var two = new RaceSimulation(Config(2));
            var driver = NoisyDriver(42);
            var firstPickup = -1;
            var picksOne = new List<int>();
            var picksTwo = new List<int>();
            var hashesDiffer = false;

            for (var tick = 0; tick < 3000; tick++)
            {
                var inputs = new RiderInput[one.RiderCount];
                for (var i = 0; i < inputs.Length; i++) inputs[i] = driver(one, i);
                one.Step(inputs);
                two.Step(inputs);

                var picked = one.EventsThisTick.Where(e => e.Type == SimEventType.ItemPicked).ToList();
                picksOne.AddRange(picked.Select(e => e.Value));
                picksTwo.AddRange(two.EventsThisTick
                    .Where(e => e.Type == SimEventType.ItemPicked).Select(e => e.Value));

                if (firstPickup < 0 && picked.Count > 0) firstPickup = one.Tick;
                if (firstPickup < 0)
                    for (var i = 0; i < one.RiderCount; i++)
                        Assert.AreEqual(one.Rider(i), two.Rider(i), $"before any pickup, tick {one.Tick}");
                else if (one.ComputeHash() != two.ComputeHash())
                    hashesDiffer = true;
            }

            TestContext.WriteLine($"first pickup on tick {firstPickup}; seed 1: {string.Join("", picksOne)}; "
                + $"seed 2: {string.Join("", picksTwo)}");
            Assert.Greater(firstPickup, 0);
            CollectionAssert.AreNotEqual(picksOne, picksTwo);
            Assert.IsTrue(hashesDiffer);
        }
    }
}
