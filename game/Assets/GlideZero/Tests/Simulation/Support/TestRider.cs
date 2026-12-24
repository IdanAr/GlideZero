using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GlideZero.Simulation.Tests
{
    /// <summary>
    /// One rider alone on a street track, to measure what stats and boards are worth: the street
    /// rival's own brain, either at its best or with the hands of somebody who is still learning.
    /// It takes no shortcuts, whose luck would hide what is measured.
    /// </summary>
    public static class TestRider
    {
        /// <summary>Ticks a learner's hands are behind their eyes, on top of the brain's own lateness.</summary>
        const int LateTicks = 5;
        /// <summary>The most a learner steers wrong, and the seconds before that changes.</summary>
        const float WrongSteer = 0.25f;
        const float WrongSeconds = 0.5f;
        const float LongestRace = 420f;
        const int Threads = 8;

        public readonly struct Ride
        {
            public readonly float Seconds;
            public readonly int Falls;
            public readonly int Stumbles;
            public Ride(float seconds, int falls, int stumbles) => (Seconds, Falls, Stumbles) = (seconds, falls, stumbles);
        }

        static RivalProfile Profile(bool learner) => learner
            ? new RivalProfile(0.25f, 1f, 0.88f, 0.7f, 0f, 0f)
            : new RivalProfile(0.12f, 0.6f, 0.97f, 1f, 0f, 0f);

        public static Ride Race(TrackDefinition track, RiderStats stats, BoardDefinition board, bool learner, uint seed,
            RivalRoute route, TuningSet tuning)
        {
            var sim = new RaceSimulation(new RaceConfig
            {
                Track = track, Mode = RaceMode.TimeAttack, Seed = seed, Tuning = tuning, Tricks = TrickCatalog.Default,
                Riders = new[] { new RiderEntry { Name = "Test", Board = board, Stats = stats, Loadout = new[] { 1, 4, 6, 7 } } },
            });
            var brain = new RivalBrain(0, Profile(learner), unchecked(seed * 7919u), route);
            var random = new Random((int)seed);
            var late = new Queue<RiderInput>(Enumerable.Repeat(RiderInput.Neutral, learner ? LateTicks : 0));
            var inputs = new RiderInput[1];
            float wrong = 0f, wanted = 0f;
            int falls = 0, stumbles = 0;
            for (var n = 0; n < SimConstants.TickRate * LongestRace && sim.Phase != RacePhase.Finished; n++)
            {
                late.Enqueue(brain.Think(sim));
                inputs[0] = late.Dequeue();
                if (learner)
                {
                    if (n % (int)(WrongSeconds * SimConstants.TickRate) == 0) wanted = ((float)random.NextDouble() * 2f - 1f) * WrongSteer;
                    wrong += (wanted - wrong) * 0.1f;
                    inputs[0].Steer = Math.Clamp(inputs[0].Steer + wrong, -1f, 1f);
                }
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                    if (e.Type == SimEventType.Fell || e.Type == SimEventType.Crashed) falls++;
                    else if (e.Type == SimEventType.Stumbled) stumbles++;
            }
            var done = sim.Phase == RacePhase.Finished && !sim.Result.Order[0].Dnf;
            return new Ride(done ? sim.Result.Order[0].Seconds : float.NaN, falls, stumbles);
        }

        /// <summary>The same seeds for everything measured, so that luck is shared.</summary>
        public static Ride[] Races(TrackDefinition track, RiderStats stats, BoardDefinition board, bool learner, int count,
            TuningSet tuning = null)
        {
            var t = tuning ?? TuningSet.Street();
            var route = new RivalRoute(track, t);
            var rides = new Ride[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Threads },
                i => rides[i] = Race(track, stats, board, learner, (uint)i + 1, route, t));
            return rides;
        }

        /// <summary>Seconds gained in 2 minutes against no stats on the Allround board.</summary>
        public static double Worth(Ride[] with, Ride[] without)
        {
            var before = without.Average(ride => ride.Seconds);
            return (before - with.Average(ride => ride.Seconds)) / before * 120.0;
        }
    }
}
