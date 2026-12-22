using System;
using System.Collections.Generic;
using System.Numerics;

namespace Hoverboard.Simulation.Tests
{
    public static class TrackFixtures
    {
        const float PointSpacing = 5f;
        const float OvalRadius = 40f;
        const float OvalStraight = 200f;

        /// <summary>
        /// Two 200 m straights joined by two right-turning semicircles of radius 40 m.
        /// Starts at the origin heading +Z.
        /// </summary>
        public static TrackDefinition TestOval(bool withShortcut = false, bool withBoostPad = false,
            bool withItemBoxes = false)
        {
            var points = new List<Vector3>();
            var straightSteps = (int)(OvalStraight / PointSpacing);
            var arcSteps = (int)MathF.Ceiling(MathF.PI * OvalRadius / PointSpacing);

            // Each piece leaves out its end point, which the next piece starts with.
            for (var i = 0; i < straightSteps; i++)
                points.Add(new Vector3(0f, 0f, i * PointSpacing));
            for (var i = 0; i < arcSteps; i++)
            {
                var a = MathF.PI * i / arcSteps;
                points.Add(new Vector3(
                    OvalRadius * (1f - MathF.Cos(a)), 0f, OvalStraight + OvalRadius * MathF.Sin(a)));
            }
            for (var i = 0; i < straightSteps; i++)
                points.Add(new Vector3(2f * OvalRadius, 0f, OvalStraight - i * PointSpacing));
            for (var i = 0; i < arcSteps; i++)
            {
                var a = MathF.PI * i / arcSteps;
                points.Add(new Vector3(
                    OvalRadius * (1f + MathF.Cos(a)), 0f, -OvalRadius * MathF.Sin(a)));
            }

            var main = new TrackPath(points, Widths(points.Count, 8f), closed: true);

            var shortcuts = new List<Shortcut>();
            if (withShortcut) shortcuts.Add(OvalShortcut(main));

            return new TrackDefinition(
                "test-oval", "Test Oval", false, main, 3,
                new[] { new Ramp(104f, 110f, 25f) },
                withBoostPad ? new[] { new BoostPad(30f, 4f, -2f, 2f) } : new BoostPad[0],
                withItemBoxes ? new[] { new ItemBoxSlot(50f, 0f) } : new ItemBoxSlot[0],
                shortcuts,
                new[] { 110f, 125f, 140f });
        }

        /// <summary>A wall-less straight cut across the first curve.</summary>
        static Shortcut OvalShortcut(TrackPath main)
        {
            var entry = main.Sample(220f);
            var points = new[] { entry.Position + entry.Right * 5f, main.Sample(330f).Position };
            var path = new TrackPath(points, Widths(2, 3f), closed: false);
            return new Shortcut(main, path, 220f, 330f, 3f, 7f, false);
        }

        /// <summary>A half circle starting at the origin heading +Z.</summary>
        public static TrackPath Arc(float radius, bool turnRight, float halfWidth = 8f)
        {
            var steps = (int)MathF.Ceiling(MathF.PI * radius / PointSpacing);
            var side = turnRight ? 1f : -1f;
            var points = new List<Vector3>();
            for (var i = 0; i <= steps; i++)
            {
                var a = MathF.PI * i / steps;
                points.Add(new Vector3(side * radius * (1f - MathF.Cos(a)), 0f, radius * MathF.Sin(a)));
            }
            return new TrackPath(points, Widths(points.Count, halfWidth), closed: false);
        }

        /// <summary>A straight line from the origin along +Z.</summary>
        public static TrackPath Straight(float length, float halfWidth = 8f)
        {
            var points = new[] { Vector3.Zero, new Vector3(0f, 0f, length) };
            return new TrackPath(points, Widths(2, halfWidth), closed: false);
        }

        static float[] Widths(int count, float halfWidth)
        {
            var widths = new float[count];
            for (var i = 0; i < count; i++) widths[i] = halfWidth;
            return widths;
        }
    }
}
