using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>Whole street races of six rivals, and the medal times that follow from the best of them.</summary>
    public class StreetBalanceTests
    {
        const int Seeds = 8;
        const int Riders = 6;

        sealed class Race
        {
            public float[] Seconds;
            public int Unfinished;
            public int Falls;
            public ulong Hash;
        }

        static readonly Dictionary<(string, BotDifficulty), Race[]> Races = new Dictionary<(string, BotDifficulty), Race[]>();
        static readonly Dictionary<(string, BotDifficulty), double> Alone = new Dictionary<(string, BotDifficulty), double>();

        static TrackDefinition TrackOf(string id) => TrackLibrary.All.Single(t => t.Id == id);

        static RiderEntry Rider(BotDifficulty d, bool isBot) => new RiderEntry
        {
            Name = "Rival", Board = Boards.Allround, Loadout = new[] { 1, 4, 6, 7 }, IsBot = isBot, Difficulty = d,
        };

        static Race Run(TrackDefinition track, BotDifficulty d, uint seed)
        {
            var config = new RaceConfig
            {
                Track = track, Mode = RaceMode.Solo, Seed = seed, Tuning = TuningSet.Street(), Tricks = TrickCatalog.Default,
                Riders = Enumerable.Range(0, Riders).Select(_ => Rider(d, true)).ToArray(),
            };
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[Riders];
            var race = new Race();
            for (var i = 0; i < 60 * 300 && sim.Phase != RacePhase.Finished; i++)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                    if (e.Type == SimEventType.Fell) race.Falls++;
            }
            race.Seconds = sim.Result == null ? new float[0]
                : sim.Result.Order.Where(o => !o.Dnf).Select(o => o.Seconds).ToArray();
            race.Unfinished = Riders - race.Seconds.Length;
            race.Hash = sim.ComputeHash();
            return race;
        }

        /// <summary>Eight races, each driven once. They share nothing, so they go side by side; only the test's own thread may print.</summary>
        static Race[] Of(string id, BotDifficulty d)
        {
            if (Races.TryGetValue((id, d), out var races)) return races;
            races = new Race[Seeds];
            var track = TrackOf(id);
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => races[i] = Run(track, d, (uint)i + 1));
            for (var i = 0; i < Seeds; i++)
                TestContext.WriteLine($"{id} {d} {i + 1}: {string.Join(" ", races[i].Seconds.Select(s => s.ToString("F1")))}, "
                    + $"falls {races[i].Falls}, unfinished {races[i].Unfinished}");
            return Races[(id, d)] = races;
        }

        /// <summary>The mean time of a rival with the road to itself. Only a player's entry may race alone, so its brain drives one.</summary>
        static double MeanAlone(string id, BotDifficulty d)
        {
            if (Alone.TryGetValue((id, d), out var mean)) return mean;
            var track = TrackOf(id);
            var seconds = new float[Seeds];
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                var tuning = TuningSet.Street();
                var sim = new RaceSimulation(new RaceConfig
                {
                    Track = track, Mode = RaceMode.TimeAttack, Seed = (uint)i + 1, Tuning = tuning,
                    Riders = new[] { Rider(d, false) }, Tricks = TrickCatalog.Default,
                });
                var brain = new RivalBrain(0, RivalProfile.For(d), unchecked(((uint)i + 1) * 7919u), new RivalRoute(track, tuning));
                var inputs = new RiderInput[1];
                for (var n = 0; n < 60 * 300 && sim.Phase != RacePhase.Finished; n++)
                {
                    inputs[0] = brain.Think(sim);
                    sim.Step(inputs);
                }
                seconds[i] = sim.Result == null || sim.Result.Order[0].Dnf ? float.NaN : sim.Result.Order[0].Seconds;
            });
            mean = seconds.Average();
            TestContext.WriteLine($"{id} {d} alone: {mean:F2} s ({string.Join(" ", seconds.Select(s => s.ToString("F1")))})");
            return Alone[(id, d)] = mean;
        }

        [TestCase("alleys", BotDifficulty.Easy)]
        [TestCase("alleys", BotDifficulty.Normal)]
        [TestCase("alleys", BotDifficulty.Hard)]
        [TestCase("neon-city", BotDifficulty.Easy)]
        [TestCase("neon-city", BotDifficulty.Normal)]
        [TestCase("neon-city", BotDifficulty.Hard)]
        public void SixRiders_AllFinish(string id, BotDifficulty level)
        {
            foreach (var race in Of(id, level)) Assert.AreEqual(0, race.Unfinished);
        }

        [TestCase("alleys", 1.0)]
        [TestCase("neon-city", 1.5)]
        public void SixRiders_FallsStayFair(string id, double most)
        {
            var mean = Of(id, BotDifficulty.Normal).Average(r => r.Falls / (double)Riders);
            TestContext.WriteLine($"{id}: {mean:F2} falls a rider");
            Assert.LessOrEqual(mean, most);
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void SixHardRiders_FinishClose(string id)
        {
            var gap = Of(id, BotDifficulty.Hard).Average(r => r.Seconds.Max() - r.Seconds.Min());
            TestContext.WriteLine($"{id}: {gap:F1} s from first to last");
            Assert.LessOrEqual(gap, 20.0);
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Medals_FollowTheHardRival(string id)
        {
            var hard = MeanAlone(id, BotDifficulty.Hard);
            var medals = TrackOf(id).MedalSeconds;
            var shares = new[] { 1.03, 1.10, 1.20 };
            for (var i = 0; i < 3; i++)
                Assert.That((double)medals[i], Is.EqualTo(hard * shares[i]).Within(1).Percent, $"medal {i}, 0 is gold");
        }

        /// <summary>A race ends some time after its winner. A bronze ride, and one a tenth slower, must still count.</summary>
        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Race_WaitsForASlowRider(string id)
        {
            var winner = Of(id, BotDifficulty.Hard).Min(r => r.Seconds.Min());
            Assert.GreaterOrEqual(winner + TuningSet.Street().FinishTimeoutSeconds, TrackOf(id).MedalSeconds[2] * 1.1f);
        }

        [Test]
        public void City_TakesAboutThreeMinutes() =>
            Assert.That(MeanAlone("neon-city", BotDifficulty.Normal), Is.InRange(155.0, 180.0));

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void SixRiders_SameSeed_SameRace(string id)
        {
            var races = Of(id, BotDifficulty.Normal);
            Assert.AreEqual(races[2].Hash, Run(TrackOf(id), BotDifficulty.Normal, 3).Hash);
            Assert.AreNotEqual(races[2].Hash, races[3].Hash);
        }
    }
}
