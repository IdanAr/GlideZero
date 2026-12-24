using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>What is fair on every street track: roads apart, rows with a way through, clear landings and a clear grid.</summary>
    public class StreetTrackTests
    {
        const float RowLength = 3f;
        const float LeastGap = 6f;
        const int GridSlots = 6;
        /// <summary>Seconds of the race clock that hazards are watched for.</summary>
        const int Watched = 60;

        static IEnumerable<string> TrackIds =>
            TrackLibrary.All.Where(t => t.Rules == RidingRules.Street).Select(t => t.Id);

        static TrackDefinition Track(string id) => TrackLibrary.All.Single(t => t.Id == id);

        /// <summary>Metres on along the lap from one place to the next.</summary>
        static float Ahead(TrackDefinition t, float from, float to) => t.Main.Wrap(to - from);

        /// <summary>Where a jump at this speed comes down, on past the line if need be.</summary>
        static float Landing(Ramp ramp, float speed) =>
            ramp.SLip + speed * MathF.Cos(ramp.LaunchAngleDeg * MathF.PI / 180f)
                * RampMath.Airtime(speed, ramp, TuningSet.Street().Gravity);

        /// <summary>Bends, as (start, end, degrees, radius): stretches that keep turning one way.</summary>
        internal static List<(float from, float to, float degrees, float radius)> Bends(TrackDefinition track)
        {
            var bends = new List<(float, float, float, float)>();
            var from = -1f;
            var turned = 0f;
            for (var s = 0f; s <= track.LapLength; s += 0.5f)
            {
                var curvature = track.Main.Sample(s).Curvature;
                var turning = MathF.Abs(curvature) > 0.015f;
                if (from >= 0f && (!turning || curvature * turned < 0f))
                {
                    bends.Add((from, s, turned * 180f / MathF.PI,
                        1f / MathF.Abs(track.Main.Sample((from + s) / 2f).Curvature)));
                    from = -1f;
                }
                if (turning && from < 0f)
                {
                    from = s;
                    turned = 0f;
                }
                if (turning) turned += curvature * 0.5f;
            }
            return bends;
        }

        /// <summary>Past its mouth and before its way out, a shortcut is a road of its own: the main road's walls would stand across it.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Shortcuts_NeverCrossTheMainRoad(string id)
        {
            const float nearAnEnd = 40f;
            var track = Track(id);
            foreach (var shortcut in track.Shortcuts)
                for (var s = 0f; s <= shortcut.Path.Length; s += 2f)
                {
                    var on = shortcut.Path.Sample(s);
                    for (var m = 0f; m < track.LapLength; m += 2f)
                    {
                        if (MathF.Abs(track.AlongFrom(shortcut.EntryS, m)) < nearAnEnd && s < nearAnEnd) continue;
                        if (MathF.Abs(track.AlongFrom(shortcut.ExitS, m)) < nearAnEnd && s > shortcut.Path.Length - nearAnEnd) continue;
                        var road = track.Main.Sample(m);
                        var apart = (road.Position - on.Position).Length() - road.HalfWidth - on.HalfWidth;
                        Assert.GreaterOrEqual(apart, 1f, $"{s} m along the shortcut from {shortcut.EntryS:F0}, by the road at {m}");
                    }
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void RoadsNeverMeet(string id)
        {
            var main = Track(id).Main;
            for (var a = 0f; a < main.Length; a += 2f)
                for (var b = a + 2f; b < main.Length; b += 2f)
                {
                    var along = MathF.Min(b - a, main.Length - (b - a));
                    // Round a hairpin the road is close to itself, but never on itself.
                    if (along < 40f) continue;
                    var (one, other) = (main.Sample(a), main.Sample(b));
                    Assert.Greater((one.Position - other.Position).Length(), one.HalfWidth + other.HalfWidth + 3f, $"{a} and {b}");
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void EveryRow_LeavesAGap(string id)
        {
            var track = Track(id);
            var solid = track.Obstacles.Where(o => !o.IsFlat).ToArray();
            foreach (var first in solid)
            {
                var half = track.Main.Sample(first.S).HalfWidth;
                var row = solid.Where(o => MathF.Abs(track.AlongFrom(first.S, o.S)) <= RowLength).ToArray();
                var moments = row.Any(o => o.IsTimed) ? Watched * 60 : 1;
                for (var i = 0; i < moments; i++)
                {
                    var now = i / 60f;
                    var edge = -half;
                    var widest = 0f;
                    foreach (var o in row.Where(o => o.IsOn(now)).Select(o => o.At(now)).OrderBy(o => o.Lateral))
                    {
                        Assert.LessOrEqual(MathF.Abs(o.Lateral) + o.HalfWidth, half + 0.01f, $"{o.Kind} at {o.S} is on the road");
                        widest = MathF.Max(widest, o.Lateral - o.HalfWidth - edge);
                        edge = MathF.Max(edge, o.Lateral + o.HalfWidth);
                    }
                    Assert.GreaterOrEqual(MathF.Max(widest, half - edge), LeastGap - 0.01f, $"row at {first.S}, {now} s");
                }
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void NoRow_SoonAfterABoostOrARamp(string id)
        {
            var track = Track(id);
            var ends = track.BoostPads.Select(p => p.S + p.Length).Concat(track.Ramps.Select(r => r.SLip));
            foreach (var end in ends)
                foreach (var o in track.Obstacles)
                    Assert.Greater(Ahead(track, end, o.S - o.HalfLength), 60f, $"{o.Kind} at {o.S} after {end}");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Grid_IsClear(string id)
        {
            var track = Track(id);
            for (var slot = 0; slot < GridSlots; slot++)
                foreach (var o in track.Obstacles)
                    Assert.Greater(MathF.Abs(track.AlongFrom(track.GridSlot(slot).s, o.S)) - o.HalfLength, 25f,
                        $"{o.Kind} at {o.S}, slot {slot}");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Ramps_LandOnStraights(string id)
        {
            var track = Track(id);
            Assert.IsNotEmpty(track.Ramps);
            foreach (var ramp in track.Ramps)
                foreach (var speed in new[] { 20f, 24f, 30f })
                {
                    var land = Landing(ramp, speed);
                    for (var s = ramp.SStart; s <= land + 5f; s += 1f)
                        Assert.Less(MathF.Abs(track.Main.Sample(s).Curvature), 0.01f,
                            $"the ramp at {ramp.SStart}, {speed} m/s, lands at {land}: {s} bends");
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Ramps_KeepOffTheLineAndTheGrid(string id)
        {
            var track = Track(id);
            for (var slot = 0; slot < GridSlots; slot++)
                Assert.AreEqual(0f, track.GroundHeight(0, track.GridSlot(slot).s), $"slot {slot}");
            foreach (var ramp in track.Ramps)
            {
                Assert.Less(ramp.SStart, ramp.SLip);
                Assert.Less(ramp.SLip, track.LapLength);
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcuts_AreClearOfTheLineAndTheLandings(string id)
        {
            var track = Track(id);
            foreach (var cut in track.Shortcuts)
            {
                foreach (var s in new[] { cut.EntryS, cut.ExitS })
                    Assert.Greater(MathF.Abs(track.AlongFrom(0f, s)), 25f, $"{s} is near the line");
                Assert.Less(Ahead(track, cut.EntryS, cut.ExitS), track.LapLength / 2f);
                foreach (var ramp in track.Ramps)
                {
                    var flight = Landing(ramp, 30f) + 5f - ramp.SStart;
                    Assert.Greater(Ahead(track, ramp.SStart, cut.OpeningStartS), flight, $"opening after the ramp at {ramp.SStart}");
                    Assert.Greater(Ahead(track, cut.OpeningStartS, ramp.SStart), cut.OpeningLength, $"ramp at {ramp.SStart} in the opening");
                }
            }
        }

        /// <summary>Beside other parts of the lap, a shortcut keeps as far away as any road does.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Shortcuts_NeverMeetOtherRoads(string id)
        {
            var track = Track(id);
            foreach (var cut in track.Shortcuts)
            {
                var span = Ahead(track, cut.EntryS, cut.ExitS);
                for (var s = 0f; s < cut.Path.Length; s += 2f)
                {
                    var on = cut.Path.Sample(s);
                    for (var m = 0f; m < track.LapLength; m += 2f)
                    {
                        // The corner it cuts, and the roads it leaves and joins, are its own.
                        if (Ahead(track, cut.EntryS - 40f, m) < span + 80f) continue;
                        var main = track.Main.Sample(m);
                        Assert.Greater((on.Position - main.Position).Length(), on.HalfWidth + main.HalfWidth + 3f, $"{s} and {m}");
                    }
                }
            }
        }
    }
}
