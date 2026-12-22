using System;
using System.Numerics;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    public class TrackTests
    {
        static readonly float Tan25 = MathF.Tan(25f * MathF.PI / 180f);

        static void AssertNear(Vector3 expected, Vector3 actual, float tolerance)
        {
            Assert.LessOrEqual(Vector3.Distance(expected, actual), tolerance,
                $"expected {expected}, got {actual}");
        }

        [Test]
        public void TestOval_Length_MatchesGeometry()
        {
            var expected = 400f + 2f * MathF.PI * 40f;
            Assert.AreEqual(expected, TrackFixtures.TestOval().LapLength, 0.01f * expected);
        }

        [Test]
        public void Sample_ClosedPath_WrapsAround()
        {
            var main = TrackFixtures.TestOval().Main;
            var length = main.Length;

            AssertNear(main.Sample(length - 1f).Position, main.Sample(-1f).Position, 0.01f);
            AssertNear(main.Sample(5f).Position, main.Sample(length + 5f).Position, 0.01f);
            AssertNear(main.Sample(5f).Position, main.Sample(3f * length + 5f).Position, 0.01f);
            AssertNear(main.Sample(length - 5f).Position, main.Sample(-2f * length - 5f).Position, 0.01f);
        }

        [Test]
        public void Sample_OpenPath_Clamps()
        {
            var path = TrackFixtures.Straight(100f);

            AssertNear(Vector3.Zero, path.Sample(-10f).Position, 1e-4f);
            AssertNear(new Vector3(0f, 0f, 100f), path.Sample(150f).Position, 1e-4f);
            Assert.AreEqual(0f, path.Sample(50f).Curvature, 1e-6f);
            AssertNear(Vector3.UnitZ, path.Sample(100f).Forward, 1e-5f);
        }

        [Test]
        public void Sample_HalfWidth_IsLinearBetweenControlPoints()
        {
            var path = new TrackPath(
                new[] { Vector3.Zero, new Vector3(0f, 0f, 10f) }, new[] { 4f, 8f }, closed: false);

            Assert.AreEqual(4f, path.Sample(0f).HalfWidth, 1e-4f);
            Assert.AreEqual(5f, path.Sample(2.5f).HalfWidth, 1e-4f);
            Assert.AreEqual(8f, path.Sample(10f).HalfWidth, 1e-4f);
        }

        [Test]
        public void Frame_IsOrthonormal()
        {
            var main = TrackFixtures.TestOval().Main;
            for (var i = 0; i < 50; i++)
            {
                var frame = main.Sample(main.Length * i / 50f);

                Assert.AreEqual(1f, frame.Forward.Length(), 1e-3f);
                Assert.AreEqual(1f, frame.Right.Length(), 1e-3f);
                Assert.AreEqual(1f, frame.Up.Length(), 1e-3f);
                Assert.AreEqual(0f, Vector3.Dot(frame.Forward, frame.Right), 1e-3f);
                Assert.AreEqual(0f, Vector3.Dot(frame.Forward, frame.Up), 1e-3f);
                Assert.AreEqual(0f, Vector3.Dot(frame.Right, frame.Up), 1e-3f);
            }
        }

        [Test]
        public void Right_PointsToPositiveX_WhenHeadingPositiveZ()
        {
            AssertNear(Vector3.UnitX, TrackFixtures.Straight(100f).Sample(50f).Right, 1e-4f);
        }

        [Test]
        public void Curvature_RightTurn_IsPositiveInverseRadius()
        {
            var arc = TrackFixtures.Arc(40f, turnRight: true);
            Assert.AreEqual(1f / 40f, arc.Sample(arc.Length / 2f).Curvature, 0.05f / 40f);
        }

        [Test]
        public void Curvature_LeftTurn_IsNegative()
        {
            var arc = TrackFixtures.Arc(40f, turnRight: false);
            Assert.AreEqual(-1f / 40f, arc.Sample(arc.Length / 2f).Curvature, 0.05f / 40f);
        }

        [Test]
        public void GroundHeight_RisesAlongRamp_ZeroElsewhere()
        {
            var oval = TrackFixtures.TestOval();

            Assert.AreEqual(3f * Tan25, oval.GroundHeight(0, 107f), 1e-4f);
            Assert.AreEqual(oval.Ramps[0].LipHeight, oval.GroundHeight(0, 110f), 1e-4f);
            Assert.AreEqual(0f, oval.GroundHeight(0, 111f));
            Assert.AreEqual(0f, oval.GroundHeight(0, 50f));
            Assert.AreEqual(3f * Tan25, oval.GroundHeight(0, oval.LapLength + 107f), 1e-3f);
        }

        [Test]
        public void GroundHeight_OnShortcut_IsZero()
        {
            var oval = TrackFixtures.TestOval(withShortcut: true);
            Assert.AreEqual(0f, oval.GroundHeight(1, 107f));
        }

        [Test]
        public void SampleRider_PicksMainOrShortcut()
        {
            var oval = TrackFixtures.TestOval(withShortcut: true);

            AssertNear(oval.Main.Sample(50f).Position, oval.SampleRider(0, 50f).Position, 1e-4f);
            AssertNear(oval.Shortcuts[0].Path.Sample(20f).Position, oval.SampleRider(1, 20f).Position, 1e-4f);
            Assert.AreEqual(3f, oval.SampleRider(1, 20f).HalfWidth, 1e-4f);
        }

        [Test]
        public void MainEquivalentS_OnShortcut_Interpolates()
        {
            var oval = TrackFixtures.TestOval(withShortcut: true);
            var length = oval.Shortcuts[0].Path.Length;

            Assert.AreEqual(220f, oval.MainEquivalentS(1, 0f), 0.01f);
            Assert.AreEqual(275f, oval.MainEquivalentS(1, length / 2f), 0.01f);
            Assert.AreEqual(330f, oval.MainEquivalentS(1, length), 0.01f);
        }

        [Test]
        public void MainEquivalentS_ShortcutAcrossLine_Wraps()
        {
            var oval = TrackFixtures.TestOval();
            var lap = oval.LapLength;
            var path = TrackFixtures.Straight(40f);
            var across = new Shortcut(oval.Main, path, lap - 20f, 30f, 3f, 7f, false);
            var track = new TrackDefinition(
                oval.Id, oval.DisplayName, oval.IsNight, oval.Main, oval.Laps,
                oval.Ramps, oval.BoostPads, oval.ItemBoxes, new[] { across }, oval.MedalSeconds);

            // The span is 50 m forward: 20 m to the line and 30 m past it.
            Assert.AreEqual(lap - 10f, track.MainEquivalentS(1, 8f), 0.01f);
            Assert.AreEqual(5f, track.MainEquivalentS(1, 20f), 0.01f);
        }

        [Test]
        public void GridSlot_RowsAndColumns()
        {
            var oval = TrackFixtures.TestOval();

            void Check(int index, float lateral, float behind)
            {
                var slot = oval.GridSlot(index);
                Assert.AreEqual(lateral, slot.lateral, 1e-4f, $"slot {index} lateral");
                Assert.AreEqual(behind, slot.distanceBehindLine, 1e-4f, $"slot {index} behind");
                Assert.AreEqual(oval.LapLength - behind, slot.s, 1e-3f, $"slot {index} s");
            }

            Check(0, -2.5f, 6f);
            Check(1, 2.5f, 6f);
            Check(2, -2.5f, 11f);
            Check(5, 2.5f, 16f);
        }

        [Test]
        public void WithLaps_ReturnsCopyWithNewLapCount_OriginalUnchanged()
        {
            var oval = TrackFixtures.TestOval(withShortcut: true);
            var copy = oval.WithLaps(5);

            Assert.AreNotSame(oval, copy);
            Assert.AreEqual(5, copy.Laps);
            Assert.AreEqual(3, oval.Laps);
            Assert.AreSame(oval.Main, copy.Main);
            Assert.AreSame(oval.Ramps, copy.Ramps);
            Assert.AreSame(oval.Shortcuts, copy.Shortcuts);
            Assert.AreEqual(oval.Id, copy.Id);
        }
    }
}
