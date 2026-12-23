using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// The land round a track: a shoulder along the road, gentle hills beyond, plazas of
    /// paving, and a lake under each shortcut.
    /// </summary>
    static class GroundBuilder
    {
        public const float CellSize = 2f;
        const float Reach = 84f;
        // The rim is stretched this far out, so that no edge of the land shows.
        const float Horizon = 1500f;

        const float RoadDrop = 0.15f;
        // Wider than a cell's diagonal, so no slope starts within a cell the road touches.
        const float Shoulder = 3f;
        const float SlopeEnd = 18f;
        const float LandLevel = -0.8f;
        const float HillHeight = 0.7f;

        const float LakeDepth = 3.7f;
        const float WaterDrop = 2.2f;
        const float ShoreStart = 3f;
        const float ShoreEnd = 6f;
        const float LakeReach = 5f;
        // Sand from the water up to here.
        const float ShoreHeight = 0.6f;
        const float LakeEnd = 14f;

        const float GrassMetres = 8f;
        const float PlazaEvery = 150f;
        const float PlazaRadius = 13f;
        const float PlazaOffset = 9f;
        const float LampEvery = 26f;
        const float LampOffset = 4f;
        const float LampRadius = 8f;

        /// <summary>The height of the land, water or not.</summary>
        public static float HeightAt(TrackDefinition track, float x, float z)
        {
            var map = RoadMap.Of(track);
            return HeightAt(map, map.Main.Nearest(x, z), x, z);
        }

        public static float WaterLevel(TrackDefinition track) => LakeFloor(RoadMap.Of(track)) + LakeDepth - WaterDrop;

        static float LakeFloor(RoadMap map)
        {
            var lowest = 0f;
            for (var i = 0; i < map.Shortcuts.Length; i++)
                lowest = i == 0 ? map.Shortcuts[i].LowestPoint : Mathf.Min(lowest, map.Shortcuts[i].LowestPoint);
            return lowest - LakeDepth;
        }

        static float HeightAt(RoadMap map, RoadMap.Place main, float x, float z)
        {
            var hills = HillHeight * Mathf.Sin(x * 0.061f + 1.3f) * Mathf.Sin(z * 0.047f);
            var land = Mathf.Lerp(main.Height - RoadDrop, LandLevel + hills, Smooth(Shoulder, SlopeEnd, main.Beyond));
            var lake = 0f;
            foreach (var shortcut in map.Shortcuts)
            {
                var near = shortcut.Nearest(x, z);
                lake = Mathf.Max(lake, 1f - Smooth(LakeReach, LakeEnd, near.Beyond));
                // Where it leaves and rejoins, a shortcut slopes unlike the main road beside it.
                if (near.Beyond < Shoulder) land = Mathf.Min(land, near.Height - RoadDrop);
            }
            var offRoad = Smooth(ShoreStart, ShoreEnd, main.Beyond);
            return Mathf.Lerp(land, LakeFloor(map), lake * offRoad);
        }

        public static void Build(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var map = RoadMap.Of(track);
            var area = map.Main.Area;
            var minX = Mathf.Floor((area.xMin - Reach) / CellSize) * CellSize;
            var minZ = Mathf.Floor((area.yMin - Reach) / CellSize) * CellSize;
            var columns = Mathf.CeilToInt((area.xMax + Reach - minX) / CellSize) + 1;
            var rows = Mathf.CeilToInt((area.yMax + Reach - minZ) / CellSize) + 1;

            var heights = new float[columns * rows];
            AddMesh(parent, "Ground", assets, look.Ground, mesh =>
            {
                for (var r = 0; r < rows; r++)
                    for (var c = 0; c < columns; c++)
                    {
                        var x = minX + c * CellSize;
                        var z = minZ + r * CellSize;
                        var main = map.Main.Nearest(x, z);
                        var height = HeightAt(map, main, x, z);
                        heights[r * columns + c] = height;
                        var outX = c == 0 ? -Horizon : c == columns - 1 ? Horizon : 0f;
                        var outZ = r == 0 ? -Horizon : r == rows - 1 ? Horizon : 0f;
                        mesh.Vertices.Add(new Vector3(x + outX, height, z + outZ));
                        mesh.Uvs.Add(new Vector2((x + outX) / GrassMetres, (z + outZ) / GrassMetres));
                        mesh.Colors.Add(Paint(track, look, main));
                    }
                Cells(mesh.Triangles, columns, rows, (_, __) => true);
            });

            var level = WaterLevel(track);
            look.Ground.SetFloat("_ShoreLevel", level + ShoreHeight);
            AddMesh(parent, "Water", assets, look.Water, mesh =>
            {
                var index = new int[columns * rows];
                bool Wet(int c, int r)
                {
                    var a = r * columns + c;
                    return Mathf.Min(Mathf.Min(heights[a], heights[a + 1]),
                        Mathf.Min(heights[a + columns], heights[a + columns + 1])) < level;
                }
                // Only the corners that wet cells use.
                for (var r = 0; r < rows - 1; r++)
                    for (var c = 0; c < columns - 1; c++)
                        if (Wet(c, r))
                            foreach (var at in new[] { r * columns + c, r * columns + c + 1, (r + 1) * columns + c, (r + 1) * columns + c + 1 })
                            {
                                if (index[at] != 0) continue;
                                mesh.Vertices.Add(new Vector3(minX + at % columns * CellSize, level, minZ + at / columns * CellSize));
                                mesh.Uvs.Add(Vector2.zero);
                                // How deep it is, for the foam along the shore.
                                mesh.Colors.Add(new Color(Mathf.Clamp01((level - heights[at]) / 1.5f + 0.5f), 0f, 0f));
                                index[at] = mesh.Vertices.Count;
                            }
                Cells(mesh.Triangles, columns, rows, Wet);
                for (var i = 0; i < mesh.Triangles.Count; i++) mesh.Triangles[i] = index[mesh.Triangles[i]] - 1;
            });
        }

        static void Cells(List<int> triangles, int columns, int rows, System.Func<int, int, bool> wanted)
        {
            for (var r = 0; r < rows - 1; r++)
                for (var c = 0; c < columns - 1; c++)
                {
                    if (!wanted(c, r)) continue;
                    var a = r * columns + c;
                    var b = a + columns;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
        }

        /// <summary>Red is how much paving lies here, half at its edge. The rest is light on the ground, at night.</summary>
        static Color Paint(TrackDefinition track, WorldLook look, RoadMap.Place at)
        {
            // Plazas beside the road, the first at the start line, on both sides by turns.
            var paving = Mathf.Max(Spot(track, at, PlazaEvery, PlazaOffset, true),
                Mathf.Repeat(at.S + PlazaRadius, track.LapLength) < 2f * PlazaRadius
                    ? Spot(track, at, track.LapLength, PlazaOffset, false) : -PlazaRadius);
            var red = Mathf.Clamp01(0.5f + paving / 8f);
            if (!look.IsNight) return new Color(red, 0f, 0f, 0f);

            var every = track.LapLength / Mathf.Round(track.LapLength / LampEvery);
            var along = Mathf.Repeat(at.S + every * 0.5f, every) - every * 0.5f;
            var distance = new Vector2(along, at.Beyond - LampOffset).magnitude;
            var light = Mathf.Clamp01(1f - distance / LampRadius);
            var lamp = at.Side < 0f ? look.LampLeft : look.LampRight;
            return new Color(red, lamp.r * light, lamp.g * light, lamp.b * light);
        }

        /// <summary>Metres inside a round spot that comes back every so often along the road; below zero outside.</summary>
        static float Spot(TrackDefinition track, RoadMap.Place at, float every, float offset, bool turns)
        {
            every = track.LapLength / Mathf.Max(1f, Mathf.Round(track.LapLength / every));
            var number = Mathf.Round(at.S / every);
            if (turns && (Mathf.RoundToInt(number) % 2 == 0) != at.Side > 0f) return -PlazaRadius;
            return PlazaRadius - new Vector2(at.S - number * every, at.Beyond - offset).magnitude;
        }

        static float Smooth(float from, float to, float value)
        {
            var t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
