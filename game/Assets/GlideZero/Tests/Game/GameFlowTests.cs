using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Boot;
using GlideZero.Game.Equipment;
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
            Showcase.Dress(set, character, colours);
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
            var looks = StreetLooks.Rivals(RiderLook.Whole(1, 1), 4, 1, 5);
            for (var i = 1; i < 6; i++)
            {
                var rival = config.Riders[i];
                Assert.IsTrue(rival.IsBot);
                Assert.AreEqual($"Rival {i}", rival.Name);
                Assert.AreEqual(BotDifficulty.Hard, rival.Difficulty);
                Assert.AreSame(Boards.Allround, rival.Board);
                Assert.AreEqual(looks[i - 1], rival.Look);
            }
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
            Assert.IsFalse(flow.NotCounted);

            flow.Tuning.DriftSpeedLoss += 0.1f;
            flow.Restart(2);
            Assert.IsTrue(flow.NotCounted);

            flow.BackToMenu();
            Chosen(RaceMode.TimeAttack, flow: flow).Start(1);
            Assert.IsTrue(flow.NotCounted, "the classic numbers are still changed");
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

        const float OnePiece = 5f / 45f;

        static float Points(RiderStats stats) => 45f * (stats.TopSpeed + stats.Acceleration + stats.Cornering + stats.Balance);

        /// <summary>One top of Taro's over Kei's trousers and shoes.</summary>
        static GameFlow InAVest()
        {
            var locker = new Locker(null, PieceCatalog.Default);
            locker.EarnRace(400);
            var vest = PieceCatalog.Default.Find("switchback-top");
            locker.TryBuy(vest);
            var set = EquippedSet.Load(null, locker);
            set.Wear(vest, 0);
            return new GameFlow(null, set);
        }

        [Test]
        public void ClothesCount_InStreetRacesAgainstRivals_AndNowhereElse()
        {
            var worn = new RiderStats { Cornering = OnePiece, Acceleration = 2f * OnePiece };
            foreach (var track in TrackLibrary.All)
                foreach (var mode in new[] { RaceMode.Solo, RaceMode.TimeAttack })
                {
                    var flow = InAVest();
                    flow.Choose(track, mode, BotDifficulty.Normal);
                    var counts = track.Rules == RidingRules.Street && mode == RaceMode.Solo;
                    Assert.AreEqual(counts ? worn : default, flow.StatsWorn, $"{track.Id} {mode}: what the menu shows");
                    var riders = flow.Start(1).Riders;
                    Assert.AreEqual(counts ? worn : default, riders[0].Stats, $"{track.Id} {mode}");
                    foreach (var rival in riders.Skip(1))
                        Assert.AreEqual(counts ? 15f : 0f, Points(rival.Stats), 1e-3f, $"{track.Id} {rival.Name}");
                }
        }

        [Test]
        public void ARivalsStats_AreThoseOfTheirClothes()
        {
            var sets = PieceCatalog.Default.Sets;
            for (var seed = 1u; seed <= 20u; seed++)
            {
                var flow = OnTheStreet(new GameFlow());
                foreach (var rival in flow.Start(seed).Riders.Skip(1))
                {
                    Piece Of(Worn worn, Slot slot) => sets.Single(set => set.Outfit == flow.Equipped.Heads[worn.Outfit]).Pieces[(int)slot];
                    Assert.AreEqual(PieceCatalog.Default.StatsOf(new[]
                        { Of(rival.Look.Top, Slot.Top), Of(rival.Look.Legs, Slot.Legs), Of(rival.Look.Shoes, Slot.Shoes) }), rival.Stats);
                }
            }
        }

        [Test]
        public void TestStats_ReplaceWhatIsWorn_FromTheNextRace()
        {
            var flow = Chosen(RaceMode.TimeAttack);
            var first = flow.Start(1);
            var gravity = first.Tuning.Gravity;

            flow.TestStats = RiderStats.Full;
            flow.Tuning.Gravity = gravity + 5f;

            Assert.AreEqual(default(RiderStats), first.Riders[0].Stats);
            Assert.AreEqual(gravity, first.Tuning.Gravity);

            var second = flow.Restart(2);
            Assert.AreEqual(RiderStats.Full, second.Riders[0].Stats);
            Assert.AreEqual(gravity + 5f, second.Tuning.Gravity);
            Assert.AreNotSame(flow.Tuning, second.Tuning);

            var street = OnTheStreet(InAVest());
            street.TestStats = default(RiderStats);
            Assert.AreEqual(default(RiderStats), street.Start(1).Riders[0].Stats, "none at all is a test too");
        }

        [Test]
        public void BotsUseMyStats_CopiesThePlayersStatsToThem()
        {
            var flow = Chosen();
            flow.TestStats = RiderStats.Full;
            flow.BotsUseMyStats = true;
            Assert.IsTrue(flow.Start(1).Riders.All(r => r.Stats.Equals(RiderStats.Full)));
        }

        /// <summary>A race of six that the player ends in the given place.</summary>
        static RaceResult Placed(int place, bool dnf = false) => new RaceResult(Enumerable.Range(1, 6)
            .Select(at => new RiderResult(at == place ? 0 : at < place ? at : at - 1, dnf && at == place, 60f + at, 100f)).ToArray());

        [Test]
        public void AFinishedRace_PaysOnce_OnEveryTrack()
        {
            foreach (var track in TrackLibrary.All)
            {
                var flow = new GameFlow();
                flow.Choose(track, RaceMode.Solo, BotDifficulty.Hard);
                Assert.AreEqual((0, 0), flow.CoinsEarned);
                flow.Start(1);
                flow.RaceEnded(Placed(3));
                Assert.AreEqual((100, 0), flow.CoinsEarned, track.Id);
                Assert.AreEqual((100, 1), (flow.Locker.Coins, flow.Locker.RacesFinished));
                Assert.AreEqual(3, flow.Place);
                Assert.Throws<InvalidOperationException>(() => flow.RaceEnded(Placed(1)));
                Assert.AreEqual(100, flow.Locker.Coins);
                flow.Restart(2);
                Assert.AreEqual((0, 0), flow.CoinsEarned);
                flow.RaceEnded(Placed(6));
                Assert.AreEqual(150, flow.Locker.Coins);
            }
        }

        /// <summary>The place is sure once the player is over the line, so nobody has to wait for the last rival.</summary>
        [Test]
        public void TheFinishLine_Pays_WhateverThePlayerDoesNext()
        {
            foreach (var next in new Action<GameFlow>[]
            {
                flow => flow.RaceEnded(Placed(2)), flow => flow.BackToMenu(), flow => flow.Restart(2), flow => { }, flow => flow.PlayerFinished(2),
            })
            {
                var flow = Chosen();
                flow.Start(1);
                flow.PlayerFinished(2);
                Assert.AreEqual((90, 1), (flow.Locker.Coins, flow.Locker.RacesFinished));
                next(flow);
                Assert.AreEqual((90, 1), (flow.Locker.Coins, flow.Locker.RacesFinished));
                if (flow.Current != GameScreen.Results) continue;
                Assert.AreEqual((2, (90, 0)), (flow.Place, flow.CoinsEarned));
                flow.Restart(3);
                flow.PlayerFinished(6);
                Assert.AreEqual(140, flow.Locker.Coins, "the next race pays again");
            }
        }

        [Test]
        public void TheFinishLine_PaysNothing_WithTestStatsOrAgainstTheClock()
        {
            var flow = Chosen();
            flow.BotsUseMyStats = true;
            flow.Start(1);
            flow.PlayerFinished(1);
            Assert.AreEqual(0, flow.Locker.RacesFinished);
            flow = Chosen(RaceMode.TimeAttack);
            flow.Start(1);
            flow.PlayerFinished(1);
            Assert.AreEqual((0, 0), (flow.Locker.Coins, flow.Locker.RacesFinished));
            flow.RaceEnded(Finish(TrackLibrary.SkyPark().MedalSeconds[2]));
            Assert.AreEqual(50, flow.Locker.Coins, "its medal is paid at the end");
        }

        [Test]
        public void ARaceThatDoesntCount_PaysNothing()
        {
            var flow = Chosen();
            flow.Start(1);
            flow.Restart(2);
            flow.TogglePause();
            flow.BackToMenu();
            flow.Start(3);
            flow.RaceEnded(Placed(6, dnf: true));
            Assert.AreEqual((0, 0), flow.CoinsEarned, "not finished");

            flow.Tuning.BaseMaxSpeed += 1f;
            flow.Restart(4);
            flow.ResetTuning();
            flow.RaceEnded(Placed(1));
            Assert.IsTrue(flow.NotCounted, "tuned");

            flow.TestStats = default(RiderStats);
            flow.Restart(5);
            flow.TestStats = null;
            flow.RaceEnded(Placed(1));
            Assert.IsTrue(flow.NotCounted, "test stats");

            flow.BotsUseMyStats = true;
            flow.Restart(6);
            flow.RaceEnded(Placed(1));
            Assert.IsTrue(flow.NotCounted, "changed rivals");
            Assert.AreEqual((0, 0), (flow.Locker.Coins, flow.Locker.RacesFinished));
        }

        [Test]
        public void TimeAttack_PaysOnlyForNewMedals()
        {
            var gold = TrackLibrary.SkyPark().MedalSeconds[0];
            var bronze = TrackLibrary.SkyPark().MedalSeconds[2];
            var flow = Chosen(RaceMode.TimeAttack);
            flow.Start(1);
            flow.RaceEnded(Finish(bronze + 1f));
            Assert.AreEqual((0, 0), flow.CoinsEarned);
            flow.Restart(2);
            flow.RaceEnded(Finish(bronze));
            Assert.AreEqual((0, 50), flow.CoinsEarned);
            flow.Restart(3);
            flow.RaceEnded(Finish(gold));
            Assert.AreEqual((0, 300), flow.CoinsEarned);
            flow.Restart(4);
            flow.RaceEnded(Finish(gold - 1f));
            Assert.AreEqual((0, 0), flow.CoinsEarned);
            Assert.AreEqual((350, 0), (flow.Locker.Coins, flow.Locker.RacesFinished));
        }

        [Test]
        public void MedalsWonBefore_ArePaidAtTheStart_Once()
        {
            var directory = Path.Combine(Path.GetTempPath(), "glidezero-flow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var store = new MedalStore(Path.Combine(directory, "medals.json"));
                store.Record(TrackLibrary.All[0].RecordId, 100f, Medal.Gold);
                store.Record(TrackLibrary.All[1].RecordId, 100f, Medal.Bronze);
                store.Record("a-track-that-is-gone", 100f, Medal.Gold);
                for (var start = 0; start < 2; start++)
                {
                    var locker = new Locker(Path.Combine(directory, "locker.json"), PieceCatalog.Default);
                    Assert.AreEqual(400, new GameFlow(store, EquippedSet.Load(null, locker)).Locker.Coins);
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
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
        public void RaceEnded_TunedPhysics_SavesNoMedal_AndNeitherDoTestStats()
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
                Assert.IsTrue(flow.NotCounted);
                Assert.IsFalse(flow.NewBest);
                Assert.IsNull(store.BestTime("skypark"));
                Assert.AreEqual(Medal.None, store.BestMedal("skypark"));

                flow.TestStats = RiderStats.Full;
                flow.Restart(2);
                flow.TestStats = null;
                flow.RaceEnded(Finish(100f));
                Assert.IsTrue(flow.NotCounted);
                Assert.IsNull(store.BestTime("skypark"));

                flow.Restart(3);
                flow.Tuning.Gravity += 1f;
                flow.RaceEnded(Finish(100f));
                Assert.IsFalse(flow.NotCounted);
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
