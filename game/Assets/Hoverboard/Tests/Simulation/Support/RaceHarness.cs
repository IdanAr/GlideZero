using System;
using System.Collections.Generic;

namespace Hoverboard.Simulation.Tests
{
    public static class RaceHarness
    {
        /// <summary>Steps until the race is over or maxTicks steps have run, recording each step's inputs.</summary>
        public static void Run(RaceSimulation sim, Func<RaceSimulation, int, RiderInput> driver,
            int maxTicks, List<RiderInput[]> record = null)
        {
            for (var tick = 0; tick < maxTicks && sim.Phase != RacePhase.Finished; tick++)
            {
                var inputs = new RiderInput[sim.RiderCount];
                for (var i = 0; i < inputs.Length; i++) inputs[i] = driver(sim, i);
                record?.Add(inputs);
                sim.Step(inputs);
            }
        }

        /// <summary>A new race fed the recorded inputs: the hash after each tick.</summary>
        public static List<ulong> Replay(RaceConfig cfg, List<RiderInput[]> inputs)
        {
            var sim = new RaceSimulation(cfg);
            var hashes = new List<ulong>(inputs.Count);
            foreach (var tick in inputs)
            {
                sim.Step(tick);
                hashes.Add(sim.ComputeHash());
            }
            return hashes;
        }

        public static RiderEntry Entry(string name = "rider") => new RiderEntry
        {
            Name = name,
            Board = Boards.Allround,
            Loadout = new[] { 0, 1, 2, 3 },
        };

        public static RaceConfig Config(int riders, RaceMode mode = RaceMode.Solo,
            TrackDefinition track = null, uint seed = 1, TuningSet tuning = null)
        {
            var entries = new RiderEntry[riders];
            for (var i = 0; i < riders; i++) entries[i] = Entry($"rider {i}");
            return new RaceConfig
            {
                Track = track ?? TrackFixtures.TestOval(),
                Mode = mode,
                Riders = entries,
                Seed = seed,
                Tuning = tuning ?? new TuningSet(),
                Tricks = TrickCatalog.Default,
            };
        }
    }
}
