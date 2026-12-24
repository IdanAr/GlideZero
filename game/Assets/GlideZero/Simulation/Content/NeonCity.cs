using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The hard street track: a city at night in the rain, ridden clockwise. A jog and two
    /// hairpins climb out of the start and an avenue bends diagonally across the top, where the
    /// road swings out and back round the first shortcut. A long straight falls back down, and a
    /// wide swing out and back, with the second one inside it, leads home. Four jumps, and gates and
    /// barriers that keep time.
    /// </summary>
    static class NeonCity
    {
        const int Laps = 3;
        const float HalfWidth = 8f;
        /// <summary>A laser gate shuts one side of the road at a time, and its beam reaches this far past the middle.</summary>
        const float BeamReach = 2f;
        const float GatePeriod = 4f;
        const float GateOnSeconds = 1.5f;
        const float SliderTravel = 3.5f;
        const float SliderPeriod = 6f;

        public static TrackDefinition Build()
        {
            var lap = new TrackLayout();
            var start = lap.Straight(88f);
            lap.Turn(20f, 90f);
            var jog = lap.Straight(40f);
            lap.Turn(18f, -90f);
            var up = lap.Straight(40f);
            lap.Turn(14f, 180f);
            var between = lap.Straight(34f);
            lap.Turn(14f, -180f);
            var avenue = lap.Straight(60f);
            lap.Turn(20f, 90f);
            var top = lap.Stretch();
            lap.Turn(18f, 45f);
            var diagonal = lap.Straight(28f);
            lap.Turn(18f, 45f);
            var corner = lap.Straight(14f);
            lap.Turn(20f, -75f);
            lap.Straight(10f);
            lap.Turn(20f, 150f);
            var firstSwing = lap.Straight(10f);
            lap.Turn(20f, -75f);
            var down = lap.Straight(116f);
            lap.Turn(17f, 90f);
            lap.Straight(44f);
            lap.Turn(17f, -90f);
            lap.Straight(32f);
            lap.Turn(20f, 90f);
            var bottom = lap.Straight(34f);
            lap.Turn(22f, 70f);
            lap.Straight(10f);
            lap.Turn(22f, -70f);
            var square = lap.Straight(18f);
            lap.Turn(22f, -70f);
            var secondSwing = lap.Straight(10f);
            lap.Turn(22f, 70f);
            var last = lap.Straight(40f);
            lap.Turn(18f, 90f);
            var home = lap.Stretch();
            var main = lap.Build(HalfWidth);

            var o = new List<TrackObstacle>
            {
                new TrackObstacle(ObstacleKind.ConcreteBlock, lap.At(jog, 20f), 4.6f, 0.8f, 2.6f, 1.6f),
                Puddle(lap.At(between, 17f), 0f, 2.6f),
                Puddle(lap.At(diagonal, 17f), 3.5f, 2.6f),
                Puddle(lap.At(square, 9f), 3.5f, 2.4f),
                TrackObstacle.Slider(lap.At(up, 30f), 0f, SliderTravel, SliderPeriod, 0f),
                TrackObstacle.Slider(lap.At(top, 84f), 0f, SliderTravel, SliderPeriod, SliderPeriod / 2f),
            };
            Gate(o, lap.At(avenue, 36f), 0f);
            Gate(o, lap.At(down, 102f), 1f);

            // One on the avenue, and one in each swing: whoever takes a shortcut gives up a perk for it.
            var boxes = new List<ItemBoxSlot>();
            TrackLibrary.Row(boxes, lap.At(avenue, 52f), 6f, 2f);
            TrackLibrary.Row(boxes, lap.At(firstSwing, 5f), 6f, 2f);
            TrackLibrary.Row(boxes, lap.At(secondSwing, 5f), 6f, 2f);

            return new TrackDefinition("neon-city", "Neon City", true, main, Laps,
                new[]
                {
                    new Ramp(lap.At(start, 30f), lap.At(start, 34f), 15f),
                    new Ramp(lap.At(top, 14f), lap.At(top, 20f), 20f),
                    new Ramp(lap.At(down, 34f), lap.At(down, 40f), 20f),
                    new Ramp(lap.At(home, 14f), lap.At(home, 20f), 20f),
                },
                new[] { new BoostPad(lap.At(down, 22f), 4f, -3f, 3f) },
                boxes,
                new[]
                {
                    TrackLibrary.Cut(main, lap.At(corner, 7f), lap.At(down, 4f), 3f, 7f, 3.5f, 16f, 16f),
                    TrackLibrary.Cut(main, lap.At(bottom, 22f), lap.At(last, -8f), -7f, -3f, 3.5f, 14f, 35f),
                },
                new[] { 161f, 172f, 187f }, o, RidingRules.Street, null, TrackLevel.Hard, TrackWorld.Neon);
        }

        static TrackObstacle Puddle(float s, float lateral, float halfWidth) =>
            new TrackObstacle(ObstacleKind.Puddle, s, lateral, 5f, halfWidth, 0f);

        /// <summary>Two beams, half a period apart: at any moment one side of the road, or all of it, is open.</summary>
        static void Gate(List<TrackObstacle> obstacles, float s, float phase)
        {
            obstacles.Add(TrackObstacle.LaserBeam(s, -HalfWidth, BeamReach, GatePeriod, GateOnSeconds, phase));
            obstacles.Add(TrackObstacle.LaserBeam(s, -BeamReach, HalfWidth, GatePeriod, GateOnSeconds, phase + GatePeriod / 2f));
        }
    }
}
