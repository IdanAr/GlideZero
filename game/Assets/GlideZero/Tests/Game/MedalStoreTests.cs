using System;
using System.IO;
using System.Text.RegularExpressions;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GlideZero.Game.Tests
{
    public class MedalStoreTests
    {
        string _directory;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "glidezero-medals-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "medals.json");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        [Test]
        public void Record_ThenReload_RoundTrips()
        {
            var store = new MedalStore(_path);
            Assert.IsTrue(store.Record("skypark", 120.5f, Medal.Silver));
            Assert.IsTrue(store.Record("neon", 140f, Medal.None));

            var reloaded = new MedalStore(_path);
            Assert.AreEqual(120.5f, reloaded.BestTime("skypark"));
            Assert.AreEqual(Medal.Silver, reloaded.BestMedal("skypark"));
            Assert.AreEqual(140f, reloaded.BestTime("neon"));
            Assert.AreEqual(Medal.None, reloaded.BestMedal("neon"));
        }

        [Test]
        public void Record_SlowerTime_IsNotNewBest_KeepsBest()
        {
            var store = new MedalStore(_path);
            store.Record("skypark", 115f, Medal.Silver);
            Assert.IsFalse(store.Record("skypark", 130f, Medal.Bronze));

            var reloaded = new MedalStore(_path);
            Assert.AreEqual(115f, reloaded.BestTime("skypark"));
            Assert.AreEqual(Medal.Silver, reloaded.BestMedal("skypark"));
        }

        [Test]
        public void Record_BetterMedal_Replaces()
        {
            var store = new MedalStore(_path);
            store.Record("skypark", 130f, Medal.Bronze);
            Assert.IsTrue(store.Record("skypark", 110f, Medal.Gold));

            var reloaded = new MedalStore(_path);
            Assert.AreEqual(110f, reloaded.BestTime("skypark"));
            Assert.AreEqual(Medal.Gold, reloaded.BestMedal("skypark"));
        }

        /// <summary>Times of tracks that have changed or gone are kept, and count for nothing.</summary>
        [Test]
        public void OldRecords_StayOutOfTheWay()
        {
            var old = new MedalStore(_path);
            foreach (var id in new[] { "skypark", "neon", "alleys" }) old.Record(id, 60f, Medal.Gold);

            var store = new MedalStore(_path);
            Assert.AreEqual(60f, store.BestTime("skypark"));
            Assert.IsNull(store.BestTime(TrackLibrary.BackAlleys().RecordId));
            Assert.IsNull(store.BestTime("neon-city"));
            Assert.IsTrue(store.Record("alleys-2", 130f, Medal.Bronze), "a slower time is the first of the new lap");
            Assert.AreEqual(60f, new MedalStore(_path).BestTime("alleys"));
        }

        [Test]
        public void Load_MissingFile_IsEmpty()
        {
            var store = new MedalStore(_path);
            Assert.AreEqual(Medal.None, store.BestMedal("skypark"));
            Assert.IsNull(store.BestTime("skypark"));
            Assert.IsFalse(File.Exists(_path));
        }

        [TestCase("{not json")]
        [TestCase("")]
        public void Load_CorruptFile_IsEmpty_BacksUpAsCorrupt(string content)
        {
            File.WriteAllText(_path, content);
            LogAssert.Expect(LogType.Warning, new Regex("corrupt"));

            var store = new MedalStore(_path);

            Assert.AreEqual(Medal.None, store.BestMedal("skypark"));
            Assert.IsNull(store.BestTime("skypark"));
            Assert.IsFalse(File.Exists(_path));
            Assert.AreEqual(content, File.ReadAllText(_path + ".corrupt"));
        }

        [Test]
        public void Load_UnreadableFile_IsNeverOverwritten()
        {
            var good = new MedalStore(_path);
            good.Record("skypark", 115f, Medal.Gold);
            good.Record("neon", 125f, Medal.Silver);
            var before = File.ReadAllBytes(_path);

            MedalStore store;
            // Held open with no sharing, the file can't be read.
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Warning, new Regex("could not be read"));
                store = new MedalStore(_path);
            }

            // Released before the record, so only the store itself can keep the file safe.
            LogAssert.Expect(LogType.Warning, new Regex("not saved"));
            store.Record("skypark", 100f, Medal.Gold);
            store.Record("neon", 100f, Medal.Gold);

            CollectionAssert.AreEqual(before, File.ReadAllBytes(_path));
            Assert.IsFalse(File.Exists(_path + ".tmp"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Save_LeavesNoTempFile()
        {
            var store = new MedalStore(_path);
            store.Record("skypark", 130f, Medal.Bronze);
            // Again, over an existing file.
            store.Record("skypark", 120f, Medal.Silver);

            Assert.IsTrue(File.Exists(_path));
            Assert.IsFalse(File.Exists(_path + ".tmp"));
        }
    }
}
