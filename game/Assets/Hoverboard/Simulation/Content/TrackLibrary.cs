using System;
using System.Collections.Generic;

namespace Hoverboard.Simulation
{
    /// <summary>The tracks of the game. Each call builds a fresh definition.</summary>
    public static class TrackLibrary
    {
        const int Laps = 3;

        /// <summary>
        /// A bright theme park by day, ridden clockwise. Off the line it swings right onto
        /// the first jump, snakes through the gardens and turns onto the long avenue with the
        /// big jump, climbing gently to the hairpin by the coaster. A small kicker out of the
        /// hairpin leads to the long west straight back down to the lake, where a wall-less cut
        /// across the lawn saves the last corner.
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
                Cut(main, lap.At(west, 123f), lap.At(home, 30f), 3.5f, 8f, 4f),
            };

            // The reference driver's 108.67 s times 1.03, 1.10 and 1.20.
            return new TrackDefinition("skypark", "Sky Park", false, main, Laps,
                ramps, pads, boxes, shortcuts, new[] { 111.9f, 119.5f, 130.4f });
        }

        /// <summary>
        /// A city block at night, ridden clockwise: narrower than Sky Park and busier, with
        /// tighter corners and shorter straights. A right-left jog off the line, a hairpin round
        /// the tower, a jump and a chicane onto the avenue with the big jump, which sinks into
        /// an underpass. A tight right throws the rider straight onto a small kicker, then a
        /// wall-less alley cuts the next corner before a last left-right jog home.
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
                Cut(main, lap.At(west, 67f), lap.At(up, 25f), 3f, 7f, 3.5f),
            };

            // The reference driver's 109.15 s times 1.03, 1.10 and 1.20.
            return new TrackDefinition("neon", "Neon District", true, main, Laps,
                ramps, pads, boxes, shortcuts, new[] { 112.4f, 120.1f, 131.0f });
        }

        public static IReadOnlyList<TrackDefinition> All =>
            Array.AsReadOnly(new[] { SkyPark(), NeonDistrict() });

        static Ramp RampAt(float sStart, float run, float angle) => new Ramp(sStart, sStart + run, angle);

        static BoostPad Pad(float s) => new BoostPad(s, 4f, -3f, 3f);

        /// <summary>Four boxes across: at ±outer and ±inner.</summary>
        static void Row(List<ItemBoxSlot> boxes, float s, float outer, float inner)
        {
            boxes.Add(new ItemBoxSlot(s, -outer));
            boxes.Add(new ItemBoxSlot(s, -inner));
            boxes.Add(new ItemBoxSlot(s, inner));
            boxes.Add(new ItemBoxSlot(s, outer));
        }

        /// <summary>
        /// A straight wall-less cut from the middle of its gate at entryS to the main
        /// centreline at exitS.
        /// </summary>
        static Shortcut Cut(TrackPath main, float entryS, float exitS, float gateMin, float gateMax,
            float halfWidth)
        {
            var entry = main.Sample(entryS);
            var from = entry.Position + entry.Right * ((gateMin + gateMax) * 0.5f);
            var to = main.Sample(exitS).Position;
            var path = new TrackPath(new[] { from, to }, new[] { halfWidth, halfWidth }, closed: false);
            return new Shortcut(main, path, entryS, exitS, gateMin, gateMax, hasWalls: false);
        }
    }
}
