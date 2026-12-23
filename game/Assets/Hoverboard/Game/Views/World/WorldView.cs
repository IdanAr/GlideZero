using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>Everything round a track: land, water and scenery. It goes when the track does.</summary>
    static class WorldView
    {
        public static void Build(Transform track, TrackDefinition definition, WorldLook look)
        {
            var world = TrackShapes.Group(track, "World");
            var assets = world.gameObject.AddComponent<GeneratedAssets>();
            GroundBuilder.Build(world, assets, definition, look);
            if (SceneryThemes.Of(definition) == SceneryThemes.Alley) AlleyWalls.Build(world, assets, definition);
            SceneryView.Build(world, assets, definition, look);
        }
    }
}
