using System.Linq;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    /// <summary>What the rivals wear on a street track, whatever the player does.</summary>
    public class StreetLooksTests
    {
        const int Outfits = 4;
        const int Rivals = 5;
        const uint Seeds = 1000;

        static RiderLook Player(uint seed) => new RiderLook((int)(seed % 4), new Worn((int)(seed / 4 % 4), (int)(seed / 16 % 2)),
            new Worn((int)(seed / 3 % 4), 0), new Worn((int)(seed / 7 % 4), 1));

        [Test]
        public void EveryRival_WearsThreePiecesThereAre()
        {
            for (var seed = 1u; seed <= Seeds; seed++)
            {
                var looks = StreetLooks.Rivals(Player(seed), Outfits, seed, Rivals);
                Assert.AreEqual(Rivals, looks.Length);
                foreach (var look in looks)
                {
                    Assert.That(look.Head, Is.InRange(0, Outfits - 1));
                    foreach (var worn in new[] { look.Top, look.Legs, look.Shoes })
                    {
                        Assert.That(worn.Outfit, Is.InRange(0, Outfits - 1));
                        Assert.That(worn.Colours, Is.InRange(0, StreetLooks.ColoursEach - 1));
                    }
                }
            }
        }

        /// <summary>The top is what is seen of a rider from behind, and the board glows in its colour.</summary>
        [Test]
        public void NoTwoOfTheSix_ShareATopInTheSameColours_AndNoHeadIsThereThrice()
        {
            for (var seed = 1u; seed <= Seeds; seed++)
            {
                var player = Player(seed);
                var all = StreetLooks.Rivals(player, Outfits, seed, Rivals).Append(player).ToArray();
                Assert.AreEqual(all.Length, all.Select(look => look.Top).Distinct().Count(), $"seed {seed}");
                Assert.LessOrEqual(all.GroupBy(look => look.Head).Max(same => same.Count()), 2, $"seed {seed}");
            }
        }

        [Test]
        public void TheSameSeed_GivesTheSameClothes_AndAnotherOthers()
        {
            var player = Player(5);
            CollectionAssert.AreEqual(StreetLooks.Rivals(player, Outfits, 7, Rivals), StreetLooks.Rivals(player, Outfits, 7, Rivals));
            var different = Enumerable.Range(1, 100)
                .Count(seed => !StreetLooks.Rivals(player, Outfits, (uint)seed, Rivals).SequenceEqual(StreetLooks.Rivals(player, Outfits, 0, Rivals)));
            Assert.AreEqual(100, different);
        }

        /// <summary>In the long run every piece is worn about as often as any other.</summary>
        [Test]
        public void NoPiece_IsRare()
        {
            var looks = Enumerable.Range(1, (int)Seeds).SelectMany(seed => StreetLooks.Rivals(Player((uint)seed), Outfits, (uint)seed, Rivals)).ToArray();
            foreach (var slot in new System.Func<RiderLook, Worn>[] { look => look.Top, look => look.Legs, look => look.Shoes })
            {
                var each = looks.GroupBy(slot).Select(same => same.Count()).ToArray();
                Assert.AreEqual(Outfits * StreetLooks.ColoursEach, each.Length);
                Assert.Greater(each.Min(), looks.Length / each.Length * 0.8f);
            }
        }
    }
}
