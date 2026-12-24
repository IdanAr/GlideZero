using System;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The road a rival reads ahead: the main line, a shortcut it takes, and the road past its end.</summary>
    public class RivalRouteTests
    {
        const int None = -1;

        static readonly TrackDefinition Track = TrackLibrary.NeonCity();
        static readonly TuningSet Tuning = TuningSet.Street();
        static readonly RivalRoute Route = new RivalRoute(Track, Tuning);

        [Test]
        public void Ahead_IsTheMainLine_WhenNotTaking()
        {
            var line = new RivalLine(Track, Tuning);
            for (var k = 0; k < 20; k++)
            {
                var s = 700f * k / 20f;
                var place = Route.Ahead(0, s, 12f, None);
                Assert.AreEqual(line.Lateral(s + 12f), place.Lateral, 1e-4f, $"at {s}");
                Assert.AreEqual(line.Curvature(s + 12f), place.Curvature, 1e-4f, $"at {s}");
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        public void Ahead_GoesToTheGate_WhenTaking(int gate)
        {
            var shortcut = Track.Shortcuts[gate];
            var middle = (shortcut.GateLateralMin + shortcut.GateLateralMax) / 2f;
            var from = shortcut.EntryS - 60f;
            var before = Route.Ahead(0, from, 0f, gate).Lateral;
            for (var d = 1f; d <= 60f; d += 1f)
            {
                var place = Route.Ahead(0, from, d, gate);
                Assert.LessOrEqual(MathF.Abs(place.Lateral - before), 0.5f, $"{60f - d} m before the gate");
                if (d > 20f) Assert.That(place.Lateral, Is.InRange(place.Low - 0.01f, place.High + 0.01f), $"{60f - d} m before the gate");
                before = place.Lateral;
            }
            Assert.AreEqual(middle, before, 0.5f);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void Ahead_RunsOutOntoTheMainRoad(int gate)
        {
            var shortcut = Track.Shortcuts[gate];
            var line = new RivalLine(Track, Tuning);
            var place = Route.Ahead(gate + 1, shortcut.Path.Length - 10f, 30f, None);
            Assert.AreEqual(line.Lateral(shortcut.ExitS + 20f), place.Lateral, 1e-3f);
            Assert.AreEqual(line.Curvature(shortcut.ExitS + 20f), place.Curvature, 1e-3f);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void NotTaking_KeepsOutOfTheOpening(int gate)
        {
            var shortcut = Track.Shortcuts[gate];
            for (var d = 0f; d <= shortcut.OpeningLength; d += 0.5f)
            {
                var s = shortcut.OpeningStartS + d;
                var place = Route.Ahead(0, s, 0f, None);
                var toward = shortcut.Side > 0f ? place.High : -place.Low;
                Assert.LessOrEqual(toward, shortcut.InnerEdge(s) - 0.5f + 1e-3f, $"{d} m into the opening");
            }
        }

        [Test]
        public void GateAhead_IsTheNextOne_UntilItsOpeningIsPast()
        {
            var first = Track.Shortcuts[0];
            Assert.AreEqual(None, Route.GateAhead(first.EntryS - 70f, 60f));
            Assert.AreEqual(0, Route.GateAhead(first.EntryS - 50f, 60f));
            Assert.AreEqual(0, Route.GateAhead(first.EntryS + 5f, 60f));
            Assert.AreEqual(None, Route.GateAhead(first.OpeningStartS + first.OpeningLength + 1f, 60f));
            Assert.AreEqual(1, Route.GateAhead(Track.Shortcuts[1].EntryS - 10f, 60f));
        }
    }
}
