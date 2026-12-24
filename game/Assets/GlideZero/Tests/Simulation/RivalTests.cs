using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The street rival: quick, by the player's own rules, and not afraid to push.</summary>
    public class RivalTests
    {
        const int Seeds = 8;

        sealed class Run
        {
            public float Seconds = float.NaN;
            public int Falls;
            public int WallHits;
            public int ObstacleHits;
            /// <summary>Hits on the hazards that follow the race clock, of those.</summary>
            public int TimedHits;
            public int Shortcuts;
            public int FallsOff;
            public float TopSpeed;
            public float LongestStop;
            public ulong Hash;
            /// <summary>Where on the lap each drift started, and the metres ridden by then.</summary>
            public readonly List<float> Drifts = new List<float>();
        }

        static readonly TrackDefinition Track = TrackLibrary.BackAlleys();
        static readonly TrackDefinition City = TrackLibrary.NeonCity();
        static readonly Dictionary<(string, BotDifficulty, uint), Run> Runs = new Dictionary<(string, BotDifficulty, uint), Run>();

        static RiderEntry Rider(BotDifficulty d) => new RiderEntry
        {
            Name = "Rival", Board = Boards.Allround, Loadout = new[] { 1, 4, 6, 7 }, IsBot = true, Difficulty = d,
        };

        /// <summary>The rival by itself: only a player's entry may race alone, so its brain drives one.</summary>
        static (RaceSimulation sim, RivalBrain brain) Solo(BotDifficulty d, uint seed, TuningSet tuning,
            TrackDefinition track = null, RivalProfile? profile = null)
        {
            track ??= Track;
            var rider = Rider(d);
            rider.IsBot = false;
            var sim = new RaceSimulation(new RaceConfig
            {
                Track = track, Mode = RaceMode.TimeAttack, Riders = new[] { rider }, Seed = seed,
                Tuning = tuning, Tricks = TrickCatalog.Default,
            });
            return (sim, new RivalBrain(0, profile ?? RivalProfile.For(d), unchecked(seed * 7919u),
                new RivalRoute(track, tuning)));
        }

        static Run Alone(BotDifficulty d, uint seed, TuningSet tuning = null, TrackDefinition track = null,
            RivalProfile? profile = null, float wait = 0f, bool print = true)
        {
            var (sim, brain) = Solo(d, seed, tuning ?? TuningSet.Street(), track, profile);
            var inputs = new RiderInput[1];
            while (sim.RaceSeconds < wait) sim.Step(inputs);
            var run = new Run();
            var stopped = 0f;
            for (var i = 0; i < 60 * 240 && sim.Phase != RacePhase.Finished; i++)
            {
                inputs[0] = brain.Think(sim);
                sim.Step(inputs);
                ref readonly var r = ref sim.Rider(0);
                run.TopSpeed = MathF.Max(run.TopSpeed, r.Speed);
                stopped = sim.Phase == RacePhase.Racing && MathF.Abs(r.Speed) < 1f ? stopped + SimConstants.Dt : 0f;
                run.LongestStop = MathF.Max(run.LongestStop, stopped);
                foreach (var e in sim.EventsThisTick)
                {
                    if (e.Type == SimEventType.Fell) run.Falls++;
                    if (e.Type == SimEventType.WallHit) run.WallHits++;
                    if (e.Type == SimEventType.EnteredShortcut) run.Shortcuts++;
                    if (e.Type == SimEventType.FellOff) run.FallsOff++;
                    if (e.Type == SimEventType.ObstacleHit)
                    {
                        run.ObstacleHits++;
                        if (sim.Config.Track.Obstacles[e.Value].IsTimed) run.TimedHits++;
                    }
                    if (e.Type == SimEventType.DriftStarted) run.Drifts.Add(r.S);
                }
            }
            if (sim.Result != null && !sim.Result.Order[0].Dnf) run.Seconds = sim.Result.Order[0].Seconds - wait;
            run.Hash = sim.ComputeHash();
            if (print) TestContext.WriteLine(Told(sim.Config.Track, d, seed, run));
            return run;
        }

        /// <summary>By the shipped rules; each is driven once.</summary>
        static Run Shipped(BotDifficulty d, uint seed, TrackDefinition track = null)
        {
            track ??= Track;
            var key = (track.Id, d, seed);
            if (!Runs.TryGetValue(key, out var run)) Runs[key] = run = Alone(d, seed, track: track);
            return run;
        }

        static IEnumerable<Run> All(BotDifficulty d, TrackDefinition track = null)
        {
            var on = track ?? Track;
            var missing = Enumerable.Range(1, Seeds).Select(seed => (uint)seed)
                .Where(seed => !Runs.ContainsKey((on.Id, d, seed))).ToArray();
            var runs = new Run[missing.Length];
            // Each ride is a race of its own, so they can go side by side. Only the test's own thread may print.
            Parallel.For(0, runs.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 },
                i => runs[i] = Alone(d, missing[i], track: on, print: false));
            for (var i = 0; i < runs.Length; i++)
            {
                Runs[(on.Id, d, missing[i])] = runs[i];
                TestContext.WriteLine(Told(on, d, missing[i], runs[i]));
            }
            return Enumerable.Range(1, Seeds).Select(seed => Runs[(on.Id, d, (uint)seed)]).ToArray();
        }

        static string Told(TrackDefinition track, BotDifficulty d, uint seed, Run run) =>
            $"{track.Id} {d} {seed}: {run.Seconds:F2} s, falls {run.Falls}, walls {run.WallHits}, "
            + $"obstacles {run.ObstacleHits}, of those timed {run.TimedHits}, shortcuts {run.Shortcuts}, off them {run.FallsOff}, drifts {run.Drifts.Count}, top {run.TopSpeed:F1}";

        /// <summary>The two hairpins, as stretches of the lap a drift for them starts in.</summary>
        static List<(float from, float to)> Hairpins()
        {
            var found = new List<(float, float)>();
            var from = -1f;
            for (var s = 0f; s < Track.LapLength; s += 1f)
            {
                var tight = MathF.Abs(Track.Main.Sample(s).Curvature) > 1f / 18f;
                if (tight && from < 0f) from = s;
                if (tight || from < 0f) continue;
                // The hairpins turn about half round; other tight bends don't.
                if (s - from > 30f) found.Add((from - 15f, s));
                from = -1f;
            }
            return found;
        }

        [Test]
        public void Hard_FinishesInTime()
        {
            foreach (var run in All(BotDifficulty.Hard)) Assert.That(run.Seconds, Is.InRange(105f, 120f));
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Levels_AreApart(string id)
        {
            var track = TrackLibrary.All.Single(t => t.Id == id);
            foreach (BotDifficulty d in Enum.GetValues(typeof(BotDifficulty))) All(d, track);
            for (uint seed = 1; seed <= Seeds; seed++)
            {
                var hard = Shipped(BotDifficulty.Hard, seed, track).Seconds;
                var normal = Shipped(BotDifficulty.Normal, seed, track).Seconds;
                var easy = Shipped(BotDifficulty.Easy, seed, track).Seconds;
                Assert.GreaterOrEqual(normal - hard, 2f, $"normal after hard, seed {seed}");
                Assert.GreaterOrEqual(easy - normal, 2f, $"easy after normal, seed {seed}");
            }
        }

        [Test]
        public void Hard_DriftsThroughBothHairpins_OnMostLaps()
        {
            var hairpins = Hairpins();
            Assert.AreEqual(2, hairpins.Count);
            foreach (var run in All(BotDifficulty.Hard))
                foreach (var (from, to) in hairpins)
                    Assert.GreaterOrEqual(run.Drifts.Count(s => s >= from && s <= to), 2, $"{from:F0} to {to:F0}");
        }

        [Test]
        public void Hard_FallsAtMostOnce()
        {
            foreach (var run in All(BotDifficulty.Hard)) Assert.LessOrEqual(run.Falls, 1);
        }

        [Test]
        public void City_HardRarelyMeetsAHazard()
        {
            Assert.LessOrEqual(All(BotDifficulty.Hard, City).Average(r => r.TimedHits), 1.0);
            Assert.LessOrEqual(All(BotDifficulty.Hard, City).Average(r => r.Falls), 0.5);
        }

        [Test]
        public void City_EasyMeetsThemMoreThanHard() =>
            Assert.Greater(All(BotDifficulty.Easy, City).Sum(r => r.TimedHits), All(BotDifficulty.Hard, City).Sum(r => r.TimedHits));

        [Test]
        public void City_HardTouchesWallsLittle() =>
            Assert.LessOrEqual(All(BotDifficulty.Hard, City).Average(r => r.WallHits), 2.0);

        [TestCase(BotDifficulty.Easy, "alleys")]
        [TestCase(BotDifficulty.Normal, "alleys")]
        [TestCase(BotDifficulty.Hard, "alleys")]
        [TestCase(BotDifficulty.Easy, "neon-city")]
        [TestCase(BotDifficulty.Normal, "neon-city")]
        [TestCase(BotDifficulty.Hard, "neon-city")]
        public void NeverGetsStuck(BotDifficulty d, string id)
        {
            foreach (var run in All(d, TrackLibrary.All.Single(t => t.Id == id)))
            {
                Assert.IsFalse(float.IsNaN(run.Seconds));
                Assert.Less(run.LongestStop, 2.5f);
            }
        }

        /// <summary>Of all the times the riders of eight races came to a gate, the share they went in.</summary>
        static float ShareTaken(BotDifficulty d) =>
            All(d, City).Sum(r => r.Shortcuts) / (float)(Seeds * City.Laps * City.Shortcuts.Count);

        [Test]
        public void Hard_TakesMostShortcuts() => Assert.GreaterOrEqual(ShareTaken(BotDifficulty.Hard), 0.8f);

        [Test]
        public void Easy_RarelyTries() => Assert.That(ShareTaken(BotDifficulty.Easy), Is.GreaterThan(0f).And.LessThanOrEqualTo(0.2f));

        static readonly BotDifficulty[] Quick = { BotDifficulty.Hard, BotDifficulty.Normal };
        static double _lapWithout = double.NaN;

        /// <summary>
        /// Seconds a lap by those who always take the shortcuts given. Each run waits half a second
        /// longer at the line than the last, over the 12 s in which every gate and barrier comes
        /// round again: how a gate happens to stand would otherwise decide the result.
        /// </summary>
        static double LapWith(params Shortcut[] shortcuts)
        {
            var c = City;
            var track = new TrackDefinition(c.Id, c.DisplayName, c.IsNight, c.Main, c.Laps, c.Ramps, c.BoostPads,
                c.ItemBoxes, shortcuts, c.MedalSeconds, c.Obstacles, c.Rules);
            const int waits = 24;
            var seconds = new double[Quick.Length * waits];
            // Each ride is a race of its own, so they can go side by side. Only the test's own thread may print.
            Parallel.For(0, seconds.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
            {
                var d = Quick[i / waits];
                var n = (uint)(i % waits);
                var p = RivalProfile.For(d);
                var always = new RivalProfile(p.ReactionSeconds, p.LineNoise, p.CornerShare, p.DriftChance, p.ShoveChance, 1f);
                seconds[i] = Alone(d, n, track: track, profile: always, wait: n * 0.5f, print: false).Seconds;
            });
            return seconds.Sum() / (seconds.Length * c.Laps);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void EachShortcut_SavesOneToTwoSeconds(int gate)
        {
            if (double.IsNaN(_lapWithout)) _lapWithout = LapWith();
            var saved = _lapWithout - LapWith(City.Shortcuts[gate]);
            TestContext.WriteLine($"saves {saved:F2} s a lap");
            Assert.That(saved, Is.InRange(1.0, 2.0));
        }

        [Test]
        public void RivalsOnShortcuts_DontGetStuck()
        {
            foreach (BotDifficulty d in Enum.GetValues(typeof(BotDifficulty)))
                foreach (var run in All(d, City)) Assert.Less(run.LongestStop, 4f);
            Assert.LessOrEqual(All(BotDifficulty.Hard, City).Average(r => r.FallsOff), 0.5);
        }

        [Test]
        public void Drifting_IsWorthASecondALap()
        {
            var without = TuningSet.Street();
            without.KickDrift = false;
            for (uint seed = 1; seed <= 3; seed++)
                Assert.GreaterOrEqual(Alone(BotDifficulty.Hard, seed, without).Seconds
                    - Shipped(BotDifficulty.Hard, seed).Seconds, 3f);
        }

        [Test]
        public void TopSpeed_IsNeverMoreThanThePlayers()
        {
            var t = TuningSet.Street();
            var most = StatModel.Derive(default(RiderStats), Boards.Allround, t).MaxSpeed * t.BoostSpeedMultiplier;
            foreach (var run in All(BotDifficulty.Hard)) Assert.LessOrEqual(run.TopSpeed, most + 0.01f);
        }

        [Test]
        public void SameSeed_SameRace()
        {
            Assert.AreEqual(Shipped(BotDifficulty.Normal, 3).Hash, Alone(BotDifficulty.Normal, 3).Hash);
            Assert.AreNotEqual(Shipped(BotDifficulty.Normal, 3).Hash, Shipped(BotDifficulty.Normal, 4).Hash);
        }

        /// <summary>Two riders side by side on the straight home, the player next to the wall. How often is the player shoved?</summary>
        static int Shoves(BotDifficulty d)
        {
            var shoves = new int[20];
            Parallel.For(0, shoves.Length, new ParallelOptions { MaxDegreeOfParallelism = 6 }, at =>
            {
                var seed = (uint)at + 1;
                var config = new RaceConfig
                {
                    Track = Track, Mode = RaceMode.Solo, Seed = seed, Tuning = TuningSet.Street(),
                    Riders = new[] { new RiderEntry { Name = "You", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 } }, Rider(d) },
                    Tricks = TrickCatalog.Default,
                };
                var sim = new RaceSimulation(config);
                var bots = new BotController(config);
                var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
                while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
                for (var i = 0; i < 2; i++)
                {
                    ref var r = ref sim.EditRider(i);
                    r.S = r.Progress = Track.LapLength - 40f;
                    r.Lateral = i == 0 ? -7f : -4f;
                    r.Speed = 24f;
                }
                for (var n = 0; n < 60; n++)
                {
                    inputs[0] = RiderInput.Neutral;
                    inputs[0].Throttle = 1f;
                    bots.FillInputs(sim, inputs);
                    sim.Step(inputs);
                    foreach (var e in sim.EventsThisTick)
                        if (e.Type == SimEventType.Shoved && e.Rider == 0) shoves[at]++;
                }
            });
            return shoves.Sum();
        }

        [Test]
        public void Shoves_ARiderNextToAWall()
        {
            var hard = Shoves(BotDifficulty.Hard);
            var easy = Shoves(BotDifficulty.Easy);
            TestContext.WriteLine($"of 20: hard {hard}, easy {easy}");
            Assert.GreaterOrEqual(hard, 12);
            Assert.LessOrEqual(easy, 7);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Two_RaceToTheEnd(int seed)
        {
            var config = new RaceConfig
            {
                Track = Track, Mode = RaceMode.Solo, Seed = (uint)seed, Tuning = TuningSet.Street(),
                Riders = new[] { Rider(BotDifficulty.Hard), Rider(BotDifficulty.Hard) }, Tricks = TrickCatalog.Default,
            };
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[2];
            for (var i = 0; i < 60 * 240 && sim.Phase != RacePhase.Finished; i++)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
            }
            foreach (var row in sim.Result.Order)
            {
                Assert.IsFalse(row.Dnf);
                Assert.Less(row.Seconds, 130f);
            }
        }

        [Test]
        public void Profiles_GetSharper()
        {
            var easy = RivalProfile.For(BotDifficulty.Easy);
            var hard = RivalProfile.For(BotDifficulty.Hard);
            Assert.AreEqual((0.1f, 0.5f, 0.9f), (easy.ShortcutChance,
                RivalProfile.For(BotDifficulty.Normal).ShortcutChance, hard.ShortcutChance));
            Assert.AreEqual((0.30f, 1.2f, 0.80f, 0.4f, 0.1f),
                (easy.ReactionSeconds, easy.LineNoise, easy.CornerShare, easy.DriftChance, easy.ShoveChance));
            Assert.AreEqual((0.08f, 0.2f, 1.0f, 1.0f, 0.9f),
                (hard.ReactionSeconds, hard.LineNoise, hard.CornerShare, hard.DriftChance, hard.ShoveChance));
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Think_AllocatesNothing(string id)
        {
            var (sim, brain) = Solo(BotDifficulty.Hard, 1, TuningSet.Street(), TrackLibrary.All.Single(t => t.Id == id));
            var inputs = new RiderInput[1];
            void Ride(int ticks)
            {
                for (var i = 0; i < ticks; i++)
                {
                    inputs[0] = brain.Think(sim);
                    sim.Step(inputs);
                }
            }
            Ride(60 * 90);
            var before = GC.GetAllocatedBytesForCurrentThread();
            Ride(600);
            var after = GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(before, after);
        }
    }
}
