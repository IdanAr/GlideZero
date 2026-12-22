using System;
using Hoverboard.Game.Diagnostics;
using Hoverboard.Simulation;
using NUnit.Framework;

namespace Hoverboard.Game.Tests
{
    public class EdgeMeterTests
    {
        static float Edge(RiderStats stats)
        {
            var seconds = EdgeMeter.MeasureSecondsPer120(TrackLibrary.SkyPark(), stats, Boards.Allround,
                new TuningSet());
            TestContext.WriteLine($"edge {seconds:F3} s per 2 min");
            return seconds;
        }

        [Test]
        public void MeasureEdge_FullStats_SkyPark_About3s() =>
            Assert.That(Edge(RiderStats.Full), Is.InRange(2.4f, 3.6f));

        [Test]
        public void MeasureEdge_ZeroStats_IsZero() =>
            Assert.That(MathF.Abs(Edge(default)), Is.LessThan(0.05f));

        [Test]
        public void MeasureEdge_ReferenceDriverCannotFinish_IsNaN()
        {
            var tuning = new TuningSet { TimeAttackCapSeconds = 5f };
            Assert.IsNaN(EdgeMeter.MeasureSecondsPer120(TrackLibrary.SkyPark(), RiderStats.Full,
                Boards.Allround, tuning));
        }
    }
}
