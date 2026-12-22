using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// A player gets into a shortcut through the opening they can see: pressed against the
    /// wall, late in the opening, anywhere in it. Just outside it the wall is still there.
    /// </summary>
    public class ShortcutOpeningTests
    {
        const float Dt = 1f / 60f;
        const float FullSpeed = 28f;

        static IEnumerable<string> TrackIds => TrackLibrary.All.Select(t => t.Id);

        static TrackDefinition Track(string id) => TrackLibrary.All.Single(t => t.Id == id);

        static RiderInput Input(float steer, float throttle = 1f)
        {
            var input = RiderInput.Neutral;
            input.Steer = steer;
            input.Throttle = throttle;
            return input;
        }

        static float WallLimit(TrackDefinition t, float s) =>
            t.Main.Sample(s).HalfWidth - new TuningSet().RiderHalfWidth;

        static RiderState Rider(float s, float lateral, float speed = FullSpeed) =>
            new RiderState { S = s, Lateral = lateral, Speed = speed, Progress = s, FinishTick = -1 };

        sealed class Driver
        {
            readonly TuningSet _t = new TuningSet();
            readonly RiderTuning _tune;
            readonly TrackDefinition _track;

            public Driver(TrackDefinition track)
            {
                _track = track;
                _tune = StatModel.Derive(default, Boards.Allround, _t);
            }

            public MotorEvents Step(ref RiderState r, RiderInput input) =>
                RiderMotor.Step(ref r, in input, in _tune, _t, _track, Dt);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void FullSteerAgainstTheWall_EntersTheShortcut(string id)
        {
            var t = Track(id);
            var shortcut = t.Shortcuts[0];
            var driver = new Driver(t);
            var from = shortcut.OpeningStartS - 30f;
            var r = Rider(from, shortcut.Side * WallLimit(t, from));
            r.WallContact = true;
            var hold = Input(shortcut.Side);

            var events = MotorEvents.None;
            for (var n = 0; n < 120 && r.PathId == 0; n++)
            {
                events |= driver.Step(ref r, hold);
                if (r.PathId == 0) Assert.LessOrEqual(MathF.Abs(r.Lateral), WallLimit(t, r.S) + 1e-4f, "held by the wall");
            }

            TestContext.WriteLine($"{id}: on path {r.PathId} at s {r.S:F2}, lateral {r.Lateral:F2}");
            Assert.AreEqual(1, r.PathId, "rode into the shortcut");
            Assert.That(events & MotorEvents.EnteredShortcut, Is.EqualTo(MotorEvents.EnteredShortcut));
            Assert.AreEqual(MotorEvents.None, driver.Step(ref r, hold) & MotorEvents.FellOff, "stays on next tick");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void LateInTheOpening_StillGetsIn(string id)
        {
            var t = Track(id);
            var shortcut = t.Shortcuts[0];
            var driver = new Driver(t);
            var s = shortcut.OpeningStartS + shortcut.OpeningLength - 0.1f;
            var r = Rider(s, shortcut.Side * WallLimit(t, s));
            r.WallContact = true;

            var events = driver.Step(ref r, Input(shortcut.Side));

            TestContext.WriteLine($"{id}: s {r.S:F2} lateral {r.Lateral:F2} on path {r.PathId}");
            Assert.AreEqual(MotorEvents.EnteredShortcut, events);
            Assert.AreEqual(1, r.PathId);
            Assert.AreEqual(MotorEvents.None, driver.Step(ref r, Input(shortcut.Side)) & MotorEvents.FellOff);
        }

        /// <summary>From the wall or from the inner edge, every half metre of the opening lets the rider in.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void AnywhereInTheOpening_LandsOnTheRoad_AndStaysOnNextTick(string id)
        {
            var t = Track(id);
            var shortcut = t.Shortcuts[0];
            var riderHalfWidth = new TuningSet().RiderHalfWidth;
            for (var d = 0f; d <= shortcut.OpeningLength; d += 0.5f)
            {
                var s = shortcut.OpeningStartS + d;
                var limit = WallLimit(t, s);
                foreach (var across in new[] { limit, MathF.Min(shortcut.InnerEdge(s) + 0.02f, limit) })
                {
                    var driver = new Driver(t);
                    var r = Rider(s, shortcut.Side * across);
                    var events = driver.Step(ref r, Input(0f));
                    var at = $"{d:F1} m into the opening, {across:F2} m across";

                    Assert.AreEqual(MotorEvents.EnteredShortcut, events, at);
                    var halfWidth = shortcut.Path.Sample(r.S).HalfWidth;
                    Assert.LessOrEqual(MathF.Abs(r.Lateral), halfWidth - riderHalfWidth + 1e-4f, at);
                    Assert.AreEqual(MotorEvents.None, driver.Step(ref r, Input(0f)) & MotorEvents.FellOff, at);
                    Assert.AreEqual(1, r.PathId, at);
                }
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void JustBeforeOrAfterTheOpening_TheWallHolds(string id)
        {
            var t = Track(id);
            var shortcut = t.Shortcuts[0];
            foreach (var s in new[] { shortcut.OpeningStartS - 1f, shortcut.OpeningStartS + shortcut.OpeningLength + 0.5f })
            {
                var driver = new Driver(t);
                var limit = WallLimit(t, s);
                var r = Rider(s, shortcut.Side * (limit - 0.05f));
                r.Heading = shortcut.Side * MathF.Atan2(6f, FullSpeed);

                var events = driver.Step(ref r, Input(shortcut.Side));

                var at = $"{s - shortcut.EntryS:F2} m from the gate";
                Assert.AreEqual(MotorEvents.WallHit, events, at);
                Assert.AreEqual(0, r.PathId, at);
                Assert.AreEqual(shortcut.Side * WallLimit(t, s), r.Lateral, 0.01f, at);
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Opening_IsOnTheGateSide_AroundTheGate(string id)
        {
            var shortcut = Track(id).Shortcuts[0];

            Assert.AreEqual(MathF.Sign(shortcut.GateLateralMin + shortcut.GateLateralMax), shortcut.Side);
            Assert.IsTrue(shortcut.InOpening(shortcut.EntryS), "the gate line is in the opening");
            Assert.That(shortcut.OpeningLength, Is.InRange(4f, 20f));
            Assert.IsFalse(shortcut.InOpening(shortcut.OpeningStartS - 0.5f));
            Assert.IsFalse(shortcut.InOpening(shortcut.OpeningStartS + shortcut.OpeningLength + 0.5f));
        }
    }
}
