using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// Each bot level alone on each real track, no items, with the game's bot loadout: Easy
    /// rides at about the reference driver's time × 1.08, Normal × 1.03 and Hard × 0.98, a
    /// little faster than a gold-medal run, each clearly slower than the level above it.
    /// </summary>
    public class BotLevelTests
    {
        const int Seeds = 8;
        /// <summary>Within this share of the level's target time.</summary>
        const float Band = 0.03f;
        /// <summary>Each level at least this much slower than the one above it.</summary>
        const float MinGap = 0.04f;
        /// <summary>GameFlow.BotLoadout, which GameFlowTests pins: the game's bots carry the long tricks.</summary>
        static readonly int[] BotLoadout = { 1, 4, 6, 7 };

        static readonly BotDifficulty[] Levels = { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard };

        /// <summary>The reference driver's time × this. Gold is × 1.03.</summary>
        static float TargetFactor(BotDifficulty d)
        {
            switch (d)
            {
                case BotDifficulty.Easy: return 1.08f;
                case BotDifficulty.Normal: return 1.03f;
                case BotDifficulty.Hard: return 0.98f;
                default: throw new ArgumentOutOfRangeException(nameof(d));
            }
        }

        sealed class Race
        {
            public float Seconds;
            public int WallHits;
            public int Falls;
            public int Crashes;
            public int Launches;
            public int Shortcuts;
        }

        static readonly Dictionary<(string, BotDifficulty), List<Race>> Cache =
            new Dictionary<(string, BotDifficulty), List<Race>>();
        static readonly Dictionary<string, float> References = new Dictionary<string, float>();

        static IEnumerable<string> TrackIds =>
            TrackLibrary.All.Where(t => t.Rules == RidingRules.Classic).Select(t => t.Id);

        static TrackDefinition Track(string id) => TrackLibrary.All.Single(t => t.Id == id);

        static IEnumerable<TestCaseData> TracksAndLevels =>
            from id in TrackIds
            from d in Levels
            select new TestCaseData(id, d);

        static float Reference(string id)
        {
            if (!References.TryGetValue(id, out var seconds))
                References[id] = seconds = BalanceTests.ReferenceRace(Track(id), default, Boards.Allround);
            return seconds;
        }

        /// <summary>
        /// One bot alone in a Time Attack race. Its brain is seeded as BotController seeds the
        /// first rider's. The race keeps counting events after the line; those aren't the bot's.
        /// </summary>
        static Race Alone(TrackDefinition track, BotDifficulty d, uint seed)
        {
            var config = new RaceConfig
            {
                Track = track,
                Mode = RaceMode.TimeAttack,
                Riders = new[] { new RiderEntry { Name = "bot", Board = Boards.Allround, Loadout = (int[])BotLoadout.Clone() } },
                Seed = seed,
                Tuning = new TuningSet(),
                Tricks = TrickCatalog.Default,
            };
            var sim = new RaceSimulation(config);
            var brain = new BotBrain(0, BotProfile.For(d), unchecked(seed * 7919u));
            var inputs = new RiderInput[1];
            var race = new Race();
            for (var n = 0; n < 40000 && sim.Phase != RacePhase.Finished; n++)
            {
                inputs[0] = brain.Think(sim);
                sim.Step(inputs);
                var finish = sim.Rider(0).FinishTick;
                if (finish >= 0 && finish < sim.Tick) continue;
                foreach (var e in sim.EventsThisTick)
                {
                    if (e.Type == SimEventType.WallHit) race.WallHits++;
                    if (e.Type == SimEventType.FellOff) race.Falls++;
                    if (e.Type == SimEventType.Crashed) race.Crashes++;
                    if (e.Type == SimEventType.Launched) race.Launches++;
                    if (e.Type == SimEventType.EnteredShortcut) race.Shortcuts++;
                }
            }
            Assert.AreEqual(RacePhase.Finished, sim.Phase);
            Assert.IsFalse(sim.Result.Order[0].Dnf);
            race.Seconds = sim.Result.Order[0].Seconds;
            return race;
        }

        static List<Race> Races(string id, BotDifficulty d)
        {
            if (!Cache.TryGetValue((id, d), out var races))
                Cache[(id, d)] = races = Enumerable.Range(1, Seeds).Select(s => Alone(Track(id), d, (uint)s)).ToList();
            return races;
        }

        static float Mean(string id, BotDifficulty d) => Races(id, d).Average(r => r.Seconds);

        [TestCaseSource(nameof(TracksAndLevels))]
        public void RaceTime_IsWithin3PercentOfTheLevelsTarget(string id, BotDifficulty d)
        {
            var target = Reference(id) * TargetFactor(d);
            var races = Races(id, d);
            var mean = Mean(id, d);
            TestContext.WriteLine($"{id} {d}: mean {mean:F2} s over {Seeds} seeds " +
                $"({races.Min(r => r.Seconds):F2}..{races.Max(r => r.Seconds):F2}), " +
                $"reference x {mean / Reference(id):F3}; target {target:F2} s (x {TargetFactor(d):F2})");

            Assert.That(mean, Is.InRange(target * (1f - Band), target * (1f + Band)));
        }

        [TestCaseSource(nameof(TrackIds))]
        public void EachLevel_IsAtLeast4PercentSlowerThanTheOneAbove(string id)
        {
            var easy = Mean(id, BotDifficulty.Easy);
            var normal = Mean(id, BotDifficulty.Normal);
            var hard = Mean(id, BotDifficulty.Hard);
            TestContext.WriteLine($"{id}: Easy {easy:F2} s, Normal {normal:F2} s (+{easy / normal - 1f:P1} to Easy), " +
                $"Hard {hard:F2} s (+{normal / hard - 1f:P1} to Normal)");

            Assert.GreaterOrEqual(easy, normal * (1f + MinGap));
            Assert.GreaterOrEqual(normal, hard * (1f + MinGap));
        }

        [TestCaseSource(nameof(TracksAndLevels))]
        public void NoWallHits_NoFallsAtNormalOrHard(string id, BotDifficulty d)
        {
            var races = Races(id, d);
            var falls = races.Sum(r => r.Falls);
            TestContext.WriteLine($"{id} {d}: {races.Sum(r => r.WallHits)} wall hits, {falls} falls, " +
                $"{races.Sum(r => r.Crashes)} crashes in {races.Sum(r => r.Launches)} jumps, " +
                $"{races.Sum(r => r.Shortcuts)} shortcuts in {Seeds * Track(id).Laps} laps");

            Assert.AreEqual(0, races.Sum(r => r.WallHits));
            if (d != BotDifficulty.Easy) Assert.AreEqual(0, falls);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Hard_TakesEveryShortcut_AndRarelyCrashes_EasySometimesSkips_AndCrashesMore(string id)
        {
            var laps = Seeds * Track(id).Laps * Track(id).Shortcuts.Count;
            var hard = Races(id, BotDifficulty.Hard);
            var easy = Races(id, BotDifficulty.Easy);

            Assert.AreEqual(laps, hard.Sum(r => r.Shortcuts));
            Assert.LessOrEqual(hard.Sum(r => r.Crashes), 0.05f * hard.Sum(r => r.Launches));
            Assert.Greater(easy.Sum(r => r.Shortcuts), 0, "Easy takes the shortcut sometimes");
            Assert.Less(easy.Sum(r => r.Shortcuts), laps, "and sometimes skips it");
            Assert.Greater((float)easy.Sum(r => r.Crashes) / easy.Sum(r => r.Launches),
                (float)hard.Sum(r => r.Crashes) / hard.Sum(r => r.Launches));
        }
    }
}
