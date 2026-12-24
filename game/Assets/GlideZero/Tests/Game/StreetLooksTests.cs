using System.Linq;
using GlideZero.Game.Race;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    /// <summary>What the rivals wear on a street track, whoever the player rides as.</summary>
    public class StreetLooksTests
    {
        const int Rivals = 5;

        [Test]
        public void Rivals_NeverLookLikeThePlayer()
        {
            for (var characters = 2; characters <= 4; characters++)
                for (var outfit = 0; outfit < characters; outfit++)
                    for (var colours = 0; colours < 2; colours++)
                    {
                        var looks = StreetLooks.Rivals(outfit, colours, characters, Rivals);
                        Assert.AreEqual(Rivals, looks.Length);
                        CollectionAssert.DoesNotContain(looks, (outfit, colours), $"{outfit}/{colours} of {characters}");
                        foreach (var look in looks)
                        {
                            Assert.That(look.outfit, Is.InRange(0, characters - 1));
                            Assert.That(look.colours, Is.InRange(0, 1));
                        }
                    }
        }

        [Test]
        public void FourCharacters_GiveSixDifferentLooks()
        {
            for (var outfit = 0; outfit < 4; outfit++)
                for (var colours = 0; colours < 2; colours++)
                    CollectionAssert.AllItemsAreUnique(
                        StreetLooks.Rivals(outfit, colours, 4, Rivals).Append((outfit, colours)).ToArray());
        }

        [Test]
        public void OthersComeFirst_InTheirOwnColours()
        {
            for (var outfit = 0; outfit < 4; outfit++)
            {
                var first = StreetLooks.Rivals(outfit, 1, 4, Rivals).Take(3).ToArray();
                CollectionAssert.AreEquivalent(Enumerable.Range(0, 4).Where(other => other != outfit),
                    first.Select(look => look.outfit));
                Assert.IsTrue(first.All(look => look.colours == 0));
            }
        }

        [Test]
        public void TwoCharacters_StartAgain_WhenTheLooksRunOut() =>
            CollectionAssert.AreEqual(new[] { (1, 0), (1, 1), (0, 1), (1, 0), (1, 1) }, StreetLooks.Rivals(0, 0, 2, Rivals));
    }
}
