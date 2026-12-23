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

        static IEnumerable<string> TrackIds =>
            TrackLibrary.All.Where(t => t.Rules == RidingRules.Classic).Select(t => t.Id);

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

            public TuningSet Tuning => _t;
            public ref readonly RiderTuning Tune => ref _tune;

            public Driver(TrackDefinition track)
            {
                _track = track;
                _tune = StatModel.Derive(default, Boards.Allround, _t);
            }

            public MotorEvents Step(ref RiderState r, RiderInput input) =>
                RiderMotor.Step(ref r, in input, in _tune, _t, _track, Dt);

            /// <summary>
            /// Full throttle, no brake, steering as a player would: with the road, and toward
            /// the given offset from its centre a look-ahead away.
            /// </summary>
            public RiderInput Sensible(in RiderState r, float lateral = 0f)
            {
                var curvature = _track.SampleRider(r.PathId, r.S).Curvature;
                var look = MathF.Max(6f, MathF.Abs(r.Speed) * 0.8f);
                var turn = curvature * RiderMotor.AlongSpeed(in r, curvature)
                    + (MathF.Atan2(lateral - r.Lateral, look) - r.Heading) * 4f;
                var full = RiderMotor.FullSteerRate(in r, in _tune, _t);
                return Input(full != 0f ? Math.Clamp(turn / full, -1f, 1f) : 0f);
            }
        }

        /// <summary>Ticks of a wall hug into the opening, the steering after it, and what happened.</summary>
        sealed class Run
        {
            public int Entered;
            public int ExitedEarly;
            public int ExitedAtTheEnd;
            public int Fell;
            public float EntryHeading = float.NaN;
        }

        /// <summary>
        /// Rides pressed against the gate-side wall, full steer into it, from 30 m before the
        /// opening until on the shortcut; then steers with afterwards until it has left it.
        /// </summary>
        static Run HugTheWallIn(TrackDefinition t, Func<Driver, RiderState, RiderInput> afterwards, int ticks = 600)
        {
            var shortcut = t.Shortcuts[0];
            var driver = new Driver(t);
            var from = shortcut.OpeningStartS - 30f;
            var r = Rider(from, shortcut.Side * WallLimit(t, from));
            r.WallContact = true;
            var run = new Run();
            for (var n = 0; n < ticks; n++)
            {
                var onShortcut = r.PathId != 0;
                var s = r.S;
                var input = onShortcut ? afterwards(driver, r) : Input(shortcut.Side);
                var events = driver.Step(ref r, input);
                if ((events & MotorEvents.EnteredShortcut) != 0)
                {
                    run.Entered++;
                    if (float.IsNaN(run.EntryHeading)) run.EntryHeading = r.Heading;
                }
                if ((events & MotorEvents.FellOff) != 0)
                {
                    run.Fell++;
                    break;
                }
                if ((events & MotorEvents.ExitedShortcut) != 0)
                {
                    if (onShortcut && s >= shortcut.Path.Length - 2f) run.ExitedAtTheEnd++;
                    else run.ExitedEarly++;
                }
                if (run.ExitedAtTheEnd > 0) break;
            }
            return run;
        }

        [TestCaseSource(nameof(TrackIds))]
        public void HuggingTheWallIn_ThenSteeringSensibly_RidesTheWholeShortcut(string id)
        {
            var run = HugTheWallIn(Track(id), (d, r) => d.Sensible(in r));

            TestContext.WriteLine($"{id}: entry heading {run.EntryHeading * 180f / MathF.PI:F1}°");
            Assert.AreEqual(1, run.Entered, "entered once");
            Assert.AreEqual(0, run.ExitedEarly, "no exit before the shortcut's end");
            Assert.AreEqual(0, run.Fell, "no fall");
            Assert.AreEqual(1, run.ExitedAtTheEnd, "rode out at the end");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void HuggingTheWallIn_EntersHeadingNearlyAlongTheShortcut(string id)
        {
            var run = HugTheWallIn(Track(id), (d, r) => d.Sensible(in r), ticks: 200);

            Assert.AreEqual(1, run.Entered);
            Assert.Less(MathF.Abs(run.EntryHeading), 20f * MathF.PI / 180f,
                "a board running along the wall is not thrown across the shortcut");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void LettingGoAfterEntering_IsHeldOnTheShortcutNearTheMouth(string id)
        {
            var t = Track(id);
            var shortcut = t.Shortcuts[0];
            var driver = new Driver(t);
            var from = shortcut.OpeningStartS - 30f;
            var r = Rider(from, shortcut.Side * WallLimit(t, from));
            r.WallContact = true;
            for (var n = 0; n < 200 && r.PathId == 0; n++) driver.Step(ref r, Input(shortcut.Side));
            Assert.AreEqual(1, r.PathId, "in");

            // Hands off: the board drifts toward the main road, which is right beside the
            // shortcut there.
            for (var n = 0; n < 54; n++)
            {
                var events = driver.Step(ref r, Input(0f));
                Assert.AreEqual(MotorEvents.None, events & (MotorEvents.FellOff | MotorEvents.ExitedShortcut),
                    $"tick {n} at s {r.S:F1}");
            }
            Assert.AreEqual(1, r.PathId);
            Assert.Greater(r.S, 20f, "well into the shortcut");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcut_PaysOffForAPlayer_AtFullThrottleWithoutBraking(string id)
        {
            var t = Track(id);
            var around = Ride(t, viaShortcut: false);
            var via = Ride(t, viaShortcut: true);

            TestContext.WriteLine($"{id}: around {around.seconds:F2} s, via {via.seconds:F2} s, saving {around.seconds - via.seconds:F2} s");
            Assert.AreEqual(0, around.walls + via.walls, "no wall hits");
            Assert.AreEqual(1, via.entered, "took the shortcut");
            Assert.AreEqual(0, via.fell, "no fall");
            Assert.GreaterOrEqual(around.seconds - via.seconds, 0.8f, "the shortcut is worth the trouble");
        }

        /// <summary>
        /// Seconds from 60 m before the gate to 40 m past where the shortcut rejoins, at full
        /// throttle and never braking: down the middle, or along the gate-side wall into the
        /// opening and through the shortcut.
        /// </summary>
        static (float seconds, int walls, int entered, int fell) Ride(TrackDefinition t, bool viaShortcut)
        {
            var shortcut = t.Shortcuts[0];
            var driver = new Driver(t);
            var from = t.Main.Wrap(shortcut.EntryS - 60f);
            var goal = from + t.Main.Wrap(shortcut.ExitS + 40f - from);
            var r = Rider(from, 0f);
            int walls = 0, entered = 0, fell = 0, n = 0;
            for (; n < 1200 && r.Progress < goal; n++)
            {
                var target = 0f;
                if (viaShortcut && r.PathId == 0)
                {
                    var toOpening = t.Main.Wrap(shortcut.OpeningStartS - r.S);
                    if (toOpening > t.LapLength / 2f) toOpening -= t.LapLength;
                    var limit = WallLimit(t, r.S);
                    // Lines up a metre off the wall, then steers through the opening.
                    if (toOpening > 0f && toOpening < 30f) target = shortcut.Side * (limit - 1f);
                    else if (toOpening <= 0f && shortcut.InOpening(r.S)) target = shortcut.Side * (limit + 2f);
                }
                var events = driver.Step(ref r, driver.Sensible(in r, target));
                if ((events & MotorEvents.WallHit) != 0) walls++;
                if ((events & MotorEvents.EnteredShortcut) != 0) entered++;
                if ((events & MotorEvents.FellOff) != 0) fell++;
            }
            return (n * Dt, walls, entered, fell);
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
                    // Turning with the road, as a rider following the edge round a bend is: a
                    // shallow cut's opening reaches into the corner it cuts.
                    var curvature = t.Main.Sample(s).Curvature;
                    r.YawRate = curvature * RiderMotor.AlongSpeed(in r, curvature);
                    var hold = Input(r.YawRate / RiderMotor.FullSteerRate(in r, in driver.Tune, driver.Tuning));
                    var events = driver.Step(ref r, hold);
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
            // A cut that leaves at a shallow angle crosses the edge over a longer stretch.
            Assert.That(shortcut.OpeningLength, Is.InRange(4f, 30f));
            Assert.IsFalse(shortcut.InOpening(shortcut.OpeningStartS - 0.5f));
            Assert.IsFalse(shortcut.InOpening(shortcut.OpeningStartS + shortcut.OpeningLength + 0.5f));
        }
    }
}
