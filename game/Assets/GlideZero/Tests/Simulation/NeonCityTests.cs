using System;
using System.Linq;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The hard street track: many bends, four jumps, two shortcuts, and hazards that keep moving.</summary>
    public class NeonCityTests
    {
        static readonly TrackDefinition Track = TrackLibrary.NeonCity();

        [Test]
        public void ItIsAStreetTrackByNight()
        {
            Assert.AreEqual("neon-city", Track.Id);
            Assert.AreEqual("neon-city", Track.RecordId);
            Assert.AreEqual("Neon City", Track.DisplayName);
            Assert.AreEqual(RidingRules.Street, Track.Rules);
            Assert.IsTrue(Track.IsNight);
            Assert.AreEqual(3, Track.Laps);
            Assert.AreEqual(12, Track.ItemBoxes.Count);
        }

        [Test]
        public void Tracks_GoFromEasyToHard() =>
            Assert.That(TrackLibrary.All.Select(t => t.Id), Is.EqualTo(new[] { "skypark", "alleys", "neon-city" }));

        [Test]
        public void Lap_IsLong_WithFourJumpsAndTwoShortcuts()
        {
            Assert.That(Track.LapLength, Is.InRange(1360f, 1395f));
            Assert.AreEqual(4, Track.Ramps.Count);
            Assert.AreEqual(2, Track.Shortcuts.Count);
        }

        [Test]
        public void ItKeepsTurning()
        {
            var tight = StreetTrackTests.Bends(Track).Count(b => b.radius < 21f);
            Assert.GreaterOrEqual(tight, 14);
        }

        [Test]
        public void HazardsMove()
        {
            Assert.GreaterOrEqual(Track.Obstacles.Count(o => o.Kind == ObstacleKind.SlidingBarrier), 2);
            Assert.GreaterOrEqual(Track.Obstacles.Where(o => o.Kind == ObstacleKind.Laser).Select(o => o.S).Distinct().Count(), 2);
        }

        /// <summary>One half of a gate, then nothing, then the other half: the open side always changes.</summary>
        [Test]
        public void Gates_ShutOneHalfAtATime()
        {
            foreach (var gate in Track.Obstacles.Where(o => o.Kind == ObstacleKind.Laser).GroupBy(o => o.S))
            {
                var beams = gate.ToArray();
                Assert.AreEqual(2, beams.Length);
                Assert.Less(beams[0].Lateral * beams[1].Lateral, 0f, "one to each side");
                var seen = new int[2];
                for (var t = 0f; t < beams[0].Period; t += 1f / 60f)
                {
                    Assert.IsFalse(beams[0].IsOn(t) && beams[1].IsOn(t), $"both at {t}");
                    for (var i = 0; i < 2; i++) if (beams[i].IsOn(t)) seen[i]++;
                }
                Assert.Greater(Math.Min(seen[0], seen[1]), 60);
            }
        }
    }
}
