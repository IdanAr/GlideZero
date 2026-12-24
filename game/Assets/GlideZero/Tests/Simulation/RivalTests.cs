using System;
using System.Collections.Generic;
using System.Linq;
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
            TrackDefinition track = null)
        {
            track ??= Track;
            var rider = Rider(d);
            rider.IsBot = false;
            var sim = new RaceSimulation(new RaceConfig
            {
                Track = track, Mode = RaceMode.TimeAttack, Riders = new[] { rider }, Seed = seed,
                Tuning = tuning, Tricks = TrickCatalog.Default,
            });
            return (sim, new RivalBrain(0, RivalProfile.For(d), unchecked(seed * 7919u), new RivalLine(track, tuning)));
        }

        static Run Alone(BotDifficulty d, uint seed, TuningSet tuning = null, TrackDefinition track = null)
        {
            var (sim, brain) = Solo(d, seed, tuning ?? TuningSet.Street(), track);
            var inputs = new RiderInput[1];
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
                    if (e.Type == SimEventType.ObstacleHit)
                    {
                        run.ObstacleHits++;
                        if (sim.Config.Track.Obstacles[e.Value].IsTimed) run.TimedHits++;
                    }
                    if (e.Type == SimEventType.DriftStarted) run.Drifts.Add(r.S);
                }
            }
            if (sim.Result != null && !sim.Result.Order[0].Dnf) run.Seconds = sim.Result.Order[0].Seconds;
            run.Hash = sim.ComputeHash();
            TestContext.WriteLine($"{sim.Config.Track.Id} {d} {seed}: {run.Seconds:F2} s, falls {run.Falls}, walls {run.WallHits}, "
                + $"obstacles {run.ObstacleHits}, of those timed {run.TimedHits}, drifts {run.Drifts.Count}, top {run.TopSpeed:F1}");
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

        static IEnumerable<Run> All(BotDifficulty d, TrackDefinition track = null) =>
            Enumerable.Range(1, Seeds).Select(seed => Shipped(d, (uint)seed, track));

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
            var shoves = 0;
            for (uint seed = 1; seed <= 20; seed++)
            {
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
                        if (e.Type == SimEventType.Shoved && e.Rider == 0) shoves++;
                }
            }
            return shoves;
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
