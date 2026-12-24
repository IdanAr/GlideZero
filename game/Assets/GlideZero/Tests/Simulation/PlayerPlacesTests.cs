using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>
    /// Where a beginner, an average player and an expert finish, and which medals they win. The
    /// economy is set from these numbers, so print them again when the riding or the rivals change.
    /// </summary>
    public class PlayerPlacesTests
    {
        static readonly TestRider.Hands[] Players =
        {
            new TestRider.Hands { Name = "beginner", Mind = new RivalProfile(0.25f, 1f, 0.88f, 0.5f, 0f, 0.1f, 0.4f, 0.3f, 2f, 0.4f), LateTicks = 5, WrongSteer = 0.25f },
            new TestRider.Hands { Name = "average", Mind = new RivalProfile(0.18f, 0.6f, 0.92f, 0.8f, 0.3f, 0.4f, 0.7f, 0.6f, 1f, 0.7f), LateTicks = 2, WrongSteer = 0.1f },
            new TestRider.Hands { Name = "expert", Mind = new RivalProfile(0.08f, 0.3f, 1f, 1f, 0.8f, 0.9f, 0.9f, 0.95f, 0.3f, 0.95f) },
        };

        /// <summary>A first set of one stat each, as everybody wears.</summary>
        static RiderStats FirstSet(int which) => new RiderStats
        {
            TopSpeed = which % 4 == 0 ? 1f / 3 : 0f, Acceleration = which % 4 == 1 ? 1f / 3 : 0f,
            Cornering = which % 4 == 2 ? 1f / 3 : 0f, Balance = which % 4 == 3 ? 1f / 3 : 0f,
        };

        static int[] Places(TrackDefinition track, TestRider.Hands hands, BotDifficulty level, int races)
        {
            var tuning = TuningSet.For(track.Rules);
            var route = new RivalRoute(track, tuning);
            var places = new int[7];
            Parallel.For(0, races, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                var riders = Enumerable.Range(0, 6).Select(n => new RiderEntry
                {
                    Name = "Rider", Board = Boards.Allround, Stats = FirstSet(i + n * 3), Loadout = new[] { 1, 4, 6, 7 },
                    IsBot = n > 0, Difficulty = level,
                }).ToArray();
                TestRider.Race(track, RaceMode.Solo, riders, hands, (uint)i + 1, route, tuning, out var place);
                Interlocked.Increment(ref places[place]);
            });
            return places;
        }

        [TestCase(200), Explicit("Prints the numbers EconomyTests lives by")]
        public void PlacesAndMedals(int races)
        {
            foreach (var track in TrackLibrary.All.Where(track => track.Rules == RidingRules.Street))
                foreach (var hands in Players)
                {
                    foreach (BotDifficulty level in Enum.GetValues(typeof(BotDifficulty)))
                    {
                        var places = Places(track, hands, level, races);
                        TestContext.WriteLine($"{track.Id} {hands.Name} {level}: places 1-6 "
                            + string.Join(" ", places.Skip(1).Select(n => (100.0 * n / races).ToString("0"))) + $" %, unfinished {places[0]}, mean "
                            + (places.Select((n, at) => (double)n * at).Sum() / Math.Max(1, races - places[0])).ToString("0.0"));
                    }
                    var alone = TestRider.Races(track, default, Boards.Allround, hands, races);
                    var medals = alone.Select(ride => MedalRules.Evaluate(ride.Seconds, track.MedalSeconds)).ToArray();
                    TestContext.WriteLine($"{track.Id} {hands.Name} alone: {alone.Average(ride => ride.Seconds):0.0} s, falls {alone.Average(ride => ride.Falls):0.0}, "
                        + string.Join(", ", new[] { Medal.None, Medal.Bronze, Medal.Silver, Medal.Gold }.Select(m => $"{m} {medals.Count(x => x == m) * 100 / races}%")));
                }
        }
    }
}
