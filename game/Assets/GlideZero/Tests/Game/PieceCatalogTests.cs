using System;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Equipment;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    public class PieceCatalogTests
    {
        const float SetOfAStat = 15f / 45f;
        static readonly PieceCatalog Pieces = PieceCatalog.Default;

        static Piece Piece(string id) => Pieces.Find(id) ?? throw new ArgumentException(id);

        [Test]
        public void TwelvePieces_OneForEachSetAndSlot()
        {
            Assert.AreEqual(12, Pieces.All.Count);
            CollectionAssert.AllItemsAreUnique(Pieces.All.Select(piece => piece.Id));
            CollectionAssert.AllItemsAreUnique(Pieces.All.Select(piece => piece.Name));
            CollectionAssert.AreEqual(new[] { "Slipstream", "Kickstart", "Switchback", "Counterweight" },
                Pieces.Sets.Select(set => set.Name));
            CollectionAssert.AreEqual(new[] { Stat.Speed, Stat.Acceleration, Stat.Cornering, Stat.Balance },
                Pieces.Sets.Select(set => set.Stat));
            foreach (var set in Pieces.Sets)
            {
                CollectionAssert.AreEqual(new[] { Slot.Top, Slot.Legs, Slot.Shoes }, set.Pieces.Select(piece => piece.Slot));
                foreach (var piece in set.Pieces)
                {
                    Assert.AreSame(set, piece.Set);
                    Assert.AreEqual($"{set.Id}-{piece.Slot.ToString().ToLowerInvariant()}", piece.Id);
                    StringAssert.StartsWith(set.Name + " ", piece.Name);
                    Assert.AreEqual(5, piece.Points);
                }
            }
        }

        [Test]
        public void ATopCostsMore_ThanTrousersOrShoes()
        {
            foreach (var piece in Pieces.All)
                Assert.AreEqual(piece.Slot == Slot.Top ? 400 : 300, piece.Price, piece.Id);
        }

        [Test]
        public void EverySet_IsInTheArt_InTwoColours()
        {
            var art = ArtLibrary.Load().StreetOutfits;
            CollectionAssert.AreEquivalent(art.Select(outfit => outfit.Id), Pieces.Sets.Select(set => set.Outfit));
            foreach (var outfit in art) Assert.AreEqual(2, outfit.Colours.Length, outfit.Id);
        }

        [Test]
        public void Find_KnowsOnlyWhatThereIs()
        {
            Assert.AreEqual("Switchback vest", Pieces.Find("switchback-top").Name);
            Assert.IsNull(Pieces.Find("switchback-hat"));
            Assert.IsNull(Pieces.Find(null));
        }

        [Test]
        public void AWholeSet_IsAThirdOfItsOneStat()
        {
            var wanted = new[]
            {
                new RiderStats { TopSpeed = SetOfAStat }, new RiderStats { Acceleration = SetOfAStat },
                new RiderStats { Cornering = SetOfAStat }, new RiderStats { Balance = SetOfAStat },
            };
            for (var i = 0; i < wanted.Length; i++)
                Assert.AreEqual(wanted[i], Pieces.StatsOf(Pieces.Sets[i].Pieces), Pieces.Sets[i].Name);
        }

        [Test]
        public void AMix_IsALittleOfEach()
        {
            const float one = 5f / 45f;
            Assert.AreEqual(new RiderStats { TopSpeed = one, Cornering = one, Balance = one },
                Pieces.StatsOf(new[] { Piece("slipstream-top"), Piece("switchback-legs"), Piece("counterweight-shoes") }));
            Assert.AreEqual(default(RiderStats), Pieces.StatsOf(Array.Empty<Piece>()));
        }

        /// <summary>Stronger sets will come: a stat is full at 45 points and never more.</summary>
        [Test]
        public void MoreThanAFullStat_StaysFull() =>
            Assert.AreEqual(1f, Pieces.StatsOf(Enumerable.Repeat(Piece("slipstream-top"), 10)).TopSpeed);
    }
}
