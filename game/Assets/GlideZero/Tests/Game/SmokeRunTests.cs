using GlideZero.Game.Art;
using System.Linq;
using GlideZero.Game.Boot;
using GlideZero.Game.Diagnostics;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    public class SmokeRunTests
    {
        /// <summary>What the riders wear counts, not their numbers: with two characters, number 2 is the first again.</summary>
        [Test]
        public void StreetRace_NobodyLooksLikeTheFirst()
        {
            var characters = ArtLibrary.Load().StreetOutfits.Count;
            var riders = SmokeRun.Config(TrackLibrary.NeonCity()).Riders;
            var looks = riders.Select(r => (r.Look.Head % characters, r.Look.Top.Colours)).ToArray();
            Assert.AreEqual(6, looks.Length);
            CollectionAssert.DoesNotContain(looks.Skip(1), looks[0]);
        }

        [Test]
        public void Requested_OnlyByTheExactFlag()
        {
            Assert.IsTrue(SmokeRun.Requested(new[] { "game", "-smoke", "-logFile", "x.log" }));
            Assert.IsFalse(SmokeRun.Requested(new[] { "game", "-smoketest", "smoke" }));
        }

        [Test]
        public void ScreenshotFolder_OnlyWithTheFlag_DefaultArtifacts()
        {
            Assert.IsNull(SmokeRun.ScreenshotFolder(new[] { "game", "-smoke" }, "/work"));
            Assert.AreEqual(System.IO.Path.GetFullPath("/work/artifacts"),
                SmokeRun.ScreenshotFolder(new[] { "game", "-smoke", "-screenshots", "-logFile", "x" }, "/work"));
            Assert.AreEqual(System.IO.Path.GetFullPath("/work/shots"),
                SmokeRun.ScreenshotFolder(new[] { "game", "-screenshots", "shots" }, "/work"));
            Assert.AreEqual(System.IO.Path.GetFullPath("/abs/dir"),
                SmokeRun.ScreenshotFolder(new[] { "game", "-screenshots", "/abs/dir" }, "/work"));
        }

        /// <summary>Six there too, as in the game, and by the street rules' own numbers.</summary>
        [Test]
        public void Config_OnAStreetTrack_IsSixRiders()
        {
            var config = SmokeRun.Config(TrackLibrary.BackAlleys());
            config.Validate();
            Assert.AreEqual(6, config.Riders.Count);
            Assert.IsTrue(config.Tuning.EqualsDefaults(RidingRules.Street));
        }

        [Test]
        public void Shots_OfEachTrack_HaveTheirOwnNames()
        {
            var names = TrackLibrary.All.Select(SmokeRun.ShotPrefix).ToArray();
            CollectionAssert.AreEqual(new[] { "", "alleys-", "neon-city-" }, names);
        }

        [Test]
        public void Config_IsOneLapOfSixHardBots()
        {
            var config = SmokeRun.Config(TrackLibrary.NeonDistrict());

            config.Validate();
            Assert.AreEqual("neon", config.Track.Id);
            Assert.AreEqual(1, config.Track.Laps);
            Assert.AreEqual(RaceMode.Solo, config.Mode);
            Assert.AreEqual(6, config.Riders.Count);
            foreach (var rider in config.Riders)
            {
                Assert.IsTrue(rider.IsBot);
                Assert.AreEqual(BotDifficulty.Hard, rider.Difficulty);
            }
        }

        [Test]
        public void OutOfTime_AfterSixMinutes()
        {
            Assert.IsFalse(SmokeRun.OutOfTime(359f));
            Assert.IsTrue(SmokeRun.OutOfTime(361f));
        }

        /// <summary>For comparing the frame rate with and without them.</summary>
        [Test]
        public void Config_WithoutPerks_IsTheSameRaceWithNoBoxes()
        {
            foreach (var track in TrackLibrary.All)
            {
                Assert.IsNotEmpty(SmokeRun.Config(track).Track.ItemBoxes, track.Id);
                var bare = SmokeRun.Config(track, perks: false);
                Assert.IsEmpty(bare.Track.ItemBoxes, track.Id);
                Assert.AreEqual(1, bare.Track.Laps);
                Assert.AreEqual(track.Obstacles.Count, bare.Track.Obstacles.Count);
                Assert.AreEqual(6, bare.Riders.Count);
            }
        }

        [Test]
        public void PerksLine_CountsEachPerkUsed()
        {
            var used = new int[6];
            used[(int)ItemType.Shockwave] = 4;
            used[(int)ItemType.Lightning] = 2;
            Assert.AreEqual("SMOKE perks track=alleys Shockwave=4 Slick=0 Shield=0 Boost=0 Lightning=2", SmokeRun.PerksLine("alleys", used));
        }

        [Test]
        public void ResultLine_HasTheLogFormat()
        {
            var stats = new FrameStats { Fps = 240.04f, OnePercentLowFps = 101.26f };

            Assert.AreEqual("SMOKE track=skypark avg_fps=240.0 low1_fps=101.3 finished=true",
                SmokeRun.ResultLine("skypark", stats, true));
            Assert.AreEqual("SMOKE track=neon avg_fps=0.0 low1_fps=0.0 finished=false",
                SmokeRun.ResultLine("neon", default, false));
        }
    }
}
