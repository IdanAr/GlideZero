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
        /// <summary>Somebody at the controls: what they mean to do, and how well their hands do it.</summary>
        public sealed class Hands
        {
            public string Name;
            public RivalProfile Mind;
            /// <summary>Ticks the hands are behind the eyes, on top of the mind's own lateness.</summary>
            public int LateTicks;
            /// <summary>The most they steer wrong.</summary>
            public float WrongSteer;
        }

        static readonly Hands Good = new Hands { Name = "good", Mind = new RivalProfile(0.12f, 0.6f, 0.97f, 1f, 0f, 0f) };
        static readonly Hands Learner = new Hands
            { Name = "learner", Mind = new RivalProfile(0.25f, 1f, 0.88f, 0.7f, 0f, 0f), LateTicks = 5, WrongSteer = 0.25f };

        /// <summary>Seconds before a wrong steer changes.</summary>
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

        public static Ride Race(TrackDefinition track, RiderStats stats, BoardDefinition board, Hands hands, uint seed,
            RivalRoute route, TuningSet tuning)
        {
            var rider = new RiderEntry { Name = "Test", Board = board, Stats = stats, Loadout = new[] { 1, 4, 6, 7 } };
            return Race(track, RaceMode.TimeAttack, new[] { rider }, hands, seed, route, tuning, out _);
        }

        /// <summary>The first rider is the one tested. The others, if any, are the game's own rivals.</summary>
        public static Ride Race(TrackDefinition track, RaceMode mode, RiderEntry[] riders, Hands hands, uint seed,
            RivalRoute route, TuningSet tuning, out int place)
        {
            var config = new RaceConfig
            {
                Track = track, Mode = mode, Seed = seed, Tuning = tuning, Tricks = TrickCatalog.Default, Riders = riders,
            };
            var sim = new RaceSimulation(config);
            var rivals = new BotController(config);
            var brain = new RivalBrain(0, hands.Mind, unchecked(seed * 7919u), route);
            var random = new Random((int)seed);
            var late = new Queue<RiderInput>(Enumerable.Repeat(RiderInput.Neutral, hands.LateTicks));
            var inputs = new RiderInput[riders.Length];
            float wrong = 0f, wanted = 0f;
            int falls = 0, stumbles = 0;
            for (var n = 0; n < SimConstants.TickRate * LongestRace && sim.Phase != RacePhase.Finished; n++)
            {
                rivals.FillInputs(sim, inputs);
                late.Enqueue(brain.Think(sim));
                inputs[0] = late.Dequeue();
                if (hands.WrongSteer > 0f)
                {
                    if (n % (int)(WrongSeconds * SimConstants.TickRate) == 0) wanted = ((float)random.NextDouble() * 2f - 1f) * hands.WrongSteer;
                    wrong += (wanted - wrong) * 0.1f;
                    inputs[0].Steer = Math.Clamp(inputs[0].Steer + wrong, -1f, 1f);
                }
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                    if (e.Rider != 0) continue;
                    else if (e.Type == SimEventType.Fell || e.Type == SimEventType.Crashed) falls++;
                    else if (e.Type == SimEventType.Stumbled) stumbles++;
            }
            var at = sim.Phase == RacePhase.Finished ? sim.Result.Order.ToList().FindIndex(row => row.Rider == 0 && !row.Dnf) : -1;
            place = at + 1;
            return new Ride(at >= 0 ? sim.Result.Order[at].Seconds : float.NaN, falls, stumbles);
        }

        /// <summary>The same seeds for everything measured, so that luck is shared.</summary>
        public static Ride[] Races(TrackDefinition track, RiderStats stats, BoardDefinition board, bool learner, int count,
            TuningSet tuning = null) => Races(track, stats, board, learner ? Learner : Good, count, tuning);

        public static Ride[] Races(TrackDefinition track, RiderStats stats, BoardDefinition board, Hands hands, int count,
            TuningSet tuning = null)
        {
            var t = tuning ?? TuningSet.Street();
            var route = new RivalRoute(track, t);
            var rides = new Ride[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Threads },
                i => rides[i] = Race(track, stats, board, hands, (uint)i + 1, route, t));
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
