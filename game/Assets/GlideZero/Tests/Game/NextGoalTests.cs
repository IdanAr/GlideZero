using System;
using System.IO;
using System.Linq;
using GlideZero.Game.Persistence;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    /// <summary>The medal the home screen names as the next one to ride for.</summary>
    public class NextGoalTests
    {
        static readonly TrackDefinition[] Tracks = TrackLibrary.All.ToArray();
        string _path;
        MedalStore _medals;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), $"glidezero-goal-{Guid.NewGuid():N}.json");
            _medals = new MedalStore(_path);
        }

        [TearDown]
        public void TearDown() => File.Delete(_path);

        void Ride(int track, float seconds) =>
            _medals.Record(Tracks[track].RecordId, seconds, MedalRules.Evaluate(seconds, Tracks[track].MedalSeconds));

        [Test]
        public void WithoutAnyTime_ItIsBronzeOnTheEasiestTrack()
        {
            var goal = NextGoal.For(Tracks.Reverse().ToArray(), _medals).Value;
            Assert.AreSame(Tracks[0], goal.track);
            Assert.AreEqual((Medal.Bronze, Tracks[0].MedalSeconds[2]), (goal.medal, goal.seconds));
            Assert.IsNull(goal.best);
        }

        [Test]
        public void TheNearestMedal_InPercent_NotInSeconds()
        {
            // 5% from bronze on the longest track, and fewer seconds but 6% from it on a shorter one.
            Ride(2, Tracks[2].MedalSeconds[2] * 1.05f);
            Ride(1, Tracks[1].MedalSeconds[2] * 1.06f);
            Assert.Less(Tracks[1].MedalSeconds[2] * 0.06f, Tracks[2].MedalSeconds[2] * 0.05f);
            var goal = NextGoal.For(Tracks, _medals).Value;
            Assert.AreSame(Tracks[2], goal.track);
            Assert.AreEqual(Medal.Bronze, goal.medal);
            Assert.AreEqual(Tracks[2].MedalSeconds[2] * 1.05f, goal.best);
        }

        [Test]
        public void AfterEachMedal_TheNextBetterOne()
        {
            var seconds = Tracks[1].MedalSeconds;
            foreach (var (time, medal, next) in new[]
            {
                (seconds[2], Medal.Silver, seconds[1]), (seconds[1], Medal.Gold, seconds[0])
            })
            {
                Ride(1, time);
                var goal = NextGoal.For(Tracks, _medals).Value;
                Assert.AreEqual((Tracks[1].Id, medal, next), (goal.track.Id, goal.medal, goal.seconds));
            }
        }

        [Test]
        public void GoldOnTheOnlyTrackRidden_SendsThePlayerToAnother()
        {
            Ride(0, Tracks[0].MedalSeconds[0] - 1f);
            var goal = NextGoal.For(Tracks, _medals).Value;
            Assert.AreSame(Tracks[1], goal.track);
            Assert.AreEqual(Medal.Bronze, goal.medal);
        }

        [Test]
        public void NoneIsLeft_WhenAllAreGold()
        {
            for (var i = 0; i < Tracks.Length; i++) Ride(i, Tracks[i].MedalSeconds[0]);
            Assert.IsNull(NextGoal.For(Tracks, _medals));
            Assert.AreEqual((9, 9), NextGoal.Count(Tracks, _medals));
        }

        /// <summary>The medal times of a track can change after a time was set.</summary>
        [Test]
        public void ATimeThatIsGoodEnoughAlready_IsNoGoal()
        {
            _medals.Record(Tracks[1].RecordId, Tracks[1].MedalSeconds[0] - 1f, Medal.Bronze);
            Assert.AreNotSame(Tracks[1], NextGoal.For(Tracks, _medals).Value.track);
        }

        [Test]
        public void Count_IsOneForEachMedalReached()
        {
            Assert.AreEqual((0, 9), NextGoal.Count(Tracks, _medals));
            Ride(1, Tracks[1].MedalSeconds[1]);
            Ride(2, Tracks[2].MedalSeconds[2]);
            Assert.AreEqual((3, 9), NextGoal.Count(Tracks, _medals), "bronze and silver, and bronze");
        }

        /// <summary>From one medal's time to the next; before the first medal, from a quarter slower than it.</summary>
        [Test]
        public void Progress_RunsFromTheLastMedalToTheNext()
        {
            var times = Tracks[1].MedalSeconds;
            Assert.AreEqual(0f, NextGoal.Progress(Tracks[1], Medal.Gold, times[1]), 1e-4f);
            Assert.AreEqual(0.5f, NextGoal.Progress(Tracks[1], Medal.Gold, (times[0] + times[1]) / 2f), 1e-4f);
            Assert.AreEqual(1f, NextGoal.Progress(Tracks[1], Medal.Silver, times[1]), 1e-4f);
            Assert.AreEqual(0.5f, NextGoal.Progress(Tracks[1], Medal.Bronze, times[2] * 1.125f), 1e-4f);
            Assert.AreEqual(0f, NextGoal.Progress(Tracks[1], Medal.Bronze, times[2] * 3f), 1e-4f);
            Assert.AreEqual(0f, NextGoal.Progress(Tracks[1], Medal.Bronze, null), 1e-4f);
        }
    }
}
