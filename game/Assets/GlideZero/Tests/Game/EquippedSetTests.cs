using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GlideZero.Game.Tests
{
    public class EquippedSetTests
    {
        static readonly string[] Heads =
            { "outfit-street-orange", "outfit-street-blue", "outfit-street-green", "outfit-street-white" };
        static readonly PieceCatalog Pieces = PieceCatalog.Default;
        static readonly Slot[] Slots = { Slot.Top, Slot.Legs, Slot.Shoes };

        string _directory;
        string _path;
        Locker _locker;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "glidezero-equipped-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "equipped.json");
            _locker = Rich();
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        /// <summary>Started with Kickstart, and with everything bought but the Switchback set.</summary>
        static Locker Rich()
        {
            var locker = new Locker(null, Pieces);
            locker.EarnRace(2000);
            foreach (var set in new[] { "slipstream", "counterweight" })
                foreach (var piece in Pieces.Set(set).Pieces) Assert.IsTrue(locker.TryBuy(piece));
            return locker;
        }

        Locker NotStarted() => new Locker(Path.Combine(_directory, "locker.json"), Pieces);

        EquippedSet Load(Locker locker = null) =>
            new EquippedSet(_path, Heads, Pieces, locker ?? _locker, TrickCatalog.Default);

        static string[] Worn(EquippedSet set) => Slots.Select(slot => set.Piece(slot).Id).ToArray();
        static int[] Colours(EquippedSet set) => Slots.Select(set.Colours).ToArray();
        static string[] Whole(string set) => new[] { set + "-top", set + "-legs", set + "-shoes" };

        static void AssertStartingSet(EquippedSet set)
        {
            Assert.AreEqual("outfit-street-orange", set.Head);
            CollectionAssert.AreEqual(Whole("kickstart"), Worn(set));
            Assert.AreEqual(RiderLook.Whole(0), set.Look);
            Assert.AreSame(Boards.Allround, set.Board);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 4 }, set.Tricks);
            Assert.IsTrue(set.Ready);
        }

        [Test]
        public void MissingFile_IsTheStartingSet_AndMakesNoFile()
        {
            AssertStartingSet(Load());
            Assert.IsFalse(File.Exists(_path));
        }

        [Test]
        public void TheGamesOwnSet_HasEveryRiderOfTheLibrary()
        {
            var set = EquippedSet.Load(null);
            AssertStartingSet(set);
            CollectionAssert.AreEqual(ArtLibrary.Load().StreetOutfits.Select(outfit => outfit.Id), set.Heads);
        }

        [Test]
        public void EveryChoice_IsKeptAtOnce()
        {
            var set = Load();
            set.WearHead("outfit-street-blue");
            Assert.AreEqual("outfit-street-blue", Load().Head);
            set.Wear(Pieces.Find("counterweight-legs"), 1);
            CollectionAssert.AreEqual(new[] { "kickstart-top", "counterweight-legs", "kickstart-shoes" }, Worn(Load()));
            CollectionAssert.AreEqual(new[] { 0, 1, 0 }, Colours(Load()));
            set.Ride(Boards.Carver);
            Assert.AreSame(Boards.Carver, Load().Board);
            set.ToggleTrick(1);
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, Load().Tricks);
            Assert.IsFalse(Load().Ready, "three tricks");
            set.ToggleTrick(7);
            CollectionAssert.AreEqual(new[] { 0, 2, 4, 7 }, Load().Tricks);
            Assert.IsTrue(Load().Ready);
            Assert.IsFalse(File.Exists(_path + ".tmp"));
        }

        [Test]
        public void NoTricksAtAll_IsAlsoKept()
        {
            var set = Load();
            foreach (var trick in new[] { 0, 1, 2, 4 }) set.ToggleTrick(trick);
            Assert.IsEmpty(Load().Tricks);
            Assert.IsFalse(Load().Ready);
        }

        [Test]
        public void FifthTrick_IsIgnored()
        {
            var set = Load();
            set.ToggleTrick(7);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 4 }, set.Tricks);
            Assert.Throws<ArgumentOutOfRangeException>(() => set.ToggleTrick(8));
        }

        [Test]
        public void Changed_IsRaisedOnlyByAChange()
        {
            var set = Load();
            var times = 0;
            set.Changed += () => times++;
            set.WearHead("outfit-street-orange");
            set.Wear(Pieces.Find("kickstart-top"), 0);
            set.Ride(Boards.Allround);
            set.ToggleTrick(7);
            Assert.AreEqual(0, times);
            Assert.IsFalse(File.Exists(_path));
            set.WearHead("outfit-street-white");
            set.Wear(Pieces.Find("kickstart-top"), 1);
            set.Ride(Boards.Rocket);
            set.ToggleTrick(0);
            Assert.AreEqual(4, times);
        }

        [Test]
        public void AskingForWhatThereIsNot_IsAnError()
        {
            var set = Load();
            Assert.Throws<ArgumentException>(() => set.WearHead("outfit-street-gone"));
            Assert.Throws<ArgumentNullException>(() => set.Wear(null, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => set.Wear(Pieces.Find("kickstart-top"), 2));
            Assert.Throws<InvalidOperationException>(() => set.Wear(Pieces.Find("switchback-top"), 0), "not bought");
            Assert.Throws<ArgumentNullException>(() => set.Ride(null));
            AssertStartingSet(set);
        }

        [TestCase("")]
        [TestCase("{not json")]
        [TestCase("{\"character\": \"outfit-street-blue\", \"colou")]
        public void DamagedFile_IsTheStartingSet_AndIsKeptAside(string content)
        {
            File.WriteAllText(_path, content);
            LogAssert.Expect(LogType.Warning, new Regex("corrupt"));
            AssertStartingSet(Load());
            Assert.AreEqual(content, File.ReadAllText(_path + ".corrupt"));
        }

        [Test]
        public void UnreadableFile_IsTheStartingSet_AndIsNeverOverwritten()
        {
            Load().Ride(Boards.Rocket);
            var before = File.ReadAllBytes(_path);
            EquippedSet set;
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Warning, new Regex("could not be read"));
                set = Load();
            }
            AssertStartingSet(set);
            LogAssert.Expect(LogType.Warning, new Regex("not saved"));
            set.Ride(Boards.Carver);
            Assert.AreSame(Boards.Carver, set.Board, "it still counts until the game closes");
            CollectionAssert.AreEqual(before, File.ReadAllBytes(_path));
        }

        /// <summary>Head, colours and board of the one rider the player had, as before there were pieces.</summary>
        [TestCase("outfit-street-green", 1, "switchback")]
        [TestCase("outfit-street-blue", 0, "slipstream")]
        public void AnOldFile_IsTheSameRider_BeforeAndAfterTheStart(string rider, int colours, string itsSet)
        {
            File.WriteAllText(_path, $"{{\"character\":\"{rider}\",\"colours\":{colours},\"board\":\"rocket\","
                + "\"tricks\":[\"grab\",\"superman\",\"spin\"]}");
            var locker = NotStarted();
            var set = Load(locker);
            void Same(EquippedSet now)
            {
                Assert.AreEqual(rider, now.Head);
                CollectionAssert.AreEqual(Whole(itsSet), Worn(now));
                Assert.AreEqual(RiderLook.Whole(Array.IndexOf(Heads, rider), colours), now.Look);
                Assert.AreSame(Boards.Rocket, now.Board);
                CollectionAssert.AreEqual(new[] { 0, 5, 1 }, now.Tricks);
                Assert.IsFalse(now.Ready);
            }
            Same(set);
            locker.Start(itsSet);
            Same(set);
            Same(Load(locker));
        }

        /// <summary>A file of one part or another that is gone, with everything else as it was.</summary>
        [TestCase("outfit-street-gone", "slipstream-top", 1, "rocket", "outfit-street-orange", "slipstream-top", 1, "rocket")]
        [TestCase("outfit-street-blue", "moonwalk-top", 1, "rocket", "outfit-street-blue", "kickstart-top", 0, "rocket")]
        [TestCase("outfit-street-blue", "switchback-top", 1, "rocket", "outfit-street-blue", "kickstart-top", 0, "rocket")]
        [TestCase("outfit-street-blue", "slipstream-legs", 1, "rocket", "outfit-street-blue", "kickstart-top", 0, "rocket")]
        [TestCase("outfit-street-blue", "slipstream-top", 2, "rocket", "outfit-street-blue", "slipstream-top", 0, "rocket")]
        [TestCase("outfit-street-blue", "slipstream-top", -1, "hoverboat", "outfit-street-blue", "slipstream-top", 0, "allround")]
        public void WhatIsGone_FallsBackAlone(string head, string top, int colours, string board,
            string has, string wears, int inColours, string rides)
        {
            File.WriteAllText(_path, $"{{\"head\":\"{head}\",\"top\":{{\"id\":\"{top}\",\"colours\":{colours}}},"
                + "\"legs\":{\"id\":\"counterweight-legs\",\"colours\":1},\"shoes\":{\"id\":\"slipstream-shoes\",\"colours\":0},"
                + $"\"board\":\"{board}\",\"tricks\":[\"grab\",\"moonwalk\",\"superman\",\"spin\"],\"hat\":\"red\"}}");
            var set = Load();
            Assert.AreEqual(has, set.Head);
            CollectionAssert.AreEqual(new[] { wears, "counterweight-legs", "slipstream-shoes" }, Worn(set));
            CollectionAssert.AreEqual(new[] { inColours, 1, 0 }, Colours(set));
            Assert.AreEqual(rides, set.Board.Id);
            // The kickflip is the first of the starting tricks that isn't there already.
            CollectionAssert.AreEqual(new[] { 0, 2, 5, 1 }, set.Tricks);
            Assert.IsTrue(set.Ready);
        }

        /// <summary>The locker's file is gone, but not this one: it is asked again what is free.</summary>
        [Test]
        public void WithoutTheLocker_TheHeadsOwnSetIsWorn()
        {
            var set = Load();
            set.WearHead("outfit-street-white");
            set.Wear(Pieces.Find("slipstream-top"), 1);
            CollectionAssert.AreEqual(Whole("counterweight"), Worn(Load(NotStarted())));
        }

        [Test]
        public void TheFreeSet_IsWornAsSoonAsItIsChosen_AndKept()
        {
            var locker = NotStarted();
            var set = Load(locker);
            Assert.Throws<InvalidOperationException>(() => set.Wear(Pieces.Find("slipstream-top"), 0), "nothing is owned");
            set.WearHead("outfit-street-green");
            CollectionAssert.AreEqual(Whole("switchback"), Worn(set));
            var told = 0;
            set.Changed += () => told++;
            locker.Start("slipstream");
            Assert.AreEqual(1, told);
            CollectionAssert.AreEqual(Whole("slipstream"), Worn(set));
            CollectionAssert.AreEqual(Whole("slipstream"), Worn(Load(locker)));
            Assert.AreEqual("outfit-street-green", Load(locker).Head);
        }

        [Test]
        public void ABoughtPiece_IsWornOnlyWhenChosen()
        {
            var set = Load();
            _locker.EarnRace(400);
            _locker.TryBuy(Pieces.Find("switchback-top"));
            CollectionAssert.AreEqual(Whole("kickstart"), Worn(set));
            set.Wear(Pieces.Find("switchback-top"), 1);
            Assert.AreEqual(new RiderLook(0, new Worn(2, 1), new Worn(0, 0), new Worn(0, 0)), set.Look);
            Assert.AreEqual(Pieces.StatsOf(Slots.Select(set.Piece)), set.Stats);
            Assert.AreEqual(5f / 45f, set.Stats.Cornering);
        }

        [Test]
        public void TricksTwiceOrTooMany_AreDropped()
        {
            File.WriteAllText(_path, "{\"tricks\":[\"spin\",\"spin\",\"grab\",\"superman\",\"kickflip\",\"backflip\"]}");
            CollectionAssert.AreEqual(new[] { 1, 0, 5, 2 }, Load().Tricks);
        }

        /// <summary>The menu shows the set, and the race is made from it: they can't disagree.</summary>
        [Test]
        public void TheRace_HasWhatIsEquipped_AfterEveryChoice()
        {
            var locker = new Locker(null, Pieces);
            locker.EarnRace(3000);
            foreach (var piece in Pieces.All.Where(piece => !locker.Owns(piece))) locker.TryBuy(piece);
            var set = EquippedSet.Load(null, locker);
            for (var i = 0; i < 24; i++)
            {
                set.WearHead(set.Heads[i % 4]);
                foreach (var slot in Slots)
                    set.Wear(Pieces.Sets[(i + (int)slot * (1 + i / 4)) % 4].Pieces[(int)slot], (i + (int)slot) % 2);
                set.Ride(Boards.All[i % Boards.All.Count]);
                var flow = new GameFlow(null, set);
                flow.Choose(TrackLibrary.NeonCity(), RaceMode.Solo, BotDifficulty.Normal);
                var riders = flow.Start(1).Riders;
                Assert.AreEqual(set.Look, riders[0].Look);
                Assert.AreEqual(set.Head, ArtLibrary.Load().Outfit(riders[0].Look.Head, RidingRules.Street).Id);
                Assert.AreSame(set.Board, riders[0].Board);
                CollectionAssert.AreEqual(set.Tricks, riders[0].Loadout);
                foreach (var rival in riders.Skip(1)) Assert.AreNotEqual(riders[0].Look, rival.Look);
            }
        }
    }
}
