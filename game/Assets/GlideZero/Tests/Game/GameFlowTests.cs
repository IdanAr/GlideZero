using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    public class GameFlowTests
    {
        static GameFlow Chosen(RaceMode mode = RaceMode.Solo, BotDifficulty level = BotDifficulty.Normal,
            GameFlow flow = null)
        {
            flow = flow ?? new GameFlow();
            flow.Choose(TrackLibrary.SkyPark(), mode, level);
            return flow;
        }

        static RaceResult Finish(float seconds, bool dnf = false) =>
            new RaceResult(new[] { new RiderResult(0, dnf, dnf ? 0f : seconds, 100f) });

        [Test]
        public void Flow_MenuToRacingToResultsToMenu()
        {
            var flow = new GameFlow();
            Assert.AreEqual(GameScreen.MainMenu, flow.Current);

            var track = TrackLibrary.NeonDistrict();
            flow.Choose(track, RaceMode.TimeAttack, BotDifficulty.Hard);
            Assert.AreEqual(GameScreen.MainMenu, flow.Current, "choosing stays in the menu");
            Assert.AreSame(track, flow.Track);
            Assert.AreEqual(RaceMode.TimeAttack, flow.Mode);
            Assert.AreEqual(BotDifficulty.Hard, flow.BotLevel);

            flow.Start(1);
            Assert.AreEqual(GameScreen.Racing, flow.Current);

            flow.TogglePause();
            Assert.AreEqual(GameScreen.Paused, flow.Current);
            flow.TogglePause();
            Assert.AreEqual(GameScreen.Racing, flow.Current);

            flow.RaceEnded(Finish(100f));
            Assert.AreEqual(GameScreen.Results, flow.Current);
            flow.TogglePause();
            Assert.AreEqual(GameScreen.Results, flow.Current, "only a race pauses");

            flow.BackToMenu();
            Assert.AreEqual(GameScreen.MainMenu, flow.Current);
        }

        [Test]
        public void Choosing_IsForTheMenu_AndTellsTheScreens()
        {
            var flow = new GameFlow();
            Assert.Throws<InvalidOperationException>(() => flow.Start(1), "nothing is chosen yet");
            var told = 0;
            flow.ChoiceChanged += () => told++;
            flow.Choose(TrackLibrary.BackAlleys(), RaceMode.Solo, BotDifficulty.Easy);
            Assert.AreEqual(1, told);
            Assert.AreEqual(RidingRules.Street, flow.Rules, "the tuning panel shows its numbers at once");
            flow.Start(1);
            Assert.Throws<InvalidOperationException>(
                () => flow.Choose(TrackLibrary.SkyPark(), RaceMode.Solo, BotDifficulty.Easy));
            Assert.Throws<InvalidOperationException>(() => flow.Start(1));
        }

        [Test]
        public void Race_NeedsFourTricks()
        {
            var flow = Chosen();
            flow.Equipped.ToggleTrick(1);
            Assert.Throws<InvalidOperationException>(() => flow.Start(1));
            Assert.AreEqual(GameScreen.MainMenu, flow.Current);
            flow.Equipped.ToggleTrick(7);
            CollectionAssert.AreEqual(new[] { 0, 2, 4, 7 }, flow.Start(1).Riders[0].Loadout);
        }

        [Test]
        public void Solo_ConfigHasPlayerPlusFiveBotsAtChosenLevel()
        {
            var flow = Chosen(RaceMode.Solo, BotDifficulty.Hard);
            flow.Equipped.Ride(Boards.Rocket);
            var config = flow.Start(9);

            config.Validate();
            Assert.AreEqual(9u, config.Seed);
            Assert.AreEqual(6, config.Riders.Count);
            var player = config.Riders[0];
            Assert.IsFalse(player.IsBot);
            Assert.AreSame(Boards.Rocket, player.Board);

            for (var i = 1; i < 6; i++)
            {
                var bot = config.Riders[i];
                Assert.IsTrue(bot.IsBot);
                Assert.AreEqual($"Bot {i}", bot.Name);
                Assert.AreEqual(BotDifficulty.Hard, bot.Difficulty);
                Assert.AreSame(Boards.Allround, bot.Board);
                CollectionAssert.AreEqual(GameFlow.BotLoadout, bot.Loadout);
                Assert.AreEqual(default(RiderStats), bot.Stats);
            }
        }

        static EquippedSet Wearing(int character, int colours)
        {
            var set = EquippedSet.Load(null);
            set.Wear(set.Characters[character], colours);
            return set;
        }

        static GameFlow OnTheStreet(GameFlow flow, RaceMode mode = RaceMode.Solo)
        {
            flow.Choose(TrackLibrary.BackAlleys(), mode, BotDifficulty.Hard);
            return flow;
        }

        [Test]
        public void Street_IsARaceOfSix()
        {
            var flow = OnTheStreet(new GameFlow(null, Wearing(1, 1)));
            var config = flow.Start(1);

            config.Validate();
            Assert.AreEqual(6, config.Riders.Count);
            Assert.AreEqual(RiderLook.Whole(1, 1), config.Riders[0].Look);
            var looks = StreetLooks.Rivals(1, 1, 4, 5);
            for (var i = 1; i < 6; i++)
            {
                var rival = config.Riders[i];
                Assert.IsTrue(rival.IsBot);
                Assert.AreEqual($"Rival {i}", rival.Name);
                Assert.AreEqual(BotDifficulty.Hard, rival.Difficulty);
                Assert.AreSame(Boards.Allround, rival.Board);
                Assert.AreEqual(RiderLook.Whole(looks[i - 1].outfit, looks[i - 1].colours), rival.Look);
            }
        }

        [Test]
        public void Street_UsesOnlyTheCharactersThereAre()
        {
            var config = OnTheStreet(new GameFlow(null, new EquippedSet(null, new[] { "one", "two" }, TrickCatalog.Default))).Start(1);
            foreach (var rider in config.Riders) Assert.That(rider.Look.Head, Is.InRange(0, 1));
        }

        [Test]
        public void Street_TimeAttack_StaysAlone()
        {
            var config = OnTheStreet(new GameFlow(null, Wearing(1, 0)), RaceMode.TimeAttack).Start(1);
            config.Validate();
            Assert.AreEqual(1, config.Riders.Count);
            Assert.AreEqual(1, config.Riders[0].Look.Head);
        }

        /// <summary>The old track has only its old rider, whoever is equipped.</summary>
        [Test]
        public void ClassicTrack_GivesThePlayerTheFirstOldOutfit()
        {
            var flow = new GameFlow(null, Wearing(3, 1));
            var player = Chosen(flow: flow).Start(1).Riders[0];
            Assert.AreEqual(RiderLook.Whole(0, 0), player.Look);
            flow.BackToMenu();
            player = OnTheStreet(flow).Start(1).Riders[0];
            Assert.AreEqual(RiderLook.Whole(3, 1), player.Look);
        }

        [Test]
        public void Tuning_IsItsOwn_ForEachKindOfRules()
        {
            var flow = new GameFlow();
            flow.Tuning.Gravity += 5f;
            flow.Choose(TrackLibrary.BackAlleys(), RaceMode.TimeAttack, BotDifficulty.Normal);
            Assert.IsTrue(flow.Tuning.EqualsDefaults(RidingRules.Street));
            var street = flow.Start(1);
            Assert.IsTrue(street.Tuning.EqualsDefaults(RidingRules.Street));
            Assert.IsFalse(flow.MedalNotSaved);

            flow.Tuning.DriftSpeedLoss += 0.1f;
            flow.Restart(2);
            Assert.IsTrue(flow.MedalNotSaved);

            flow.BackToMenu();
            Chosen(RaceMode.TimeAttack, flow: flow).Start(1);
            Assert.IsTrue(flow.MedalNotSaved, "the classic numbers are still changed");
            flow.ResetTuning();
            Assert.IsTrue(flow.Tuning.EqualsDefaults());
            flow.BackToMenu();
            flow.Choose(TrackLibrary.BackAlleys(), RaceMode.TimeAttack, BotDifficulty.Normal);
            Assert.IsTrue(flow.Tuning.EqualsDefaults(RidingRules.Street));
        }

        [Test]
        public void TimeAttack_ConfigHasSinglePlayer()
        {
            var config = Chosen(RaceMode.TimeAttack).Start(1);
            config.Validate();
            Assert.AreEqual(RaceMode.TimeAttack, config.Mode);
            Assert.AreEqual(1, config.Riders.Count);
            Assert.IsFalse(config.Riders[0].IsBot);
        }

        [Test]
        public void Restart_SameTrackModeLoadout_NewSeed()
        {
            var flow = Chosen(RaceMode.Solo, BotDifficulty.Easy);
            flow.Equipped.ToggleTrick(0);
            flow.Equipped.ToggleTrick(3);
            var first = flow.Start(1);
            flow.TogglePause();

            var second = flow.Restart(2);

            Assert.AreEqual(GameScreen.Racing, flow.Current);
            Assert.AreSame(first.Track, second.Track);
            Assert.AreEqual(first.Mode, second.Mode);
            Assert.AreEqual(BotDifficulty.Easy, second.Riders[1].Difficulty);
            CollectionAssert.AreEqual(new[] { 1, 2, 4, 3 }, second.Riders[0].Loadout);
            Assert.AreEqual(2u, second.Seed);
        }

        [Test]
        public void PlayerStats_ApplyToNextConfigOnly()
        {
            var flow = Chosen(RaceMode.TimeAttack);
            var first = flow.Start(1);
            var gravity = first.Tuning.Gravity;

            flow.PlayerStats = RiderStats.Full;
            flow.Tuning.Gravity = gravity + 5f;

            Assert.AreEqual(default(RiderStats), first.Riders[0].Stats);
            Assert.AreEqual(gravity, first.Tuning.Gravity);

            var second = flow.Restart(2);
            Assert.AreEqual(RiderStats.Full, second.Riders[0].Stats);
            Assert.AreEqual(gravity + 5f, second.Tuning.Gravity);
            Assert.AreNotSame(flow.Tuning, second.Tuning);
        }

        [Test]
        public void BotsUseMyStats_CopiesPlayerStatsToBots()
        {
            var flow = Chosen();
            flow.PlayerStats = RiderStats.Full;
            flow.BotsUseMyStats = true;
            var config = flow.Start(1);
            Assert.IsTrue(config.Riders.All(r => r.Stats.Equals(RiderStats.Full)));
        }

        /// <summary>The lap of Back Alleys changed, so its times are kept under another name than before.</summary>
        [Test]
        public void TimeAttack_OnBackAlleys_IsRecordedForTheNewLap()
        {
            var path = Path.Combine(Path.GetTempPath(), "glidezero-alleys-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var store = new MedalStore(path);
                var flow = new GameFlow(store);
                flow.Choose(TrackLibrary.BackAlleys(), RaceMode.TimeAttack, BotDifficulty.Normal);
                flow.Start(1);
                flow.RaceEnded(new RaceResult(new[] { new RiderResult(0, false, 125f, 1f) }));

                Assert.AreEqual(125f, store.BestTime("alleys-2"));
                Assert.IsNull(store.BestTime("alleys"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void RaceEnded_TimeAttack_RecordsMedal_SoloAndDnfDoNot()
        {
            var directory = Path.Combine(Path.GetTempPath(), "glidezero-flow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var store = new MedalStore(Path.Combine(directory, "medals.json"));

                var solo = Chosen(RaceMode.Solo, flow: new GameFlow(store));
                solo.Start(1);
                solo.RaceEnded(Finish(100f));
                Assert.IsNull(store.BestTime("skypark"));

                var flow = Chosen(RaceMode.TimeAttack, flow: new GameFlow(store));
                flow.Start(1);
                flow.RaceEnded(Finish(0f, dnf: true));
                Assert.IsNull(store.BestTime("skypark"));
                Assert.IsFalse(flow.NewBest);
                Assert.AreEqual(Medal.None, flow.EarnedMedal);

                flow.Restart(2);
                flow.RaceEnded(Finish(100f));
                Assert.IsTrue(flow.NewBest);
                Assert.AreEqual(Medal.Gold, flow.EarnedMedal);
                Assert.AreEqual(100f, store.BestTime("skypark"));
                Assert.AreEqual(Medal.Gold, store.BestMedal("skypark"));

                flow.Restart(3);
                Assert.IsFalse(flow.NewBest);
                flow.RaceEnded(Finish(125f));
                Assert.IsFalse(flow.NewBest);
                Assert.AreEqual(Medal.Bronze, flow.EarnedMedal);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void BotLoadout_IsValid_AndHoldsTheLongTricks()
        {
            var tricks = TrickCatalog.Default;
            var loadout = new List<int>(GameFlow.BotLoadout).ToArray();
            Assert.IsTrue(tricks.ValidateLoadout(loadout));
            CollectionAssert.AreEqual(new[] { 1, 4, 6, 7 }, loadout);
            // The two longest tricks of the catalog are among them.
            var longest = tricks.All.Select((t, i) => (t.BigSeconds, i)).OrderByDescending(p => p.BigSeconds)
                .Take(2).Select(p => p.i);
            CollectionAssert.IsSubsetOf(longest, loadout);
        }

        /// <summary>
        /// On every 25° jump, at the speeds a bot takes it, the longest trick that lands leaves
        /// a longer one that doesn't, so a bot's trick error can crash it there.
        /// </summary>
        [Test]
        public void BotLoadout_OneStepTooLong_CrashesOnThe25DegreeJumps()
        {
            var tuning = new TuningSet();
            var tolerance = StatModel.Derive(default(RiderStats), Boards.Allround, tuning).LandingTolerance;
            var options = GameFlow.BotLoadout
                .SelectMany(i => new[] { TrickCatalog.Default[i].SmallSeconds, TrickCatalog.Default[i].BigSeconds })
                .OrderBy(x => x).ToArray();

            foreach (var track in TrackLibrary.All.Where(t => t.Rules == RidingRules.Classic))
            foreach (var ramp in track.Ramps.Where(r => MathF.Abs(r.LaunchAngleDeg - 25f) < 0.01f))
            for (var speed = 24f; speed <= 28f; speed += 1f)
            {
                var lands = RampMath.Airtime(speed, ramp, tuning.Gravity) + tolerance;
                var fits = options.Count(x => x <= lands);
                Assert.Less(fits, options.Length, $"{track.Id} at {speed} m/s: every trick lands");
                Assert.Greater(fits, 0, $"{track.Id} at {speed} m/s: no trick lands");
            }
        }

        [Test]
        public void EqualsDefaults_FalseWhenAnyFieldDiffers()
        {
            Assert.IsTrue(new TuningSet().EqualsDefaults());
            var fields = typeof(TuningSet).GetFields();
            Assert.That(fields, Is.Not.Empty);
            foreach (var field in fields)
            {
                var tuned = new TuningSet();
                var value = field.GetValue(tuned);
                field.SetValue(tuned, value is bool on ? !on : (object)((float)value + 0.5f));
                Assert.IsFalse(tuned.EqualsDefaults(), field.Name);
            }
        }

        [Test]
        public void RaceEnded_TunedPhysics_SavesNoMedal_StatsAloneStillDo()
        {
            var directory = Path.Combine(Path.GetTempPath(), "glidezero-flow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var store = new MedalStore(Path.Combine(directory, "medals.json"));
                var flow = Chosen(RaceMode.TimeAttack, flow: new GameFlow(store));
                flow.Tuning.BaseMaxSpeed += 10f;
                flow.Start(1);
                // Judged by the physics the race was built with, not the panel's by the finish.
                flow.Tuning = new TuningSet();
                flow.RaceEnded(Finish(100f));
                Assert.IsTrue(flow.MedalNotSaved);
                Assert.IsFalse(flow.NewBest);
                Assert.IsNull(store.BestTime("skypark"));
                Assert.AreEqual(Medal.None, store.BestMedal("skypark"));

                flow.PlayerStats = RiderStats.Full;
                flow.Restart(2);
                flow.Tuning.Gravity += 1f;
                flow.RaceEnded(Finish(100f));
                Assert.IsFalse(flow.MedalNotSaved);
                Assert.IsTrue(flow.NewBest);
                Assert.AreEqual(100f, store.BestTime("skypark"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
