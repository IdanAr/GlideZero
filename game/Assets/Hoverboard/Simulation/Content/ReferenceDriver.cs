using System;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// The yardstick the balance is measured with: a flawless computer rider alone in a Time
    /// Attack race, no items, the same seed every time. The balance tests and the debug panel
    /// both drive it, so their numbers can't drift apart.
    /// </summary>
    public static class ReferenceDriver
    {
        public const uint Seed = 1;

        // Past the countdown and the sim's own Time Attack cap, so that the sim ends the race.
        const int MaxTicks = 40000;

        /// <summary>Full throttle, no wander, quick decisions, full grip, no mistakes, every shortcut.</summary>
        public static BotProfile Profile { get; } =
            new BotProfile(1.0f, 0f, 0.1f, 1.0f, 0f, 0f, 0f, 1.0f);

        /// <summary>One whole race. onStep runs after every tick.</summary>
        public static RaceSimulation Race(TrackDefinition track, RiderStats stats, BoardDefinition board,
            TuningSet tuning, BotProfile profile, uint seed = Seed, Action<RaceSimulation> onStep = null)
        {
            var config = new RaceConfig
            {
                Track = track,
                Mode = RaceMode.TimeAttack,
                Riders = new[]
                {
                    new RiderEntry
                    {
                        Name = "reference",
                        Stats = stats,
                        Board = board,
                        Loadout = new[] { 0, 1, 2, 3 },
                    },
                },
                Seed = seed,
                Tuning = tuning,
                Tricks = TrickCatalog.Default,
            };

            var sim = new RaceSimulation(config);
            var brain = new BotBrain(0, profile, seed);
            var inputs = new RiderInput[1];
            for (var n = 0; n < MaxTicks && sim.Phase != RacePhase.Finished; n++)
            {
                inputs[0] = brain.Think(sim);
                sim.Step(inputs);
                onStep?.Invoke(sim);
            }
            return sim;
        }

        /// <summary>The reference driver's finish time in seconds, or NaN if it never finished.</summary>
        public static float RaceTime(TrackDefinition track, RiderStats stats, BoardDefinition board,
            TuningSet tuning)
        {
            var sim = Race(track, stats, board, tuning, Profile);
            if (sim.Result == null || sim.Result.Order[0].Dnf) return float.NaN;
            return sim.Result.Order[0].Seconds;
        }
    }
}
