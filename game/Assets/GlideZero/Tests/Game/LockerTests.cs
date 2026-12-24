using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GlideZero.Game.Tests
{
    public class LockerTests
    {
        static readonly PieceCatalog Pieces = PieceCatalog.Default;
        static readonly Piece Vest = Pieces.Find("switchback-top");
        static readonly Piece Shoes = Pieces.Find("counterweight-shoes");

        string _directory;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "glidezero-locker-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "locker.json");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        Locker Load() => new Locker(_path, Pieces);

        Locker Started(int coins = 0)
        {
            var locker = Load();
            locker.Start("kickstart");
            if (coins > 0) locker.EarnRace(coins);
            return locker;
        }

        static string[] Owned(Locker locker) => Pieces.All.Where(locker.Owns).Select(piece => piece.Id).ToArray();

        [Test]
        public void ItStartsEmpty_AndMakesNoFile()
        {
            var locker = Load();
            Assert.AreEqual((0, false, 0, 0L), (locker.Coins, locker.Started, locker.RacesFinished, locker.CoinsEver));
            Assert.IsNull(locker.FreeSet);
            Assert.IsEmpty(Owned(locker));
            Assert.IsFalse(File.Exists(_path));
        }

        [Test]
        public void Start_GivesOneSet_Once()
        {
            Assert.Throws<ArgumentException>(() => Load().Start("moonwalk"));
            Started();
            var locker = Load();
            Assert.IsTrue(locker.Started);
            Assert.AreEqual("kickstart", locker.FreeSet.Id);
            CollectionAssert.AreEqual(new[] { "kickstart-top", "kickstart-legs", "kickstart-shoes" }, Owned(locker));
            Assert.Throws<InvalidOperationException>(() => locker.Start("slipstream"));
            Assert.AreEqual(3, Owned(Load()).Length);
        }

        /// <summary>For tests and tools: nothing is kept, and there is something to wear.</summary>
        [Test]
        public void WithNoPath_ItIsStarted()
        {
            var locker = new Locker(null, Pieces);
            Assert.AreEqual("kickstart", locker.FreeSet.Id);
            locker.EarnRace(300);
            Assert.IsTrue(locker.TryBuy(Shoes));
        }

        [Test]
        public void Buying_TakesExactlyEnough()
        {
            var locker = Started(299);
            Assert.IsFalse(locker.TryBuy(Shoes));
            Assert.AreEqual(299, locker.Coins);
            locker.EarnRace(1);
            Assert.IsTrue(locker.TryBuy(Shoes));
            Assert.AreEqual(0, locker.Coins);
            Assert.IsTrue(locker.Owns(Shoes));
        }

        [Test]
        public void BuyingTwice_PaysOnce()
        {
            var locker = Started(1000);
            Assert.IsTrue(locker.TryBuy(Shoes));
            Assert.IsFalse(locker.TryBuy(Shoes));
            Assert.IsFalse(locker.TryBuy(Pieces.Find("kickstart-top")), "it was free, and is owned");
            Assert.AreEqual(700, locker.Coins);
            Assert.Throws<ArgumentNullException>(() => locker.TryBuy(null));
        }

        [Test]
        public void NothingIsSold_BeforeTheStart()
        {
            var locker = Load();
            locker.PayMedals("skypark", Medal.Gold);
            Assert.IsFalse(locker.TryBuy(Shoes));
            Assert.AreEqual(350, locker.Coins);
        }

        /// <summary>One save has both, so a crash never takes the coins without giving the piece.</summary>
        [Test]
        public void ThePaymentAndThePiece_AreKeptInOneSave()
        {
            var locker = Started(300);
            var told = 0;
            locker.Changed += () =>
            {
                told++;
                var kept = Load();
                Assert.AreEqual((0, true), (kept.Coins, kept.Owns(Shoes)));
            };
            locker.TryBuy(Shoes);
            Assert.AreEqual(1, told);
        }

        [Test]
        public void WhatWasEverEarned_IsCounted()
        {
            var locker = Started(500);
            locker.TryBuy(Vest);
            locker.EarnRace(40);
            locker.PayMedals("alleys", Medal.Bronze);
            var kept = Load();
            Assert.AreEqual((190, 2, 590L), (kept.Coins, kept.RacesFinished, kept.CoinsEver));
            Assert.Throws<ArgumentOutOfRangeException>(() => locker.EarnRace(-1));
        }

        [Test]
        public void Coins_StopAtTheMost()
        {
            var locker = Started(Locker.MostCoins - 10);
            locker.EarnRace(100);
            Assert.AreEqual(999999, locker.Coins);
            locker.EarnRace(int.MaxValue);
            Assert.AreEqual(999999, Load().Coins);
        }

        [Test]
        public void AMedal_PaysOnce_ForEachTrack()
        {
            var locker = Started();
            Assert.AreEqual(0, locker.PayMedals("alleys", Medal.None));
            Assert.AreEqual(50, locker.PayMedals("alleys", Medal.Bronze));
            Assert.AreEqual(300, locker.PayMedals("alleys", Medal.Gold));
            Assert.AreEqual(0, locker.PayMedals("alleys", Medal.Gold));
            Assert.AreEqual(0, Load().PayMedals("alleys", Medal.Silver));
            Assert.AreEqual(150, Load().PayMedals("neon-city", Medal.Silver));
            Assert.AreEqual(500, Load().Coins);
        }

        /// <summary>From a later version, or changed by hand: the game still starts.</summary>
        [Test]
        public void MedalsThatCantBe_AreTheNearestThatCan()
        {
            var locker = Started();
            Assert.AreEqual(350, locker.PayMedals("alleys", (Medal)4));
            Assert.AreEqual(0, locker.PayMedals("alleys", Medal.Gold));
            Assert.AreEqual(0, locker.PayMedals("alleys", (Medal)9));
            Assert.AreEqual(0, locker.PayMedals("neon-city", (Medal)(-3)));
            File.WriteAllText(_path, Regex.Replace(File.ReadAllText(_path), "\"medal\": \\d+", "\"medal\": -2"));
            Assert.AreEqual(50, Load().PayMedals("alleys", Medal.Bronze));
        }

        [TestCase("")]
        [TestCase("{not json")]
        [TestCase("{\"coins\": 500, \"own")]
        public void DamagedFile_StartsAgain_AndIsKeptAside(string content)
        {
            File.WriteAllText(_path, content);
            LogAssert.Expect(LogType.Warning, new Regex("corrupt"));
            var locker = Load();
            Assert.AreEqual((0, false), (locker.Coins, locker.Started));
            Assert.AreEqual(content, File.ReadAllText(_path + ".corrupt"));
            Assert.AreEqual(FileTrouble.Damaged, locker.Trouble);
            Assert.AreEqual(FileTrouble.None, Load().Trouble, "told once");
        }

        [Test]
        public void UnreadableFile_IsNeverOverwritten()
        {
            Started(400);
            var before = File.ReadAllBytes(_path);
            Locker locker;
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Warning, new Regex("could not be read"));
                locker = Load();
            }
            Assert.AreEqual(FileTrouble.Unreadable, locker.Trouble);
            LogAssert.Expect(LogType.Warning, new Regex("not saved"));
            locker.Start("slipstream");
            Assert.IsTrue(locker.Started, "it counts until the game closes");
            CollectionAssert.AreEqual(before, File.ReadAllBytes(_path));
        }

        [TestCase(-5, 0)]
        [TestCase(5000000, 999999)]
        public void CoinsThatCantBe_AreTheNearestThatCan_AndNothingElseIsLost(int coins, int has)
        {
            Started(300);
            File.WriteAllText(_path, Regex.Replace(File.ReadAllText(_path), "\"coins\": \\d+", $"\"coins\": {coins}"));
            var locker = Load();
            Assert.AreEqual((has, true, 3), (locker.Coins, locker.Started, Owned(locker).Length));
        }

        [Test]
        public void HalfAFile_KeepsWhatItSays()
        {
            File.WriteAllText(_path, "{\"coins\": 70, \"owned\": [\"counterweight-shoes\", \"counterweight-shoes\"]}");
            var locker = Load();
            Assert.AreEqual((70, false), (locker.Coins, locker.Started));
            CollectionAssert.AreEqual(new[] { "counterweight-shoes" }, Owned(locker));
            locker.Start("kickstart");
            Assert.AreEqual(4, Owned(Load()).Length);
        }

        /// <summary>From a newer version of the game: it comes back when that version does.</summary>
        [Test]
        public void AnUnknownPiece_IsKept_ButNotShown()
        {
            Started(300);
            File.WriteAllText(_path, File.ReadAllText(_path).Replace("\"kickstart-legs\"", "\"kickstart-legs\", \"moonwalk-top\""));
            var locker = Load();
            Assert.AreEqual(3, Owned(locker).Length);
            locker.TryBuy(Shoes);
            StringAssert.Contains("moonwalk-top", File.ReadAllText(_path));
        }

        [Test]
        public void Changed_IsRaisedOnlyByAChange()
        {
            var locker = Load();
            var times = 0;
            locker.Changed += () => times++;
            locker.TryBuy(Shoes);
            locker.PayMedals("alleys", Medal.None);
            Assert.AreEqual(0, times);
            locker.Start("kickstart");
            locker.EarnRace(300);
            locker.PayMedals("alleys", Medal.Bronze);
            locker.TryBuy(Shoes);
            Assert.AreEqual(4, times);
        }
    }
}
