using System;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>A street rider on Neon city's shortcuts: narrow, with no walls, and rideable by hand.</summary>
    public class StreetShortcutTests
    {
        static readonly TrackDefinition Track = TrackLibrary.NeonCity();

        static RaceSimulation Riding(int pathId, float s, float lateral, float speed)
        {
            var sim = new RaceSimulation(new RaceConfig
            {
                Track = Track, Mode = RaceMode.TimeAttack, Seed = 1, Tuning = TuningSet.Street(), Tricks = TrickCatalog.Default,
                Riders = new[] { new RiderEntry { Name = "You", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 } } },
            });
            var inputs = new RiderInput[1];
            while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
            ref var r = ref sim.EditRider(0);
            r.PathId = pathId;
            r.S = s;
            r.Progress = Track.MainEquivalentS(pathId, s);
            r.Lateral = lateral;
            r.Speed = speed;
            return sim;
        }

        [TestCase(0, 20f)]
        [TestCase(1, 20f)]
        [TestCase(0, 26f)]
        [TestCase(1, 26f)]
        public void StreetRider_RidesInAndOut(int gate, float speed)
        {
            var shortcut = Track.Shortcuts[gate];
            var middle = (shortcut.GateLateralMin + shortcut.GateLateralMax) / 2f;
            var sim = Riding(0, shortcut.EntryS - 10f, middle, speed);
            var inputs = new RiderInput[1];
            var entered = false;
            for (var i = 0; i < 60 * 12; i++)
            {
                ref readonly var r = ref sim.Rider(0);
                var past = r.PathId == 0 && entered ? Track.AlongFrom(shortcut.ExitS, r.S) : 0f;
                if (past > 20f) return;
                // Slipping back out at the mouth and going the long way round is not riding it.
                Assert.Greater(past, -10f, "back on the main road before the shortcut's end");
                // As a player steers: at the middle of the road ahead.
                var goal = r.PathId == 0 && !entered ? middle : 0f;
                inputs[0] = RiderInput.Neutral;
                inputs[0].Throttle = r.Speed < speed ? 1f : 0f;
                inputs[0].Steer = Math.Clamp((goal - r.Lateral) * 0.25f - r.Heading * 3f
                    + Track.SampleRider(r.PathId, r.S).Curvature * 20f, -1f, 1f);
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                {
                    if (e.Type == SimEventType.EnteredShortcut) entered = true;
                    Assert.AreNotEqual(SimEventType.Fell, e.Type);
                    Assert.AreNotEqual(SimEventType.FellOff, e.Type, $"at {sim.Rider(0).S:F0}");
                    Assert.AreNotEqual(SimEventType.WallHit, e.Type, $"at {sim.Rider(0).S:F0}");
                }
            }
            Assert.Fail(entered ? "never came out" : "never went in");
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FallingOffInADrift_PutsYouBack(int gate)
        {
            var side = Track.Shortcuts[gate].Side;
            var sim = Riding(gate + 1, 50f, 0f, 22f);
            var inputs = new RiderInput[1];
            var fell = false;
            var ended = false;
            var back = -1f;
            var from = 0f;
            for (var i = 0; i < 60 * 8; i++)
            {
                inputs[0] = RiderInput.Neutral;
                inputs[0].Throttle = 1f;
                if (!fell)
                {
                    // Kicks out away from the main road, and holds it.
                    inputs[0].Steer = side;
                    inputs[0].Brake = i == 0 ? 1f : 0f;
                }
                sim.Step(inputs);
                foreach (var e in sim.EventsThisTick)
                {
                    if (e.Type == SimEventType.FellOff) fell = true;
                    if (e.Type == SimEventType.DriftEnded)
                    {
                        ended = true;
                        Assert.AreEqual(0, e.Value, "no boost for falling off");
                    }
                    if (e.Type != SimEventType.Respawned) continue;
                    back = 0f;
                    from = sim.Rider(0).S;
                    Assert.AreEqual(gate + 1, sim.Rider(0).PathId);
                }
                if (back < 0f) continue;
                back += SimConstants.Dt;
                if (sim.Rider(0).PathId == gate + 1 && sim.Rider(0).S < from + 10f) continue;
                Assert.IsTrue(ended, "the drift ended");
                Assert.LessOrEqual(back, 3f);
                return;
            }
            Assert.Fail(fell ? "never rode on" : "never fell off");
        }
    }
}
