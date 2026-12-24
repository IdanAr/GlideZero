using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>What perks do to whole races of six rivals: how often they hit, how many falls they cost and what they change.</summary>
    public class PerkBalanceTests
    {
        const int Seeds = 8;
        /// <summary>Who changes places is a matter of luck, so that is judged over more races.</summary>
        const int ManySeeds = 32;
        const int Riders = 6;
        const int FallAfterHitTicks = 90;
        const int SecondHitTicks = 120;
        const int Kinds = 5;

        sealed class Race
        {
            public readonly int[] Hits = new int[Riders];
            public readonly int[] Used = new int[Kinds + 1];
            public int Falls;
            public int FallsAfterHits;
            public int DoubleHits;
            public int PlaceChanges;
            public float[] Seconds;
        }

        static readonly Dictionary<(string, BotDifficulty, bool), Race[]> Races = new Dictionary<(string, BotDifficulty, bool), Race[]>();

        static TrackDefinition TrackOf(string id, bool perks)
        {
            var c = TrackLibrary.All.Single(t => t.Id == id);
            return perks ? c : new TrackDefinition(c.Id, c.DisplayName, c.IsNight, c.Main, c.Laps, c.Ramps, c.BoostPads,
                new ItemBoxSlot[0], c.Shortcuts, c.MedalSeconds, c.Obstacles, c.Rules);
        }

        static Race Run(TrackDefinition track, BotDifficulty d, uint seed)
        {
            var config = new RaceConfig
            {
                Track = track, Mode = RaceMode.Solo, Seed = seed, Tuning = TuningSet.Street(), Tricks = TrickCatalog.Default,
                Riders = Enumerable.Range(0, Riders).Select(_ => new RiderEntry
                {
                    Name = "Rival", Board = Boards.Allround, Loadout = new[] { 1, 4, 6, 7 }, IsBot = true, Difficulty = d,
                }).ToArray(),
            };
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[Riders];
            var race = new Race();
            var lastHit = Enumerable.Repeat(-SecondHitTicks, Riders).ToArray();
            var places = sim.Standings.ToArray();
            for (var tick = 0; tick < 60 * 300 && sim.Phase != RacePhase.Finished; tick++)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                {
                    if (e.Type == SimEventType.ItemUsed) race.Used[e.Value]++;
                    if (IsPerkHit(in e))
                    {
                        if (tick - lastHit[e.Rider] < SecondHitTicks) race.DoubleHits++;
                        lastHit[e.Rider] = tick;
                        race.Hits[e.Rider]++;
                    }
                    if (e.Type != SimEventType.Fell && e.Type != SimEventType.FellOff) continue;
                    if (e.Type == SimEventType.Fell) race.Falls++;
                    if (race.Hits[e.Rider] > 0 && tick - lastHit[e.Rider] <= FallAfterHitTicks) race.FallsAfterHits++;
                }
                for (var i = 0; i < Riders; i++)
                {
                    if (places[i] != sim.Standings[i]) race.PlaceChanges++;
                    places[i] = sim.Standings[i];
                }
            }
            race.Seconds = sim.Result == null ? new float[0]
                : sim.Result.Order.Where(o => !o.Dnf).Select(o => o.Seconds).ToArray();
            return race;
        }

        static bool IsPerkHit(in SimEvent e) => e.Type == SimEventType.SpunOut || e.Type == SimEventType.LightningHit
            || e.Type == SimEventType.Stumbled && e.Value == (int)ItemType.Shockwave;

        /// <summary>Races share nothing, so they go side by side; only the test's own thread may print.</summary>
        static Race[] Of(string id, BotDifficulty d, bool perks = true)
        {
            if (Races.TryGetValue((id, d, perks), out var races)) return races;
            var count = d == BotDifficulty.Normal ? ManySeeds : Seeds;
            races = new Race[count];
            var track = TrackOf(id, perks);
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => races[i] = Run(track, d, (uint)i + 1));
            var first = races.Take(Seeds).ToArray();
            TestContext.WriteLine($"{id} {d}, perks {perks}: falls {first.Average(r => r.Falls) / Riders:F2}, "
                + $"after hits {first.Average(r => r.FallsAfterHits) / Riders:F2}, hits {first.Average(r => r.Hits.Average()):F2}, "
                + $"most {first.Max(r => r.Hits.Max())}, places changed {races.Average(r => r.PlaceChanges) / 2:F1}");
            return Races[(id, d, perks)] = races;
        }

        static readonly object[] All =
        {
            new object[] { "alleys", BotDifficulty.Easy }, new object[] { "alleys", BotDifficulty.Normal },
            new object[] { "alleys", BotDifficulty.Hard }, new object[] { "neon-city", BotDifficulty.Easy },
            new object[] { "neon-city", BotDifficulty.Normal }, new object[] { "neon-city", BotDifficulty.Hard },
        };

        [TestCaseSource(nameof(All))]
        public void Perks_KnockFewOffTheirBoards(string id, BotDifficulty d) =>
            Assert.LessOrEqual(Of(id, d).Average(r => r.FallsAfterHits) / Riders, 0.3);

        [TestCase("alleys", 1.0)]
        [TestCase("neon-city", 1.8)]
        public void Falls_StayFair(string id, double most)
        {
            Assert.LessOrEqual(Of(id, BotDifficulty.Normal).Take(Seeds).Average(r => r.Falls) / Riders, most);
            Assert.LessOrEqual(Of(id, BotDifficulty.Normal).Average(r => r.Falls) / Riders, most, "over many races");
        }

        [TestCaseSource(nameof(All))]
        public void Nobody_IsHitAgainAtOnce(string id, BotDifficulty d) => Assert.AreEqual(0, Of(id, d).Sum(r => r.DoubleHits));

        [TestCaseSource(nameof(All))]
        public void Hits_AreShared(string id, BotDifficulty d)
        {
            Assert.LessOrEqual(Of(id, d).Average(r => r.Hits.Average()), 3.0);
            Assert.LessOrEqual(Of(id, d).Max(r => r.Hits.Max()), 8);
        }

        [TestCaseSource(nameof(All))]
        public void Everybody_Finishes(string id, BotDifficulty d)
        {
            foreach (var race in Of(id, d)) Assert.AreEqual(Riders, race.Seconds.Length);
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void HardRiders_FinishClose(string id)
        {
            foreach (var race in Of(id, BotDifficulty.Hard)) Assert.LessOrEqual(race.Seconds.Max() - race.Seconds.Min(), 20f);
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Levels_StayApart(string id)
        {
            double Mean(BotDifficulty d) => Of(id, d).Average(r => r.Seconds.Average());
            Assert.Less(Mean(BotDifficulty.Hard), Mean(BotDifficulty.Normal));
            Assert.Less(Mean(BotDifficulty.Normal), Mean(BotDifficulty.Easy));
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void EveryKind_IsUsed(string id) =>
            Assert.GreaterOrEqual(Of(id, BotDifficulty.Normal).Take(Seeds).Count(r => r.Used.Skip(1).All(n => n > 0)), 6);

        [TestCaseSource(nameof(All))]
        public void Everybody_GetsToUseSome(string id, BotDifficulty d) =>
            Assert.GreaterOrEqual(Of(id, d).Average(r => r.Used.Sum()) / Riders, 2.0);

        /// <summary>Equal rivals all get perks, so it evens out: a race should be about as lively as one without, never duller.</summary>
        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Races_AreNoDuller(string id) =>
            Assert.GreaterOrEqual(Of(id, BotDifficulty.Normal).Average(r => r.PlaceChanges),
                Of(id, BotDifficulty.Normal, false).Average(r => r.PlaceChanges) * 0.9);

        /// <summary>Metres between a rider and one who started so far ahead, six seconds after the perk was used, or after nothing was.</summary>
        static float Gap(TrackDefinition track, RivalRoute route, float from, ItemType perk, float ahead, uint seed)
        {
            var tuning = TuningSet.Street();
            tuning.LightningHitChance = 1f;
            var sim = new RaceSimulation(RaceHarness.Config(2, tuning: tuning, track: track, seed: seed));
            var profile = new RivalProfile(0.08f, 0.2f, 1f, 0f, 0f, 0f);
            var brains = new[] { new RivalBrain(0, profile, seed * 7919u, route), new RivalBrain(1, profile, seed * 104729u, route) };
            var inputs = new RiderInput[2];
            while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
            for (var i = 0; i < 2; i++)
            {
                ref var r = ref sim.EditRider(i);
                r.S = r.Progress = from + i * ahead;
                r.Lateral = i == 0 ? -1f : 1f;
                r.Speed = 22f;
            }
            sim.Step(inputs);
            for (var tick = 0; tick < 6 * 60; tick++)
            {
                for (var i = 0; i < 2; i++)
                {
                    inputs[i] = brains[i].Think(sim);
                    inputs[i].UseItem = tick == 0 && i == 0;
                    sim.EditRider(i).HeldItem = tick == 0 && i == 0 ? perk : ItemType.None;
                }
                sim.Step(inputs);
            }
            return sim.Rider(0).Progress - sim.Rider(1).Progress;
        }

        [TestCase("alleys", 455f, ItemType.Boost, 8f)]
        [TestCase("neon-city", 760f, ItemType.Boost, 8f)]
        [TestCase("alleys", 455f, ItemType.Lightning, 12f)]
        [TestCase("neon-city", 760f, ItemType.Lightning, 12f)]
        public void APerk_IsWorthTenMetres(string id, float from, ItemType perk, float ahead)
        {
            var track = TrackOf(id, true);
            var route = new RivalRoute(track, TuningSet.Street());
            var gains = Enumerable.Range(1, 11).Select(k => Gap(track, route, from, perk, ahead, (uint)k)
                - Gap(track, route, from, ItemType.None, ahead, (uint)k)).OrderBy(m => m).ToArray();
            TestContext.WriteLine($"{id} {perk}: {gains[5]:F1} m");
            Assert.GreaterOrEqual(gains[5], 10f, "the middle one of eleven");
        }
    }
}
