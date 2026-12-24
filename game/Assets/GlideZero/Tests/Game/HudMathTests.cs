using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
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

        [TestCase(ItemType.None, false, 0f, "No perk")]
        [TestCase(ItemType.Slick, false, 0f, "Slick (Space / LB)")]
        [TestCase(ItemType.Shield, false, 0f, "Shield (Space / LB)")]
        [TestCase(ItemType.None, true, 15f, "Shield up (15 s)")]
        [TestCase(ItemType.None, true, 11.2f, "Shield up (12 s)")]
        [TestCase(ItemType.None, true, 0.01f, "Shield up (1 s)")]
        [TestCase(ItemType.Boost, true, 3.5f, "Boost perk (Space / LB), shield up (4 s)")]
        [TestCase(ItemType.Lightning, false, 0f, "Lightning ball (Space / LB)")]
        public void ItemText_ShowsTheItemAndARaisedShield(ItemType held, bool shieldUp, float seconds, string expected) =>
            Assert.AreEqual(expected, HudMath.ItemText(held, shieldUp, seconds));

        /// <summary>The key does nothing for them, so it isn't named.</summary>
        [Test]
        public void ItemText_TellsWhoLeadsThatTheBallHasNobodyToHit()
        {
            Assert.AreEqual("Lightning ball (no one ahead)", HudMath.ItemText(ItemType.Lightning, false, 0f, nobodyAhead: true));
            Assert.AreEqual("Lightning ball (no one ahead), shield up (8 s)", HudMath.ItemText(ItemType.Lightning, true, 8f, nobodyAhead: true));
            Assert.AreEqual("Slick (Space / LB)", HudMath.ItemText(ItemType.Slick, false, 0f, nobodyAhead: true), "only the ball needs somebody");
        }

        [Test]
        public void EveryPerk_HasItsNameAndItsPicture()
        {
            foreach (ItemType item in System.Enum.GetValues(typeof(ItemType)))
            {
                Assert.AreEqual(item != ItemType.None, ItemIcon.Has(item), $"{item}: picture");
                Assert.AreEqual(item != ItemType.None, HudMath.ItemText(item, false, 0f) != "No perk", $"{item}: name");
            }
        }

        [Test]
        public void ControlsList_SaysPerk()
        {
            Assert.IsTrue(System.Linq.Enumerable.Any(ControlNames.All, row => row.action == "Use perk" && row.key == "Space"));
        }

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
        public void ResultRows_FindThePlayerByIndex_NotByName()
        {
            var riders = new[] { new RiderEntry { Name = "Nova" }, new RiderEntry { Name = "You" } };
            var result = new RaceResult(new[] { new RiderResult(1, false, 9f, 1f), new RiderResult(0, false, 10f, 1f) });
            var rows = Results.Rows(riders, result, 0);
            Assert.IsFalse(rows[0].own);
            Assert.IsTrue(rows[1].own);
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

            var rows = Results.Rows(riders, result, 0);

            Assert.AreEqual(("1", "Bot 1", "1:40.00", "", false), rows[0]);
            Assert.AreEqual(("2", "You", "1:41.50", "+1.50", true), rows[1]);
            Assert.AreEqual(("3", "Bot 2", "DNF", "", false), rows[2]);
        }
    }
}
