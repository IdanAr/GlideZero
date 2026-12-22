using Hoverboard.Game.UI;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class HudMathTests
    {
        [TestCase(0, "3")]
        [TestCase(59, "3")]
        [TestCase(60, "2")]
        [TestCase(179, "1")]
        [TestCase(180, "GO!")]
        [TestCase(239, "GO!")]
        [TestCase(240, null)]
        public void CountdownText_CountsDownThenGo(int tick, string expected) =>
            Assert.AreEqual(expected, HudMath.CountdownText(tick, 180));

        [TestCase(ItemType.None, false, 0f, "No item")]
        [TestCase(ItemType.Slick, false, 0f, "Slick  (Space / LB)")]
        [TestCase(ItemType.Shield, false, 0f, "Shield  (Space / LB)")]
        [TestCase(ItemType.None, true, 15f, "Shield up (15 s)")]
        [TestCase(ItemType.None, true, 11.2f, "Shield up (12 s)")]
        [TestCase(ItemType.None, true, 0.01f, "Shield up (1 s)")]
        [TestCase(ItemType.Boost, true, 3.5f, "Boost item  (Space / LB)    Shield up (4 s)")]
        public void ItemText_ShowsTheItemAndARaisedShield(ItemType held, bool shieldUp, float seconds, string expected) =>
            Assert.AreEqual(expected, HudMath.ItemText(held, shieldUp, seconds));

        [Test]
        public void ControlNames_NameAKeyAndAPadButtonForEachTrickSlot()
        {
            CollectionAssert.AreEqual(new[] { "A / Pad A", "S / Pad B", "D / Pad X", "F / Pad Y" }, ControlNames.Tricks);
        }

        [Test]
        public void WrongWay_NeedsASecondOfReversing()
        {
            var timer = new WrongWayTimer();
            for (var i = 0; i < 59; i++) Assert.IsFalse(timer.Advance(-2f, 1f / 60f));
            Assert.IsTrue(timer.Advance(-2f, 1f / 60f));
            Assert.IsFalse(timer.Advance(-0.5f, 1f / 60f));
            Assert.IsFalse(timer.Advance(-2f, 0.5f));
        }

        [TestCase(0f, "0:00.00")]
        [TestCase(113.9f, "1:53.90")]
        [TestCase(59.999f, "1:00.00")]
        public void FormatTime_MinutesSecondsHundredths(float seconds, string expected) =>
            Assert.AreEqual(expected, HudMath.FormatTime(seconds));

        [Test]
        public void Minimap_FitsTheTrackInTheSquare_ForwardUp()
        {
            var track = TrackLibrary.SkyPark();
            var map = new Minimap(track, 300f);

            Assert.AreEqual(Mathf.CeilToInt(track.LapLength / 10f), map.Dots.Count);
            foreach (var dot in map.Dots)
            {
                Assert.That(dot.x, Is.InRange(-0.01f, 300.01f));
                Assert.That(dot.y, Is.InRange(-0.01f, 300.01f));
            }
            // North is up, so a greater z is nearer the top.
            Assert.Less(map.Project(new Vector3(0f, 0f, 10f)).y, map.Project(Vector3.zero).y);
        }

        [Test]
        public void ResultRows_ShowTimeOrDnfAndGapToWinner()
        {
            var riders = new[]
            {
                new RiderEntry { Name = "You" }, new RiderEntry { Name = "Bot 1" }, new RiderEntry { Name = "Bot 2" },
            };
            var result = new RaceResult(new[]
            {
                new RiderResult(1, false, 100f, 900f),
                new RiderResult(0, false, 101.5f, 900f),
                new RiderResult(2, true, 0f, 500f),
            });

            var rows = ResultsScreen.Rows(riders, result);

            Assert.AreEqual(("1", "Bot 1", "1:40.00", ""), rows[0]);
            Assert.AreEqual(("2", "You", "1:41.50", "+1.50"), rows[1]);
            Assert.AreEqual(("3", "Bot 2", "DNF", ""), rows[2]);
        }
    }
}
