using System;
using System.Linq;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The street track's rules: its bends, its jumps and what stands on it. StreetTrackTests has what is fair.</summary>
    public class BackAlleysTests
    {
        static readonly TrackDefinition Track = TrackLibrary.BackAlleys();

        static TrackFrame At(float s) => Track.Main.Sample(s);

        [Test]
        public void ItIsAStreetTrack()
        {
            Assert.AreEqual("alleys", Track.Id);
            Assert.AreEqual("Back Alleys", Track.DisplayName);
            Assert.AreEqual(RidingRules.Street, Track.Rules);
            Assert.AreEqual(RidingRules.Street, Track.WithLaps(1).Rules);
            Assert.AreEqual(RidingRules.Classic, TrackLibrary.SkyPark().Rules);
            Assert.IsFalse(Track.IsNight);
            Assert.AreEqual(3, Track.Laps);
            Assert.AreEqual(8, Track.ItemBoxes.Count);
            Assert.IsEmpty(Track.Shortcuts);
        }

        /// <summary>The first jump is taken after a boost, the second on the straight home.</summary>
        [Test]
        public void TwoJumps_TheSecondSteeper()
        {
            Assert.AreEqual(2, Track.Ramps.Count);
            Assert.AreEqual(20f, Track.Ramps[0].LaunchAngleDeg);
            var second = Track.Ramps[1];
            Assert.AreEqual(25f, second.LaunchAngleDeg);
            Assert.AreEqual(8f, second.SLip - second.SStart, 0.01f);
            Assert.AreEqual(Track.BoostPads[1].S + 18f, second.SStart, 0.01f);
        }

        /// <summary>The lap changed, so times of the old one don't count.</summary>
        [Test]
        public void Records_StartAgain()
        {
            Assert.AreEqual("alleys-2", Track.RecordId);
            Assert.AreEqual("alleys-2", Track.WithLaps(1).RecordId);
            Assert.AreEqual("skypark", TrackLibrary.SkyPark().RecordId);
        }

        [Test]
        public void Lap_IsAbout900Metres() => Assert.That(Track.LapLength, Is.InRange(850f, 950f));

        [Test]
        public void Width_IsEightToTen_AndEases()
        {
            for (var s = 0f; s < Track.LapLength; s += 1f)
            {
                Assert.That(At(s).HalfWidth, Is.InRange(7.99f, 10.01f), $"at {s}");
                Assert.Less(MathF.Abs(At(s + 1f).HalfWidth - At(s).HalfWidth), 0.3f, $"at {s}");
            }
        }

        [Test]
        public void FirstBend_HasIce()
        {
            var bend = StreetTrackTests.Bends(Track)[0];
            var ice = Track.Obstacles.Where(o => o.Kind == ObstacleKind.Ice).ToList();
            Assert.IsNotEmpty(ice);
            Assert.That(ice[0].S, Is.InRange(bend.from, bend.to));
        }

        [Test]
        public void TwoHairpins_InARow()
        {
            var bends = StreetTrackTests.Bends(Track);
            var at = bends.FindIndex(b => MathF.Abs(b.degrees) >= 150f);
            Assert.GreaterOrEqual(at, 0);
            foreach (var bend in new[] { bends[at], bends[at + 1] })
            {
                Assert.GreaterOrEqual(MathF.Abs(bend.degrees), 150f);
                Assert.LessOrEqual(bend.radius, 14f);
            }
        }

        [Test]
        public void HasEveryKindOfObstacle_ThatStandsStill()
        {
            foreach (var kind in new[] { ObstacleKind.Barrel, ObstacleKind.TyreStack, ObstacleKind.ConcreteBlock,
                         ObstacleKind.Puddle, ObstacleKind.Ice })
                Assert.IsTrue(Track.Obstacles.Any(o => o.Kind == kind), kind.ToString());
        }

        [Test]
        public void Rules_NameTheirTuning()
        {
            Assert.IsTrue(TuningSet.For(RidingRules.Classic).EqualsDefaults());
            Assert.IsTrue(TuningSet.For(RidingRules.Street).KickDrift);
            Assert.IsFalse(TuningSet.For(RidingRules.Street).EqualsDefaults());
            Assert.IsTrue(TuningSet.For(RidingRules.Street).EqualsDefaults(RidingRules.Street));
        }
    }
}
