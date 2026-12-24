using System;
using System.Collections.Generic;
using System.Numerics;

namespace GlideZero.Simulation
{
    /// <summary>The tracks of the game. Each call builds a fresh definition.</summary>
    public static class TrackLibrary
    {
        const int Laps = 3;
        /// <summary>Degrees a curved cut turns off the main path as it leaves, and as it joins again.</summary>
        const float CutLeaveDeg = 12f;
        const float CutJoinDeg = 12f;

        /// <summary>
        /// A bright theme park by day, ridden clockwise. Off the line it swings right onto
        /// the first jump, snakes through the gardens and turns onto the long avenue with the
        /// big jump, climbing gently to the hairpin by the coaster. A small kicker out of the
        /// hairpin leads to the long west straight back down to the lake, where a wall-less cut
        /// curves across the lawn inside the last corner.
        /// </summary>
        public static TrackDefinition SkyPark()
        {
            const float halfWidth = 9f;
            var lap = new TrackLayout();
            var start = lap.Straight(50f);
            lap.Turn(40f, 90f);
            var east = lap.Straight(46f);
            lap.Turn(18f, -62f);
            lap.Turn(18f, 124f);
            lap.Turn(18f, -62f);
            var gardens = lap.Stretch();
            lap.Turn(34f, 90f);
            var avenue = lap.Straight(256f, height: 3f);
            lap.Turn(19f, 90f);
            lap.Turn(18f, 90f);
            var back = lap.Straight(40f);
            lap.Turn(18f, -90f);
            var west = lap.Straight(163f, height: 0f);
            lap.Turn(46f, 90f);
            var home = lap.Stretch();

            var main = lap.Build(halfWidth);
            var ramps = new[]
            {
                RampAt(lap.At(east, 20f), 6f, 25f),
                RampAt(lap.At(avenue, 65f), 8f, 35f),
                RampAt(lap.At(back, 2f), 4f, 15f),
            };
            var pads = new[]
            {
                Pad(lap.At(start, 20f)),
                Pad(lap.At(gardens, 5f)),
                Pad(lap.At(west, 40f)),
            };
            var boxes = new List<ItemBoxSlot>();
            Row(boxes, lap.At(start, 50f), 6f, 2f);
            Row(boxes, lap.At(avenue, 236f), 6f, 2f);
            var shortcuts = new[]
            {
                Cut(main, lap.At(west, 123f), lap.At(home, 30f), 3.5f, 8f, 4f, CutLeaveDeg, CutJoinDeg),
            };

            // The reference driver's 108.48 s times 1.03, 1.10 and 1.20.
            return new TrackDefinition("skypark", "Sky Park", false, main, Laps,
                ramps, pads, boxes, shortcuts, new[] { 111.7f, 119.3f, 130.2f }, level: TrackLevel.Easy, world: TrackWorld.Sky);
        }

        /// <summary>
        /// A city block at night, ridden clockwise: narrower than Sky Park and busier, with
        /// tighter corners and shorter straights. A right-left jog off the line, a hairpin round
        /// the tower, a jump and a chicane onto the avenue with the big jump, which sinks into
        /// an underpass. A tight right throws the rider straight onto a small kicker, then a
        /// wall-less alley curves inside the next corner before a last left-right jog home.
        /// </summary>
        public static TrackDefinition NeonDistrict()
        {
            const float halfWidth = 7.5f;
            var lap = new TrackLayout();
            var start = lap.Straight(59f);
            lap.Turn(23f, 90f);
            lap.Stretch();
            lap.Turn(22f, -90f);
            var north = lap.Straight(36f);
            lap.Turn(21f, 90f);
            lap.Turn(20f, 90f);
            var down = lap.Straight(106f);
            lap.Turn(30f, -28f);
            lap.Turn(30f, 28f);
            var avenue = lap.Straight(200f, height: -3f);
            lap.Turn(14f, 90f);
            var west = lap.Straight(102f, height: 0f);
            lap.Turn(30f, 90f);
            var up = lap.Straight(50f);
            lap.Turn(23f, -90f);
            lap.Turn(22f, 90f);
            lap.Stretch();

            var main = lap.Build(halfWidth);
            var ramps = new[]
            {
                RampAt(lap.At(down, 15f), 6f, 25f),
                RampAt(lap.At(avenue, 36f), 8f, 35f),
                RampAt(lap.At(west, 2f), 4f, 15f),
            };
            var pads = new[]
            {
                Pad(lap.At(start, 20f)),
                Pad(lap.At(north, 10f)),
                Pad(lap.At(west, 72f)),
            };
            var boxes = new List<ItemBoxSlot>();
            Row(boxes, lap.At(start, 40f), 5.25f, 1.75f);
            Row(boxes, lap.At(avenue, 185f), 5.25f, 1.75f);
            var shortcuts = new[]
            {
                Cut(main, lap.At(west, 60f), lap.At(up, 30f), 3f, 7f, 3.5f, CutLeaveDeg, CutJoinDeg),
            };

            // The reference driver's 107.20 s times 1.03, 1.10 and 1.20.
            return new TrackDefinition("neon", "Neon District", true, main, Laps,
                ramps, pads, boxes, shortcuts, new[] { 110.4f, 117.9f, 128.6f }, level: TrackLevel.Medium, world: TrackWorld.Neon);
        }

        /// <summary>The tracks one can choose, from easy to hard. Neon District is no longer one of them.</summary>
        public static IReadOnlyList<TrackDefinition> All =>
            Array.AsReadOnly(new[] { SkyPark(), BackAlleys(), NeonCity() });

        /// <summary>Narrow streets full of obstacles, ridden by the street rules.</summary>
        public static TrackDefinition BackAlleys() => Simulation.BackAlleys.Build();

        /// <summary>A rainy city of bends, jumps, shortcuts and moving hazards, by the street rules.</summary>
        public static TrackDefinition NeonCity() => Simulation.NeonCity.Build();

        static Ramp RampAt(float sStart, float run, float angle) => new Ramp(sStart, sStart + run, angle);

        static BoostPad Pad(float s) => new BoostPad(s, 4f, -3f, 3f);

        /// <summary>Four boxes across: at ±outer and ±inner.</summary>
        internal static void Row(List<ItemBoxSlot> boxes, float s, float outer, float inner)
        {
            boxes.Add(new ItemBoxSlot(s, -outer));
            boxes.Add(new ItemBoxSlot(s, -inner));
            boxes.Add(new ItemBoxSlot(s, inner));
            boxes.Add(new ItemBoxSlot(s, outer));
        }

        /// <summary>How many points a curved cut is drawn through.</summary>
        const int CutPoints = 17;
        /// <summary>The length of a curved cut's end tangents, as a share of the distance between its ends.</summary>
        const float CutTangent = 1.0f;

        /// <summary>
        /// A wall-less cut from the middle of its gate at entryS to the main centreline at
        /// exitS. It curves gently: it leaves the main path turned toward the gate by
        /// leaveDeg, and joins it again turned the other way by joinDeg, so the corner it cuts
        /// is ridden as a long bend instead of two sharp kinks.
        /// </summary>
        internal static Shortcut Cut(TrackPath main, float entryS, float exitS, float gateMin, float gateMax,
            float halfWidth, float leaveDeg, float joinDeg)
        {
            var entry = main.Sample(entryS);
            var exit = main.Sample(exitS);
            var side = gateMin + gateMax < 0f ? -1f : 1f;
            var from = entry.Position + entry.Right * ((gateMin + gateMax) * 0.5f);
            var to = exit.Position;
            var leave = Turned(entry, side * leaveDeg);
            var join = Turned(exit, -side * joinDeg);
            var span = (to - from).Length() * CutTangent;

            var points = new Vector3[CutPoints];
            var widths = new float[CutPoints];
            for (var i = 0; i < CutPoints; i++)
            {
                var u = (float)i / (CutPoints - 1);
                var u2 = u * u;
                var u3 = u2 * u;
                points[i] = (2f * u3 - 3f * u2 + 1f) * from + (u3 - 2f * u2 + u) * span * leave
                    + (-2f * u3 + 3f * u2) * to + (u3 - u2) * span * join;
                widths[i] = halfWidth;
            }
            var path = new TrackPath(points, widths, closed: false);
            return new Shortcut(main, path, entryS, exitS, gateMin, gateMax, hasWalls: false);
        }

        /// <summary>The frame's forward turned right by degrees, about its up.</summary>
        static Vector3 Turned(TrackFrame frame, float degrees)
        {
            var a = degrees * MathF.PI / 180f;
            return Vector3.Normalize(frame.Forward * MathF.Cos(a) + frame.Right * MathF.Sin(a));
        }
    }
}
