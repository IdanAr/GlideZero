using System;
using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>A board: an id, a display name and multipliers on the rider's derived tuning.</summary>
    public sealed class BoardDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public float MaxSpeedMul { get; }
        public float AccelMul { get; }
        public float GripMul { get; }
        public float LateralAccelMul { get; }

        public BoardDefinition(string id, string name, float maxSpeedMul, float accelMul,
            float gripMul, float lateralAccelMul)
        {
            Id = id;
            Name = name;
            MaxSpeedMul = maxSpeedMul;
            AccelMul = accelMul;
            GripMul = gripMul;
            LateralAccelMul = lateralAccelMul;
        }
    }

    /// <summary>The boards a rider can choose from. Each one trades something away.</summary>
    public static class Boards
    {
        public static BoardDefinition Allround { get; } =
            new BoardDefinition("allround", "Allround", 1f, 1f, 1f, 1f);

        public static BoardDefinition Rocket { get; } =
            new BoardDefinition("rocket", "Rocket", 1.027f, 0.91f, 0.86f, 0.92f);

        public static BoardDefinition Carver { get; } =
            new BoardDefinition("carver", "Carver", 0.987f, 1.02f, 1.20f, 1.12f);

        // Declared after the boards: static initialisers run in declaration order.
        public static IReadOnlyList<BoardDefinition> All { get; } =
            Array.AsReadOnly(new[] { Allround, Rocket, Carver });
    }
}
