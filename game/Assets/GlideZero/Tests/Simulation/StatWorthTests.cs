using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>What the stats and boards are worth in a race, in seconds, and that without them nothing has changed.</summary>
    public class StatWorthTests
    {
        const int Riders = 6;

        /// <summary>The ticks at which six rivals without stats finish, added up. Written down before
        /// stats meant anything. The ticks are Unity's: another runtime rounds a little differently.</summary>
        [TestCase("skypark", "41316, 41333, 41650")]
        [TestCase("alleys", "44379, 44009, 44035")]
        [TestCase("neon-city", "62880, 63935, 62696")]
        public void NoStats_RideAsBefore(string id, string before)
        {
            var track = TrackLibrary.All.Single(t => t.Id == id);
            var now = new int[3];
            Parallel.For(0, now.Length, i => now[i] = FinishTicks(track, (uint)i + 1));
            Assert.AreEqual(before, string.Join(", ", now));
        }

        const double Full = 1.0;
        const double FirstSet = 1.0 / 3;
        static readonly string[] Streets = { "alleys", "neon-city" };
        static readonly Dictionary<(string, bool), TestRider.Ride[]> Without = new Dictionary<(string, bool), TestRider.Ride[]>();

        static RiderStats Only(string stat, double value) => new RiderStats
        {
            TopSpeed = stat == "speed" ? (float)value : 0f, Acceleration = stat == "acceleration" ? (float)value : 0f,
            Cornering = stat == "cornering" ? (float)value : 0f, Balance = stat == "balance" ? (float)value : 0f,
        };

        /// <summary>Seconds in 2 minutes, half from a good rider and half from a learner.</summary>
        static double Worth(string id, RiderStats stats, BoardDefinition board, int races)
        {
            var track = TrackLibrary.All.Single(t => t.Id == id);
            var sum = 0.0;
            foreach (var learner in new[] { false, true })
            {
                if (!Without.TryGetValue((id, learner), out var none) || none.Length != races)
                    Without[(id, learner)] = none = TestRider.Races(track, default, Boards.Allround, learner, races);
                var rides = TestRider.Races(track, stats, board, learner, races);
                Assert.IsFalse(rides.Any(ride => float.IsNaN(ride.Seconds)), $"{id}: everybody finishes");
                var worth = TestRider.Worth(rides, none);
                TestContext.WriteLine($"{id}, {(learner ? "learner" : "good")}: {worth:+0.00;-0.00}");
                sum += worth;
            }
            return sum / 2;
        }

        static double OnBoth(string stat, double value, int races) =>
            Streets.Average(id => Worth(id, Only(stat, value), Boards.Allround, races));

        [Test]
        public void ALearner_FallsAndStumblesMore()
        {
            foreach (var track in TrackLibrary.All.Where(t => Streets.Contains(t.Id)))
            {
                var good = TestRider.Races(track, default, Boards.Allround, false, 50);
                var learner = TestRider.Races(track, default, Boards.Allround, true, 50);
                Assert.Greater(learner.Average(r => r.Seconds), good.Average(r => r.Seconds) * 1.1f);
                Assert.Greater(learner.Average(r => r.Falls), good.Average(r => r.Falls) + 1);
                Assert.Greater(learner.Average(r => r.Stumbles), good.Average(r => r.Stumbles) + 3);
            }
        }

        /// <summary>About two seconds each, so that no set of clothes is the one to have.</summary>
        [TestCase("speed")]
        [TestCase("acceleration")]
        [TestCase("cornering")]
        [TestCase("balance")]
        public void AFullStat_IsWorthTwoSeconds(string stat) =>
            Assert.That(OnBoth(stat, Full, 100), Is.InRange(1.4, 2.6));

        [TestCase("speed")]
        [TestCase("acceleration")]
        [TestCase("cornering")]
        [TestCase("balance")]
        [Explicit("300 races for each number")]
        public void AFullStat_AndAFirstSet_Closely(string stat)
        {
            Assert.That(OnBoth(stat, Full, 300), Is.InRange(1.6, 2.3));
            Assert.That(OnBoth(stat, FirstSet, 300), Is.InRange(0.5, 1.1));
        }

        /// <summary>100 races leave about a third of a second to luck.</summary>
        [Test]
        public void Boards_AreCloseToEachOther() => CheckBoards(100, 1.2, 1.0);

        [Test, Explicit("1000 races for each number")]
        public void Boards_AreCloseToEachOther_Closely() => CheckBoards(1000, 0.6, 0.25);

        /// <summary>None is far from Allround, and none is clearly the best on both tracks.</summary>
        static void CheckBoards(int races, double most, double clearly)
        {
            var best = new List<string>();
            foreach (var id in Streets)
            {
                var worth = Boards.All.ToDictionary(b => b.Id, b => b == Boards.Allround ? 0.0 : Worth(id, default, b, races));
                foreach (var pair in worth) Assert.LessOrEqual(Math.Abs(pair.Value), most, $"{pair.Key} on {id}");
                var ordered = worth.OrderByDescending(pair => pair.Value).ToArray();
                if (ordered[0].Value - ordered[1].Value > clearly) best.Add(ordered[0].Key);
            }
            CollectionAssert.AllItemsAreUnique(best);
        }

        static int FinishTicks(TrackDefinition track, uint seed)
        {
            var config = new RaceConfig
            {
                Track = track, Mode = RaceMode.Solo, Seed = seed, Tuning = TuningSet.For(track.Rules), Tricks = TrickCatalog.Default,
                Riders = Enumerable.Range(0, Riders).Select(_ => new RiderEntry
                {
                    Name = "Rival", Board = Boards.Allround, Loadout = new[] { 1, 4, 6, 7 }, IsBot = true, Difficulty = BotDifficulty.Normal,
                }).ToArray(),
            };
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[Riders];
            while (sim.Phase != RacePhase.Finished)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
            }
            return Enumerable.Range(0, Riders).Sum(i => sim.Rider(i).FinishTick);
        }
    }
}
