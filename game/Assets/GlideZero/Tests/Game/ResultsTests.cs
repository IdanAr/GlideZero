using System.Linq;
using GlideZero.Game.Boot;
using GlideZero.Game.Equipment;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    /// <summary>What the results say about the coins of a race.</summary>
    public class ResultsTests
    {
        static GameFlow After(RaceMode mode, BotDifficulty level, int place, float seconds = 100f, int coins = 0, bool tested = false, bool dnf = false)
        {
            var flow = new GameFlow();
            if (coins > 0) flow.Locker.EarnRace(coins);
            if (tested) flow.BotsUseMyStats = true;
            flow.Choose(TrackLibrary.BackAlleys(), mode, level);
            flow.Start(1);
            var others = mode == RaceMode.Solo ? 5 : 0;
            flow.RaceEnded(new RaceResult(Enumerable.Range(1, others + 1)
                .Select(at => new RiderResult(at == place ? 0 : at < place ? at : at - 1, at == place && dnf, seconds + at, 1f)).ToArray()));
            return flow;
        }

        [TestCase(1, BotDifficulty.Easy, "+75", "1st place against Easy rivals")]
        [TestCase(2, BotDifficulty.Normal, "+90", "2nd place against Normal rivals")]
        [TestCase(3, BotDifficulty.Hard, "+100", "3rd place against Hard rivals")]
        [TestCase(6, BotDifficulty.Normal, "+50", "6th place against Normal rivals")]
        public void ARace_SaysWhatItPaidAndForWhat(int place, BotDifficulty level, string earned, string why)
        {
            var words = Results.CoinWords(After(RaceMode.Solo, level, place)).Value;
            Assert.AreEqual((earned, why), (words.earned, words.why));
        }

        [Test]
        public void ANewMedal_SaysSo_AndTheSameOneAgainPaysNothing()
        {
            var silver = TrackLibrary.BackAlleys().MedalSeconds[1];
            var flow = After(RaceMode.TimeAttack, BotDifficulty.Normal, 1, silver - 1.5f);
            var words = Results.CoinWords(flow).Value;
            Assert.AreEqual(("+150", "First silver medal on Back Alleys"), (words.earned, words.why));
            flow.Restart(2);
            flow.RaceEnded(new RaceResult(new[] { new RiderResult(0, false, silver - 1f, 1f) }));
            Assert.IsNull(Results.CoinWords(flow));
        }

        [Test]
        public void WithoutPay_ThereIsNothingToSay()
        {
            Assert.IsNull(Results.CoinWords(After(RaceMode.Solo, BotDifficulty.Normal, 6, dnf: true)));
            Assert.IsNull(Results.CoinWords(After(RaceMode.Solo, BotDifficulty.Normal, 1, tested: true)));
            Assert.IsNull(Results.CoinWords(After(RaceMode.TimeAttack, BotDifficulty.Normal, 1, 3000f)));
        }

        [Test]
        public void TheTotal_NamesWhatIsNext()
        {
            string Next(GameFlow flow) => Results.CoinWords(flow).Value.next;
            Assert.AreEqual("You have 90 coins. New trousers cost 300.", Next(After(RaceMode.Solo, BotDifficulty.Normal, 2)));
            Assert.AreEqual("You have 520 coins. A new top costs 400.", Next(After(RaceMode.Solo, BotDifficulty.Normal, 2, coins: 430)));
            var flow = After(RaceMode.Solo, BotDifficulty.Normal, 2, coins: 20000);
            foreach (var piece in flow.Equipped.Pieces.All.Where(piece => piece.Slot != Slot.Shoes)) flow.Locker.TryBuy(piece);
            StringAssert.EndsWith("coins. New shoes cost 300.", Next(flow));
            foreach (var piece in flow.Equipped.Pieces.All) flow.Locker.TryBuy(piece);
            StringAssert.EndsWith("coins. You own every piece.", Next(flow));
        }
    }
}
