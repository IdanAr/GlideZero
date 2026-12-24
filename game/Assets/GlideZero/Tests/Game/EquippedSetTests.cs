using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GlideZero.Game.Tests
{
    public class EquippedSetTests
    {
        static readonly string[] Characters = { "outfit-street-orange", "outfit-street-blue", "outfit-street-green" };

        string _directory;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "glidezero-equipped-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "equipped.json");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        EquippedSet Load() => new EquippedSet(_path, Characters, TrickCatalog.Default);

        static void AssertStartingSet(EquippedSet set)
        {
            Assert.AreEqual("outfit-street-orange", set.Character);
            Assert.AreEqual(0, set.CharacterIndex);
            Assert.AreEqual(0, set.Colours);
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
            CollectionAssert.AreEqual(ArtLibrary.Load().StreetOutfits.Select(outfit => outfit.Id), set.Characters);
        }

        [Test]
        public void EveryChoice_IsKeptAtOnce()
        {
            var set = Load();
            set.Wear("outfit-street-blue", 1);
            Assert.AreEqual(("outfit-street-blue", 1), (Load().Character, Load().Colours));
            set.Ride(Boards.Carver);
            Assert.AreSame(Boards.Carver, Load().Board);
            set.ToggleTrick(1);
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, Load().Tricks);
            Assert.IsFalse(Load().Ready, "three tricks");
            set.ToggleTrick(7);
            CollectionAssert.AreEqual(new[] { 0, 2, 4, 7 }, Load().Tricks);
            Assert.IsTrue(Load().Ready);
            Assert.AreEqual(1, Load().CharacterIndex);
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
            set.Wear("outfit-street-orange", 0);
            set.Ride(Boards.Allround);
            set.ToggleTrick(7);
            Assert.AreEqual(0, times);
            Assert.IsFalse(File.Exists(_path));
            set.Wear("outfit-street-orange", 1);
            set.Ride(Boards.Rocket);
            set.ToggleTrick(0);
            Assert.AreEqual(3, times);
        }

        [Test]
        public void AskingForWhatThereIsNot_IsAnError()
        {
            var set = Load();
            Assert.Throws<ArgumentException>(() => set.Wear("outfit-street-gone", 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => set.Wear("outfit-street-blue", 2));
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

        /// <summary>Each thing that is gone falls back alone; what is still good stays.</summary>
        [TestCase("outfit-street-gone", 1, "rocket", "outfit-street-orange", "rocket")]
        [TestCase("outfit-street-blue", 1, "hoverboat", "outfit-street-blue", "allround")]
        public void WhatIsGone_FallsBackAlone(string character, int colours, string board, string wears, string rides)
        {
            File.WriteAllText(_path, $"{{\"character\":\"{character}\",\"colours\":{colours},\"board\":\"{board}\","
                + "\"tricks\":[\"grab\",\"moonwalk\",\"superman\",\"spin\"],\"shoes\":\"red\"}");
            var set = Load();
            Assert.AreEqual(wears, set.Character);
            Assert.AreEqual(wears == character ? colours : 0, set.Colours, "colours belong to the character");
            Assert.AreEqual(rides, set.Board.Id);
            // The kickflip is the first of the starting tricks that isn't there already.
            CollectionAssert.AreEqual(new[] { 0, 2, 5, 1 }, set.Tricks);
            Assert.IsTrue(set.Ready);
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void ColoursThatAreGone_AreTheFirst(int colours)
        {
            File.WriteAllText(_path, $"{{\"character\":\"outfit-street-blue\",\"colours\":{colours}}}");
            var set = Load();
            Assert.AreEqual(("outfit-street-blue", 0), (set.Character, set.Colours));
            Assert.AreSame(Boards.Allround, set.Board);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 4 }, set.Tricks, "none in the file: the starting ones");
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
            var set = EquippedSet.Load(null);
            foreach (var character in set.Characters)
            foreach (var colours in new[] { 0, 1 })
            foreach (var board in Boards.All)
            {
                set.Wear(character, colours);
                set.Ride(board);
                var flow = new GameFlow(null, set);
                flow.ChooseRace(TrackLibrary.NeonCity(), RaceMode.Solo, BotDifficulty.Normal);
                var riders = flow.ConfirmLoadout(1).Riders;
                Assert.AreEqual(character, ArtLibrary.Load().Outfit(riders[0].Outfit, RidingRules.Street).Id);
                Assert.AreEqual(colours, riders[0].Colours);
                Assert.AreSame(board, riders[0].Board);
                CollectionAssert.AreEqual(set.Tricks, riders[0].Loadout);
                foreach (var rival in riders.Skip(1))
                    Assert.AreNotEqual((riders[0].Outfit, riders[0].Colours), (rival.Outfit, rival.Colours));
            }
        }
    }
}
