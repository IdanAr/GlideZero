using System;
using GlideZero.Game.Equipment;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    public class CoinsTests
    {
        [TestCase(Medal.None, Medal.None, 0)]
        [TestCase(Medal.None, Medal.Bronze, 50)]
        [TestCase(Medal.None, Medal.Silver, 150)]
        [TestCase(Medal.None, Medal.Gold, 350)]
        [TestCase(Medal.Bronze, Medal.Gold, 300)]
        [TestCase(Medal.Silver, Medal.Silver, 0)]
        [TestCase(Medal.Gold, Medal.Bronze, 0)]
        public void ABetterMedal_PaysAlsoTheOnesBelow(Medal before, Medal now, int coins) =>
            Assert.AreEqual(coins, Coins.ForMedals(before, now));

        [TestCase(BotDifficulty.Easy, new[] { 75, 70, 65, 60, 55, 50 })]
        [TestCase(BotDifficulty.Normal, new[] { 100, 90, 80, 70, 60, 50 })]
        [TestCase(BotDifficulty.Hard, new[] { 130, 115, 100, 80, 65, 50 })]
        public void ARace_PaysForThePlaceAndTheRivals(BotDifficulty level, int[] coins)
        {
            for (var place = 1; place <= coins.Length; place++)
                Assert.AreEqual(coins[place - 1], Coins.ForPlace(place, level), $"place {place}");
            Assert.Throws<ArgumentOutOfRangeException>(() => Coins.ForPlace(0, level));
            Assert.Throws<ArgumentOutOfRangeException>(() => Coins.ForPlace(7, level));
        }
    }
}
