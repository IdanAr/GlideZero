using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The street track's rules: hairpins to drift, rows with a way through, nothing unfair after a boost.</summary>
    public class BackAlleysTests
    {
        const float RowLength = 3f;
        const float LeastGap = 6f;

        static readonly TrackDefinition Track = TrackLibrary.BackAlleys();

        static TrackFrame At(float s) => Track.Main.Sample(s);

        /// <summary>Metres on along the lap from one place to the next.</summary>
        static float Ahead(float from, float to) => (to - from + Track.LapLength) % Track.LapLength;

        static IEnumerable<TrackObstacle> Solid => Track.Obstacles.Where(o => !o.IsFlat);

        /// <summary>Bends, as (start, end, degrees, radius): stretches that keep turning one way.</summary>
        static List<(float from, float to, float degrees, float radius)> Bends()
        {
            var bends = new List<(float, float, float, float)>();
            var from = -1f;
            var turned = 0f;
            for (var s = 0f; s <= Track.LapLength; s += 0.5f)
            {
                var curvature = At(s).Curvature;
                var turning = MathF.Abs(curvature) > 0.015f;
                if (from >= 0f && (!turning || curvature * turned < 0f))
                {
                    bends.Add((from, s, turned * 180f / MathF.PI, 1f / MathF.Abs(At((from + s) / 2f).Curvature)));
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

        [Test]
        public void ItIsAStreetTrack()
        {
            Assert.AreEqual("alleys", Track.Id);
            Assert.AreEqual("Back Alleys", Track.DisplayName);
            Assert.AreEqual(RidingRules.Street, Track.Rules);
            Assert.AreEqual(RidingRules.Street, Track.WithLaps(1).Rules);
            Assert.AreEqual(RidingRules.Classic, TrackLibrary.SkyPark().Rules);
            Assert.IsFalse(Track.IsNight);
            Assert.AreEqual(3, Track.Laps);
            Assert.IsEmpty(Track.ItemBoxes);
            Assert.IsEmpty(Track.Shortcuts);
            Assert.AreEqual(1, Track.Ramps.Count);
        }

        [Test]
        public void Lap_IsAbout900Metres() => Assert.That(Track.LapLength, Is.InRange(850f, 950f));

        [Test]
        public void Width_IsEightToTen_AndEases()
        {
            for (var s = 0f; s < Track.LapLength; s += 1f)
            {
                Assert.That(At(s).HalfWidth, Is.InRange(7.99f, 10.01f), $"at {s}");
                Assert.Less(MathF.Abs(At(s + 1f).HalfWidth - At(s).HalfWidth), 0.3f, $"at {s}");
            }
        }

        [Test]
        public void FirstBend_HasIce()
        {
            var bend = Bends()[0];
            var ice = Track.Obstacles.Where(o => o.Kind == ObstacleKind.Ice).ToList();
            Assert.IsNotEmpty(ice);
            Assert.That(ice[0].S, Is.InRange(bend.from, bend.to));
        }

        [Test]
        public void TwoHairpins_InARow()
        {
            var bends = Bends();
            var at = bends.FindIndex(b => MathF.Abs(b.degrees) >= 150f);
            Assert.GreaterOrEqual(at, 0);
            foreach (var bend in new[] { bends[at], bends[at + 1] })
            {
                Assert.GreaterOrEqual(MathF.Abs(bend.degrees), 150f);
                Assert.LessOrEqual(bend.radius, 14f);
            }
        }

        [Test]
        public void RoadsNeverMeet()
        {
            for (var a = 0f; a < Track.LapLength; a += 2f)
                for (var b = a + 2f; b < Track.LapLength; b += 2f)
                {
                    var along = MathF.Min(b - a, Track.LapLength - (b - a));
                    // Round a hairpin the road is close to itself, but never on itself.
                    if (along < 40f) continue;
                    var apart = (At(a).Position - At(b).Position).Length();
                    Assert.Greater(apart, At(a).HalfWidth + At(b).HalfWidth + 3f, $"{a} and {b}");
                }
        }

        [Test]
        public void EveryRow_LeavesAGap()
        {
            foreach (var first in Solid)
            {
                var half = Track.Main.Sample(first.S).HalfWidth;
                var row = Solid.Where(o => MathF.Abs(Track.AlongFrom(first.S, o.S)) <= RowLength).OrderBy(o => o.Lateral);
                var edge = -half;
                var widest = 0f;
                foreach (var o in row)
                {
                    Assert.LessOrEqual(MathF.Abs(o.Lateral) + o.HalfWidth, half + 0.01f, $"{o.Kind} at {o.S} is on the road");
                    widest = MathF.Max(widest, o.Lateral - o.HalfWidth - edge);
                    edge = MathF.Max(edge, o.Lateral + o.HalfWidth);
                }
                Assert.GreaterOrEqual(MathF.Max(widest, half - edge), LeastGap, $"row at {first.S}");
            }
        }

        [Test]
        public void NoRow_SoonAfterABoostOrTheRamp()
        {
            var ends = Track.BoostPads.Select(p => p.S + p.Length).Concat(Track.Ramps.Select(r => r.SLip));
            foreach (var end in ends)
                foreach (var o in Track.Obstacles)
                    Assert.Greater(Ahead(end, o.S - o.HalfLength), 60f, $"{o.Kind} at {o.S} after {end}");
        }

        [Test]
        public void Grid_IsClear()
        {
            var last = Track.GridSlot(1).s;
            foreach (var o in Track.Obstacles)
                Assert.Greater(MathF.Abs(Track.AlongFrom(last, o.S)) - o.HalfLength, 25f, $"{o.Kind} at {o.S}");
        }

        [Test]
        public void Ramp_LandsOnTheStraight()
        {
            var t = TuningSet.Street();
            var ramp = Track.Ramps[0];
            foreach (var speed in new[] { 20f, 24f, 30f })
            {
                var land = ramp.SLip + speed * MathF.Cos(ramp.LaunchAngleDeg * MathF.PI / 180f)
                    * RampMath.Airtime(speed, ramp, t.Gravity);
                for (var s = ramp.SStart; s <= land + 5f; s += 1f)
                    Assert.Less(MathF.Abs(At(s).Curvature), 0.01f, $"{speed} m/s lands at {land}: {s} bends");
            }
        }

        [Test]
        public void HasEveryKindOfObstacle_ThatStandsStill()
        {
            foreach (var kind in new[] { ObstacleKind.Barrel, ObstacleKind.TyreStack, ObstacleKind.ConcreteBlock,
                         ObstacleKind.Puddle, ObstacleKind.Ice })
                Assert.IsTrue(Track.Obstacles.Any(o => o.Kind == kind), kind.ToString());
        }

        [Test]
        public void Rules_NameTheirTuning()
        {
            Assert.IsTrue(TuningSet.For(RidingRules.Classic).EqualsDefaults());
            Assert.IsTrue(TuningSet.For(RidingRules.Street).KickDrift);
            Assert.IsFalse(TuningSet.For(RidingRules.Street).EqualsDefaults());
            Assert.IsTrue(TuningSet.For(RidingRules.Street).EqualsDefaults(RidingRules.Street));
        }
    }
}
