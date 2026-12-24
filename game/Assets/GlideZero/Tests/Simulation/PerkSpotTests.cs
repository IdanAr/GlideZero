using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>Where perks lie on the street tracks: boxes one can go for safely, and slicks one can always get past.</summary>
    public class PerkSpotTests
    {
        const float LandingRoom = 60f;
        const float OpenRoad = 3f;

        static readonly TuningSet T = TuningSet.Street();

        static IEnumerable<string> TrackIds =>
            TrackLibrary.All.Where(t => t.Rules == RidingRules.Street).Select(t => t.Id);

        static TrackDefinition Track(string id) => TrackLibrary.All.Single(t => t.Id == id);

        static float[] Rows(TrackDefinition track) => track.ItemBoxes.Select(b => b.S).Distinct().OrderBy(s => s).ToArray();

        static IEnumerable<float> Ends(TrackDefinition track) =>
            track.BoostPads.Select(p => p.S + p.Length).Concat(track.Ramps.Select(r => r.SLip));

        // Boxes

        [TestCase("alleys", 2)]
        [TestCase("neon-city", 3)]
        public void Rows_FourAcross_WithinTheRoad(string id, int count)
        {
            var track = Track(id);
            var rows = Rows(track);
            Assert.AreEqual(count, rows.Length);
            foreach (var s in rows)
            {
                CollectionAssert.AreEquivalent(new[] { -6f, -2f, 2f, 6f },
                    track.ItemBoxes.Where(b => b.S == s).Select(b => b.Lateral));
                Assert.GreaterOrEqual(track.Main.Sample(s).HalfWidth, 7f, $"at {s}");
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Rows_KeepClearOfEverythingElse(string id)
        {
            var track = Track(id);
            Assert.IsNotEmpty(Rows(track));
            foreach (var s in Rows(track))
            {
                foreach (var end in Ends(track))
                    Assert.Greater(track.Main.Wrap(s - end), LandingRoom, $"row {s} after {end}");
                foreach (var o in track.Obstacles)
                {
                    Assert.Greater(MathF.Abs(track.AlongFrom(s, o.S)) - o.HalfLength, 12f, $"row {s}, {o.Kind} at {o.S}");
                    if (o.IsTimed) Assert.Greater(track.Main.Wrap(o.S - s), 40f, $"row {s}, {o.Kind} at {o.S}");
                }
                Assert.Zero(track.GroundHeight(0, s));
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void FirstRow_ComesAfterTheStartHasSpreadOut(string id) =>
            Assert.Greater(Rows(Track(id)).First() / T.BaseMaxSpeed, 10f);

        [Test]
        public void EveryShortcut_SkipsOneRow()
        {
            var track = Track("neon-city");
            foreach (var shortcut in track.Shortcuts)
                Assert.AreEqual(1, Rows(track).Count(s => s > shortcut.EntryS && s < shortcut.ExitS));
        }

        [TestCaseSource(nameof(TrackIds))]
        public void TimeAttack_HasNoBoxes(string id)
        {
            var sim = new RaceSimulation(RaceHarness.Config(1, RaceMode.TimeAttack, Track(id), tuning: T));
            for (var i = 0; i < Track(id).ItemBoxes.Count; i++) Assert.IsFalse(sim.Items.BoxActive(i));
        }

        // Slicks

        [Test]
        public void Slick_LiesBehindItsUser_WhereTheRoadIsOpen()
        {
            var track = Track("alleys");
            foreach (var lateral in new[] { -5f, 0f, 3f })
                Assert.AreEqual(lateral, SlickSpot.Lateral(track, T, 0, 190f, lateral));
        }

        [Test]
        public void Slick_LiesAtTheEdge_WhereRidersLandOrTheRoadIsNarrow()
        {
            foreach (var track in TrackIds.Select(Track))
            {
                foreach (var end in Ends(track))
                    foreach (var on in new[] { 1f, 30f, 59f })
                    {
                        var s = track.Main.Wrap(end + on);
                        var edge = track.Main.Sample(s).HalfWidth - 1f;
                        Assert.AreEqual(edge, SlickSpot.Lateral(track, T, 0, s, 0.5f), 0.01f, $"{track.Id} {s}");
                        Assert.AreEqual(-edge, SlickSpot.Lateral(track, T, 0, s, -0.5f), 0.01f, $"{track.Id} {s}");
                    }
                for (var k = 0; k < track.Shortcuts.Count; k++)
                {
                    var edge = track.Shortcuts[k].Path.Sample(30f).HalfWidth - 1f;
                    Assert.AreEqual(edge, SlickSpot.Lateral(track, T, k + 1, 30f, 0.2f), 0.01f);
                    Assert.AreEqual(-edge, SlickSpot.Lateral(track, T, k + 1, 30f, -0.2f), 0.01f);
                }
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Slick_NeverClosesTheRoad(string id)
        {
            var track = Track(id);
            for (var path = 0; path <= track.Shortcuts.Count; path++)
            {
                var length = path == 0 ? track.LapLength : track.Shortcuts[path - 1].Path.Length;
                for (var s = 0f; s < length; s += 1f)
                {
                    var half = track.SampleRider(path, s).HalfWidth;
                    var beside = track.Obstacles.Where(o => path == 0 && !o.IsFlat
                        && MathF.Abs(track.AlongFrom(s, o.S)) <= o.HalfLength + T.PickupRadius).ToArray();
                    var timed = beside.Any(o => o.IsTimed);
                    foreach (var from in new[] { -half + 1f, 0f, half - 1f })
                    {
                        var at = SlickSpot.Lateral(track, T, path, s, from);
                        Assert.LessOrEqual(MathF.Abs(at), half - 1f + 0.001f, $"path {path} at {s}: off the road");
                        // Where nothing moves, one moment is like any other.
                        for (var time = 0f; time < (timed ? 6f : 0.1f); time += 0.25f)
                        {
                            var open = Open(beside, half - T.RiderHalfWidth, at, time);
                            if (open < OpenRoad - 0.06f)
                                Assert.Fail($"path {path} at {s}, from {from}, slick at {at}, {time} s: {open} m");
                        }
                    }
                }
            }
        }

        /// <summary>The widest stretch, in 5 cm steps, where the middle of a rider touches neither the slick nor an obstacle beside it.</summary>
        static float Open(TrackObstacle[] beside, float limit, float slick, float time)
        {
            var widest = 0f;
            var open = 0f;
            for (var x = -limit; x <= limit; x += 0.05f)
            {
                var free = MathF.Abs(x - slick) > T.PickupRadius;
                foreach (var o in beside)
                    free &= !o.IsOn(time) || MathF.Abs(x - o.At(time).Lateral) > o.HalfWidth + T.RiderHalfWidth;
                open = free ? open + 0.05f : 0f;
                widest = MathF.Max(widest, open);
            }
            return widest;
        }

        [Test]
        public void Dropping_UsesTheSpot()
        {
            var track = Track("alleys");
            var after = track.Ramps[0].SLip + 20f;
            var items = new ItemSystem(track, T, true);
            var riders = new[]
            {
                new RiderState { S = after, Lateral = 1f, FinishTick = -1, Trick = TrickAttempt.None, HeldItem = ItemType.Slick },
                new RiderState { S = 100f, FinishTick = -1, Trick = TrickAttempt.None },
            };
            var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            inputs[0].UseItem = true;
            var rng = new SimRandom(1);
            items.Step(riders, inputs, new[] { 0, 1 }, ref rng, SimConstants.Dt, new List<(ItemHit, int, int, ItemType)>());
            Assert.AreEqual(track.Main.Sample(after - 2f).HalfWidth - 1f, items.Hazards[0].Lateral, 0.01f);
        }
    }
}
