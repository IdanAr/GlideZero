using System;
using System.Linq;
using GlideZero.Game.Equipment;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    public class StatBarsTests
    {
        static readonly Stat[] Stats = (Stat[])Enum.GetValues(typeof(Stat));

        static RiderStats Only(Stat stat, float value) => new RiderStats
        {
            TopSpeed = stat == Stat.Speed ? value : 0f, Acceleration = stat == Stat.Acceleration ? value : 0f,
            Cornering = stat == Stat.Cornering ? value : 0f, Balance = stat == Stat.Balance ? value : 0f,
        };

        [Test]
        public void TheMiddle_IsAllroundWithoutClothes()
        {
            foreach (var stat in Stats) Assert.AreEqual(0.5f, StatBars.Share(StatBars.Points(stat, default, Boards.Allround)), 1e-3f, stat.ToString());
        }

        [Test]
        public void AFullStat_MovesEveryBarEquallyFar_AndOnlyItsOwn()
        {
            foreach (var stat in Stats)
                foreach (var other in Stats)
                    Assert.AreEqual(stat == other ? PieceCatalog.FullStat : 0f, StatBars.Points(other, Only(stat, 1f), Boards.Allround), 0.05f, $"{stat} {other}");
            Assert.AreEqual(5f, StatBars.Points(Stat.Speed, Only(Stat.Speed, 5f / 45f), Boards.Allround), 0.05f, "a piece says what it gives");
        }

        [Test]
        public void EveryBoardWithAFullStat_Fits()
        {
            foreach (var board in Boards.All)
                foreach (var stat in Stats)
                    foreach (var value in new[] { 0f, 1f })
                    {
                        var share = StatBars.Share(StatBars.Points(stat, Only(stat, value), board));
                        Assert.IsTrue(share > 0.02f && share < 0.995f, $"{board.Id} {stat} {value}: {share}");
                    }
        }

        /// <summary>From the numbers the race uses, so that a changed board shows by itself.</summary>
        [Test]
        public void Boards_ShowWhatTheyDo()
        {
            foreach (var board in Boards.All)
            {
                Assert.AreEqual(Math.Sign(board.MaxSpeedMul - 1f), Math.Sign(StatBars.Points(Stat.Speed, default, board)), board.Id);
                Assert.AreEqual(Math.Sign(board.AccelMul - 1f), Math.Sign(StatBars.Points(Stat.Acceleration, default, board)), board.Id);
            }
        }

        [Test]
        public void Numbers_AreWhole_WithASign()
        {
            CollectionAssert.AreEqual(new[] { "0", "0", "+5", "-12", "+1" }, new[] { 0f, -0.3f, 5.02f, -12.4f, 0.6f }.Select(StatBars.Number));
        }
    }
}
