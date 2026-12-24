using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The street track: narrow roads between sheds by day, ridden clockwise. A short start, a
    /// right bend with ice on its inside, two hairpins in a row, a stretch of barrels, a jump,
    /// a narrow gap, an S-bend, and a steeper jump on the way home.
    /// </summary>
    static class BackAlleys
    {
        const int Laps = 3;
        const float HalfWidth = 9f;
        const float NarrowHalfWidth = 8f;
        const float HairpinRadius = 13.5f;
        const float BarrelRadius = 0.6f;
        const float TyreRadius = 1f;

        public static TrackDefinition Build()
        {
            var lap = new TrackLayout();
            lap.Straight(38f);
            var firstBend = lap.Turn(32f, 90f);
            var toHairpin = lap.Straight(56f);
            lap.Turn(HairpinRadius, 180f);
            var between = lap.Straight(36f);
            lap.Turn(HairpinRadius, -180f);
            var barrels = lap.Straight(132f);
            lap.Turn(24f, 90f);
            var jump = lap.Straight(112f);
            lap.Turn(24f, 90f);
            var gap = lap.Stretch();
            var weave = lap.Turn(20f, -50f);
            lap.Turn(20f, 100f);
            lap.Turn(20f, -50f);
            lap.Turn(24f, 90f);
            var home = lap.Stretch();
            lap.HalfWidth(gap, NarrowHalfWidth);
            lap.HalfWidth(weave, HalfWidth);

            var o = new List<TrackObstacle>
            {
                // The short way round the bend is the slippery one.
                Flat(ObstacleKind.Ice, lap.At(firstBend, lap.LengthOf(firstBend) * 0.55f), 4.5f, 7f, 3f),
                // Room on the outside, where the hairpin is best begun.
                Barrel(lap.At(toHairpin, 28f), 4.2f),
                Tyres(lap.At(toHairpin, 28f), 6.6f),
                Flat(ObstacleKind.Puddle, lap.At(between, 25f), -4.5f, 5f, 3f),
            };
            Row(o, lap.At(barrels, 30f), -7f, -5f, -3f);
            Row(o, lap.At(barrels, 56f), 7f, 5f, 3f);
            Row(o, lap.At(barrels, 82f), -1.6f, 0f, 1.6f);
            Row(o, lap.At(barrels, 108f), 7f, 5f);
            var middle = lap.LengthOf(gap) * 0.5f;
            o.Add(Tyres(lap.At(gap, middle - 18f), 4f));
            o.Add(Block(lap.At(gap, middle + 12f), -5.7f));
            o.Add(Block(lap.At(gap, middle + 12f), 5.7f));
            o.Add(Flat(ObstacleKind.Puddle, lap.At(weave, 40f), 0f, 5f, 3f));

            // On the way to the barrels, and past the blocks: never where a jump or a boost ends.
            var boxes = new List<ItemBoxSlot>();
            TrackLibrary.Row(boxes, lap.At(barrels, 15f), 6f, 2f);
            TrackLibrary.Row(boxes, lap.At(gap, middle + 28f), 6f, 2f);

            return new TrackDefinition("alleys", "Back Alleys", false, lap.Build(HalfWidth), Laps,
                new[]
                {
                    new Ramp(lap.At(jump, 24f), lap.At(jump, 30f), 20f),
                    new Ramp(lap.At(home, 24f), lap.At(home, 32f), 25f),
                },
                new[]
                {
                    new BoostPad(lap.At(jump, 6f), 4f, -3f, 3f),
                    new BoostPad(lap.At(home, 6f), 4f, -3f, 3f),
                },
                boxes, new Shortcut[0], new[] { 113f, 121f, 132f }, o, RidingRules.Street, "alleys-2",
                TrackLevel.Medium, TrackWorld.Street);
        }

        static void Row(List<TrackObstacle> obstacles, float s, params float[] laterals)
        {
            foreach (var lateral in laterals) obstacles.Add(Barrel(s, lateral));
        }

        static TrackObstacle Barrel(float s, float lateral) =>
            new TrackObstacle(ObstacleKind.Barrel, s, lateral, BarrelRadius, BarrelRadius, 1.8f);

        static TrackObstacle Tyres(float s, float lateral) =>
            new TrackObstacle(ObstacleKind.TyreStack, s, lateral, TyreRadius, TyreRadius, 1.5f);

        static TrackObstacle Block(float s, float lateral) =>
            new TrackObstacle(ObstacleKind.ConcreteBlock, s, lateral, 0.8f, 2.3f, 1.6f);

        static TrackObstacle Flat(ObstacleKind kind, float s, float lateral, float halfLength, float halfWidth) =>
            new TrackObstacle(kind, s, lateral, halfLength, halfWidth, 0f);
    }
}
