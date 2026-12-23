using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>
    /// A rider who falls off a wall-less shortcut is set back down on it, a few metres short of
    /// where they fell, not sent back to its start on the main road.
    /// </summary>
    public class ShortcutRespawnTests
    {
        const float Dt = 1f / 60f;

        static IEnumerable<string> TrackIds =>
            TrackLibrary.All.Where(t => t.Rules == RidingRules.Classic).Select(t => t.Id);

        static TrackDefinition Track(string id) => TrackLibrary.All.Single(t => t.Id == id);

        sealed class Fall
        {
            public int PathId;
            public float FellAtS;
            public float ProgressAtFall;
            public RiderState Respawned;
        }

        static RiderInput Throttle(float steer = 0f)
        {
            var input = RiderInput.Neutral;
            input.Throttle = 1f;
            input.Steer = steer;
            return input;
        }

        /// <summary>
        /// Rides off the shortcut's far edge, away from the main road, from s, then waits out the
        /// respawn timer.
        /// </summary>
        static Fall FallOff(TrackDefinition track, int shortcut, float s, TuningSet t, in RiderTuning tune)
        {
            var path = shortcut + 1;
            var side = track.Shortcuts[shortcut].Side;
            var r = new RiderState
            {
                PathId = path,
                S = s,
                Lateral = side * (track.SampleRider(path, s).HalfWidth - 0.2f),
                Heading = side * 0.6f,
                Speed = 12f,
                FinishTick = -1,
            };
            r.Progress = track.MainEquivalentS(path, s);

            var fall = new Fall { PathId = path };
            var input = Throttle();
            for (var i = 0; i < 120; i++)
            {
                var events = RiderMotor.Step(ref r, in input, in tune, t, track, Dt);
                if ((events & MotorEvents.FellOff) == 0) continue;
                fall.FellAtS = r.S;
                fall.ProgressAtFall = r.Progress;
                break;
            }
            Assert.Greater(fall.ProgressAtFall, 0f, "fell off");

            for (var i = 0; i < 120; i++)
                if ((RiderMotor.Step(ref r, in input, in tune, t, track, Dt) & MotorEvents.Respawned) != 0)
                {
                    fall.Respawned = r;
                    return fall;
                }
            Assert.Fail("never respawned");
            return null;
        }

        static void AssertSetDownStanding(in RiderState r, Fall fall, TuningSet t)
        {
            Assert.AreEqual(fall.PathId, r.PathId, "on the same shortcut");
            Assert.AreEqual(0f, r.Lateral, "on its centreline");
            Assert.AreEqual(0f, r.Speed);
            Assert.AreEqual(0f, r.Heading);
            Assert.AreEqual(0f, r.YawRate);
            Assert.AreEqual(0f, r.RespawnTimer);
            Assert.IsFalse(r.Airborne);
            var drop = fall.ProgressAtFall - r.Progress;
            TestContext.WriteLine($"fell at S {fall.FellAtS:F2}, set down at S {r.S:F2}, progress back {drop:F2} m");
            Assert.GreaterOrEqual(drop, 0f);
            Assert.LessOrEqual(drop, RiderMotor.FallSetBack + 1e-3f, "never more than the step back");
        }

        /// <summary>Rides on from r along the shortcut's centreline and asserts it leaves at the end, without falling.</summary>
        static void RideToTheEnd(TrackDefinition track, RiderState r, TuningSet t, in RiderTuning tune)
        {
            var path = r.PathId;
            var length = track.Shortcuts[path - 1].Path.Length;
            for (var i = 0; i < 1200; i++)
            {
                var full = RiderMotor.FullSteerRate(in r, in tune, t);
                var frame = track.SampleRider(r.PathId, r.S);
                var turn = frame.Curvature * RiderMotor.AlongSpeed(in r, frame.Curvature)
                    + (MathF.Atan2(-r.Lateral, 10f) - r.Heading) * 4f
                    + RiderMotor.AssistRate(in r, t) * r.Heading;
                var input = Throttle(full != 0f ? Math.Clamp(turn / full, -1f, 1f) : 0f);
                var lastS = r.S;
                var events = RiderMotor.Step(ref r, in input, in tune, t, track, Dt);
                Assert.AreEqual(MotorEvents.None, events & MotorEvents.FellOff, $"fell again at S {lastS:F1}");
                if ((events & MotorEvents.ExitedShortcut) != 0)
                {
                    Assert.AreEqual(0, r.PathId);
                    Assert.Greater(lastS, length - 2f, $"left the shortcut early, at S {lastS:F1} of {length:F1}");
                    return;
                }
                Assert.AreEqual(path, r.PathId, $"moved off the shortcut at S {lastS:F1}");
            }
            Assert.Fail("never reached the end");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void FallAt80Percent_RespawnsNearThatPoint_AndRidesOnToTheEnd(string id)
        {
            var track = Track(id);
            var t = new TuningSet();
            var tune = StatModel.Derive(default, Boards.Allround, t);
            var length = track.Shortcuts[0].Path.Length;

            var fall = FallOff(track, 0, 0.8f * length, t, in tune);
            var r = fall.Respawned;

            AssertSetDownStanding(in r, fall, t);
            Assert.That(r.S, Is.InRange(fall.FellAtS - RiderMotor.FallSetBack - 1e-3f, fall.FellAtS - 2f),
                "about 3 m short of the fall");
            Assert.AreEqual(track.GroundHeight(r.PathId, r.S), r.Height);
            RideToTheEnd(track, r, t, in tune);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void FallAtTheStart_RespawnsAtZero_OnTheShortcut_AndRidesOnToTheEnd(string id)
        {
            var track = Track(id);
            var t = new TuningSet();
            var tune = StatModel.Derive(default, Boards.Allround, t);

            var fall = FallOff(track, 0, 1f, t, in tune);
            var r = fall.Respawned;

            Assert.Less(fall.FellAtS, RiderMotor.FallSetBack);
            AssertSetDownStanding(in r, fall, t);
            Assert.AreEqual(0f, r.S, "the shortcut's start, not the main road");

            // Standing at the mouth, the opening and the soft edge leave the rider where they are.
            var still = r;
            var input = RiderInput.Neutral;
            for (var i = 0; i < 30; i++)
                RiderMotor.Step(ref still, in input, in tune, t, track, Dt);
            Assert.AreEqual(fall.PathId, still.PathId);
            Assert.AreEqual(0f, still.Lateral);

            RideToTheEnd(track, r, t, in tune);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Bots_RespawnOnTheShortcut_AndFinish(string id)
        {
            var track = Track(id);
            var shortcut = track.Shortcuts[0];
            var pushed = false;
            var fellAt = -1f;
            RiderState? respawned = null;
            var run = BalanceTests.Drive(track, default, Boards.Allround, BotProfile.For(BotDifficulty.Hard), sim =>
            {
                ref readonly var r = ref sim.Rider(0);
                foreach (var e in sim.EventsThisTick)
                {
                    if (e.Type == SimEventType.FellOff) fellAt = r.S;
                    if (e.Type == SimEventType.Respawned) respawned = r;
                }
                if (pushed || r.PathId != 1 || r.S < 0.6f * shortcut.Path.Length) return;
                // Shoved off the far edge.
                sim.EditRider(0).Lateral = shortcut.Side * (track.SampleRider(1, r.S).HalfWidth + 0.3f);
                pushed = true;
            });

            Assert.IsTrue(pushed);
            Assert.AreEqual(1, run.Count(SimEventType.FellOff));
            Assert.IsTrue(respawned.HasValue);
            var back = respawned.Value;
            TestContext.WriteLine($"{id}: fell at S {fellAt:F1}, set down at S {back.S:F1}, finished in {run.Seconds:F2} s");
            Assert.AreEqual(1, back.PathId);
            Assert.AreEqual(0f, back.Lateral);
            Assert.That(back.S, Is.InRange(fellAt - RiderMotor.FallSetBack - 1e-3f, fellAt - 2f));
            Assert.AreEqual(track.Laps * track.Shortcuts.Count, run.Count(SimEventType.EnteredShortcut),
                "no second way into that shortcut");
        }
    }
}
