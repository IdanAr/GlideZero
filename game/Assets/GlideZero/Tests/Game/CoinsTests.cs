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

        [Test]
        public void ABetterPlace_AndHarderRivals_PayMore()
        {
            foreach (BotDifficulty level in Enum.GetValues(typeof(BotDifficulty)))
                for (var place = 1; place <= 6; place++)
                {
                    var coins = Coins.ForPlace(place, level);
                    Assert.AreEqual(0, coins % 5, "a round number");
                    if (place < 6) Assert.Greater(coins, Coins.ForPlace(place + 1, level));
                    if (level != BotDifficulty.Hard) Assert.Greater(Coins.ForPlace(place, level + 1), coins);
                }
            Assert.Throws<ArgumentOutOfRangeException>(() => Coins.ForPlace(0, BotDifficulty.Easy));
            Assert.Throws<ArgumentOutOfRangeException>(() => Coins.ForPlace(7, BotDifficulty.Easy));
        }
    }
}
