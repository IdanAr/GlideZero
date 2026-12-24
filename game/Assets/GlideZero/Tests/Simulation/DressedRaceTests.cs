using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>Races of six where everybody wears three pieces of 5 points, against the same races without any.</summary>
    public class DressedRaceTests
    {
        const int Races = 64;
        const int Riders = 6;
        const float OnePiece = 5f / 45f;

        static RiderStats Dressed(uint seed, int rider)
        {
            var random = new SimRandom(seed * 31u + (uint)rider);
            var stats = new RiderStats();
            for (var piece = 0; piece < 3; piece++)
                switch (random.Range(0, 4))
                {
                    case 0: stats.TopSpeed += OnePiece; break;
                    case 1: stats.Acceleration += OnePiece; break;
                    case 2: stats.Cornering += OnePiece; break;
                    default: stats.Balance += OnePiece; break;
                }
            return stats;
        }

        static (int falls, float mean, float gap, int unfinished) Run(TrackDefinition track, BotDifficulty level, uint seed, bool dressed)
        {
            var config = new RaceConfig
            {
                Track = track, Mode = RaceMode.Solo, Seed = seed, Tuning = TuningSet.Street(), Tricks = TrickCatalog.Default,
                Riders = Enumerable.Range(0, Riders).Select(i => new RiderEntry
                {
                    Name = "Rival", Board = Boards.Allround, Loadout = new[] { 1, 4, 6, 7 }, IsBot = true, Difficulty = level,
                    Stats = dressed ? Dressed(seed, i) : default,
                }).ToArray(),
            };
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[Riders];
            var falls = 0;
            for (var i = 0; i < 60 * 300 && sim.Phase != RacePhase.Finished; i++)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                    if (e.Type == SimEventType.Fell) falls++;
            }
            var done = sim.Result.Order.Where(o => !o.Dnf).Select(o => o.Seconds).ToArray();
            return (falls, done.Average(), done.Max() - done.Min(), Riders - done.Length);
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Clothes_MakeNobodyFallMore_NorSpreadTheField(string id)
        {
            var track = TrackLibrary.All.Single(t => t.Id == id);
            var bare = new (int falls, float mean, float gap, int unfinished)[Races];
            var dressed = new (int falls, float mean, float gap, int unfinished)[Races];
            Parallel.For(0, 2 * Races, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                var with = i % 2 == 1;
                (with ? dressed : bare)[i / 2] = Run(track, BotDifficulty.Normal, (uint)(i / 2) + 1, with);
            });
            var before = bare.Sum(r => r.falls);
            var after = dressed.Sum(r => r.falls);
            TestContext.WriteLine(FormattableString.Invariant(
                $"{id}: falls {before} -> {after}, mean {bare.Average(r => r.mean):0.0} -> {dressed.Average(r => r.mean):0.0} s, first to last {bare.Average(r => r.gap):0.0} -> {dressed.Average(r => r.gap):0.0} s"));
            Assert.AreEqual(0, dressed.Sum(r => r.unfinished));
            Assert.LessOrEqual(after, before * 1.1f);
            Assert.LessOrEqual(dressed.Average(r => r.gap), bare.Average(r => r.gap) * 1.15f);
        }
    }
}
