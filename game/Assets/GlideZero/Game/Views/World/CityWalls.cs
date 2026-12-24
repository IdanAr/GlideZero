using System.Collections.Generic;
using System.Runtime.CompilerServices;
using GlideZero.Game.Art;
using GlideZero.Game.Cameras;
using GlideZero.Simulation;
using UnityEngine;
using static GlideZero.Game.Views.TrackShapes;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// The rows of buildings along Neon city's road, with openings to look through. Each is as
    /// tall as it can be without hiding a rider, or the road ahead, from the race camera.
    /// </summary>
    static class CityWalls
    {
        public readonly struct Block
        {
            /// <summary>The middle of its foot, on the ground.</summary>
            public readonly Vector3 Middle;
            /// <summary>Forward is toward the road.</summary>
            public readonly Quaternion Facing;
            /// <summary>Along the road, up from the ground, and away from the road.</summary>
            public readonly Vector3 Size;
            public readonly bool HasMachines;
            /// <summary>Its place in the row: what it looks like follows from it.</summary>
            public readonly int Number;

            public Block(Vector3 middle, Quaternion facing, Vector3 size, bool hasMachines, int number)
            {
                Middle = middle;
                Facing = facing;
                Size = size;
                HasMachines = hasMachines;
                Number = number;
            }

            /// <summary>Circles that cover its ground, for whoever asks what is near.</summary>
            public IEnumerable<(Vector3 foot, float radius)> Rounds()
            {
                var columns = Mathf.RoundToInt(Size.x / BayMetres);
                for (var x = 0; x < columns; x++)
                    foreach (var z in new[] { -0.25f, 0.25f })
                        yield return (Middle + Facing * new Vector3((x + 0.5f) * BayMetres - Size.x * 0.5f, 0f, z * Size.z), RoundRadius);
            }
        }

        const float BayMetres = 4f;
        const float StoreyMetres = 3f;
        // The picture shows this much of a wall, both ways.
        const float PictureMetres = 12f;
        const float Depth = 8f;
        // Half the diagonal of a square of four metres.
        const float RoundRadius = 2.83f;
        // From the road's edge to a building's front: lamps, machines and shops stand between.
        const float Beyond = 9f;
        const float LeastBeyond = 7f;
        const float Parapet = 0.5f;
        const float ParapetWidth = 0.35f;
        // Of the road's edge, for what camera A sees over a roof.
        const float ClearOfRoad = 0.5f;
        // Into the ground, which isn't level under a building.
        const float Sunk = 1.5f;
        const float LightWidth = 0.3f;
        const float LightDepth = 0.12f;
        const float CyanGlow = 1.6f;
        // Any brighter and pink burns out to white.
        const float MagentaGlow = 0.9f;
        const float WindowGlow = 0.9f;
        const float OutlinePixels = 2f;
        const string Machines = "prop-city-roof";
        const float MachinesHeight = 3.5f;

        /// <summary>One stretch of a row: the buildings' widths. What is left of it is an opening.</summary>
        static readonly float[] Widths = { 12f, 8f, 12f };
        const float StretchMetres = 40f;
        static readonly int[] Storeys = { 3, 5, 2, 4, 6, 3, 5, 4 };

        static readonly ConditionalWeakTable<TrackPath, List<Block>> Known = new ConditionalWeakTable<TrackPath, List<Block>>();

        public static IReadOnlyList<Block> Blocks(TrackDefinition track)
        {
            if (!Known.TryGetValue(track.Main, out var blocks)) Known.Add(track.Main, blocks = Plan(track));
            return blocks;
        }

        static List<Block> Plan(TrackDefinition track)
        {
            var map = RoadMap.Of(track);
            var water = GroundBuilder.WaterLevel(track);
            var signs = new List<(Vector2 at, float radius)>(TrackSigns.Footprints(track));
            var blocks = new List<Block>();
            var stretches = Mathf.FloorToInt(track.LapLength / StretchMetres);
            var number = 0;
            // The ground that a metre of height hides, the way camera A looks.
            var start = SimToUnity.ToUnity(track.Main.Sample(0f).Forward);
            var quarter = CameraModes.QuarterView;
            var behindPerMetreUp = new Vector3(start.x, 0f, start.z).normalized * (quarter.Back / quarter.Up);
            foreach (var side in new[] { -1f, 1f })
                for (var i = 0; i < stretches; i++)
                {
                    // The two sides out of step, so that the openings don't face each other.
                    var s = track.LapLength * i / stretches + (side > 0f ? StretchMetres * 0.5f : 0f);
                    foreach (var width in Widths)
                    {
                        number++;
                        var at = Mathf.Repeat(s + width * 0.5f, track.LapLength);
                        s += width;
                        if (TryPlace(at, side, width, out var block)) blocks.Add(block);
                    }
                }
            return blocks;

            bool TryPlace(float s, float side, float width, out Block block)
            {
                var frame = track.Main.Sample(s);
                var middle = Point(track.Main, s, side * (frame.HalfWidth + Beyond + Depth * 0.5f));
                middle.y = GroundBuilder.HeightAt(track, middle.x, middle.z);
                var toRoad = SimToUnity.ToUnity(frame.Right) * -side;
                toRoad.y = 0f;
                var facing = Quaternion.LookRotation(toRoad);
                block = new Block(middle, facing, new Vector3(width, 0f, Depth), false, number);

                var top = float.MaxValue;
                foreach (var (foot, radius) in block.Rounds())
                {
                    if (map.Beyond(foot.x, foot.z) < radius + LeastBeyond - RoundRadius + 1f) return false;
                    if (!SceneryPlanner.Dry(track, foot, radius, water)) return false;
                    foreach (var (at, reach) in signs)
                        if (Vector2.Distance(at, new Vector2(foot.x, foot.z)) < reach + radius) return false;
                    top = Mathf.Min(top, SightLine.HighestTop(track, foot, radius));
                }
                foreach (var other in blocks)
                    if (Overlap(block, other)) return false;

                var wanted = Storeys[number * 5 % Storeys.Length];
                for (var storeys = wanted; storeys > 0; storeys--)
                {
                    var height = storeys * StoreyMetres + Parapet;
                    var machines = number % 2 == 0;
                    // Machines go on the roof only where there is room to see over them too.
                    if (machines && !Fits(height + MachinesHeight)) machines = false;
                    if (!Fits(height)) continue;
                    block = new Block(middle, facing, new Vector3(width, height, Depth), machines, number);
                    return true;
                }
                return false;

                bool Fits(float height)
                {
                    if (middle.y + height > top) return false;
                    if (HidesRoadFromCameraA(height)) return false;
                    foreach (var (foot, radius) in new Block(middle, facing, new Vector3(width, height, Depth), false, 0).Rounds())
                        if (SightLine.Blocks(track, foot, radius, height)) return false;
                    return true;
                }

                // Camera A never turns, so whatever a building hides from it is hidden on every lap.
                bool HidesRoadFromCameraA(float height)
                {
                    for (var up = height; up > 0f; up -= StoreyMetres)
                        for (var x = -0.5f; x <= 0.5f; x += 0.125f)
                            for (var z = -0.5f; z <= 0.5f; z += 0.25f)
                            {
                                var hidden = middle + facing * new Vector3(x * width, 0f, z * Depth) + behindPerMetreUp * up;
                                if (map.Beyond(hidden.x, hidden.z) < ClearOfRoad) return true;
                            }
                    return false;
                }
            }
        }

        /// <summary>Whether two buildings share any ground: no line along a wall of either parts them.</summary>
        static bool Overlap(in Block a, in Block b)
        {
            var between = b.Middle - a.Middle;
            if (new Vector2(between.x, between.z).magnitude > a.Size.x + b.Size.x) return false;
            foreach (var way in new[] { a.Facing * Vector3.right, a.Facing * Vector3.forward, b.Facing * Vector3.right, b.Facing * Vector3.forward })
                if (Mathf.Abs(Vector3.Dot(between, way)) > Reach(a, way) + Reach(b, way) - 0.02f) return false;
            return true;

            static float Reach(in Block block, Vector3 way) =>
                0.5f * (block.Size.x * Mathf.Abs(Vector3.Dot(block.Facing * Vector3.right, way))
                    + block.Size.z * Mathf.Abs(Vector3.Dot(block.Facing * Vector3.forward, way)));
        }

        /// <summary>The ground they take up, seen from above, for whoever builds beside them.</summary>
        public static IEnumerable<(Vector2 at, float radius)> Footprints(TrackDefinition track)
        {
            foreach (var block in Blocks(track))
                foreach (var (foot, radius) in block.Rounds())
                    yield return (new Vector2(foot.x, foot.z), radius);
        }

        /// <summary>What stands on their roofs, drawn with the rest of the scenery.</summary>
        public static IEnumerable<PropPlacement> OnRoofs(TrackDefinition track)
        {
            foreach (var block in Blocks(track))
                if (block.HasMachines)
                    yield return new PropPlacement(Machines, block.Middle + Vector3.up * (block.Size.y - Parapet),
                        block.Facing.eulerAngles.y + 90f * (block.Number % 4), 1f);
        }

        public static void Build(Transform world, GeneratedAssets assets, TrackDefinition track)
        {
            var library = ArtLibrary.Load();
            var parent = Group(world, "CityWalls");
            var blocks = Blocks(track);

            void Walls(string picture, int which)
            {
                var paint = assets.Own(ViewMaterials.LightUpNeon(ViewMaterials.Toon(picture, Color.white,
                    outlinePixels: OutlinePixels, map: library.Texture(picture)), WindowGlow));
                Inked(AddMesh(parent, picture, assets, paint, mesh =>
                {
                    foreach (var block in blocks)
                        if (block.Number % 2 == which) Sides(mesh, block);
                }));
            }

            Walls("facade-city-a", 0);
            Walls("facade-city-b", 1);
            AddMesh(parent, "Roofs", assets, assets.Own(ViewMaterials.Toon("Roofs", Color.white, map: library.Texture("yard-city"))), mesh =>
            {
                foreach (var block in blocks)
                {
                    var right = block.Facing * Vector3.right * (block.Size.x * 0.5f);
                    var front = block.Facing * Vector3.forward * (block.Size.z * 0.5f);
                    var roof = block.Middle + Vector3.up * (block.Size.y - Parapet);
                    mesh.Quad(roof - right - front, roof + right - front, roof - right + front, roof + right + front,
                        new Rect(0f, 0f, block.Size.x / 16f, block.Size.z / 16f));
                }
            });
            Inked(AddMesh(parent, "Parapets", assets,
                assets.Own(ViewMaterials.Toon("Parapets", ViewMaterials.Hex("#4A5678"), outlinePixels: OutlinePixels)), mesh =>
                {
                    foreach (var block in blocks)
                    {
                        var size = block.Size;
                        void Rim(float x, float z, float width, float depth) => mesh.Box(
                            block.Middle + block.Facing * new Vector3(x, size.y - Parapet, z), block.Facing, new Vector3(width, Parapet, depth));
                        foreach (var end in new[] { -0.5f, 0.5f })
                        {
                            Rim(0f, end * (size.z - ParapetWidth), size.x, ParapetWidth);
                            Rim(end * (size.x - ParapetWidth), 0f, ParapetWidth, size.z - 2f * ParapetWidth);
                        }
                    }
                }));
            Lights("CyanLights", "#35D6FF", CyanGlow, 0);
            Lights("MagentaLights", "#FF3FD2", MagentaGlow, 1);

            // A tube up the front of each building, and one along the roof of some.
            void Lights(string name, string colour, float glow, int which) =>
                AddMesh(parent, name, assets, assets.Own(ViewMaterials.Toon(name, ViewMaterials.Hex(colour), glow)), mesh =>
                {
                    foreach (var block in blocks)
                    {
                        if (block.Number / 2 % 2 != which) continue;
                        var size = block.Size;
                        var front = size.z * 0.5f + LightDepth * 0.5f;
                        var pier = (block.Number % 3 == 0 ? -0.5f : 0.5f) * size.x + (block.Number % 3 == 0 ? 0.4f : -0.4f);
                        mesh.Box(block.Middle + block.Facing * new Vector3(pier, 0.25f * size.y, front), block.Facing,
                            new Vector3(LightWidth, 0.65f * size.y, LightDepth));
                        if (block.Number % 3 != 1) continue;
                        mesh.Box(block.Middle + block.Facing * new Vector3(0f, size.y - Parapet, front), block.Facing,
                            new Vector3(size.x - 1f, LightWidth, LightDepth));
                    }
                });
        }

        static void Inked(GameObject made) => OutlineMesh.WriteSmoothNormals(made.GetComponent<MeshFilter>().sharedMesh);

        /// <summary>Four walls. Each starts at another window of the picture, so that no two look the same.</summary>
        static void Sides(MeshData mesh, in Block block)
        {
            var right = block.Facing * Vector3.right;
            var front = block.Facing * Vector3.forward;
            var foot = block.Middle;
            var (size, number) = (block.Size, block.Number);
            Side(front, size.z, size.x, 0);
            Side(-front, size.z, size.x, 1);
            Side(right, size.x, size.z, 2);
            Side(-right, size.x, size.z, 3);

            void Side(Vector3 outward, float deep, float wide, int turn)
            {
                // To the right for whoever looks at this wall.
                var along = Vector3.Cross(Vector3.up, -outward) * (wide * 0.5f);
                var face = foot + outward * (deep * 0.5f);
                var low = Vector3.down * Sunk;
                var high = Vector3.up * (size.y - Parapet);
                var left = (number * 7 + turn) % 3 * BayMetres / PictureMetres;
                var bottom = (number * 3 + turn) % 4 * StoreyMetres / PictureMetres;
                mesh.Quad(face - along + low, face + along + low, face - along + high, face + along + high,
                    Rect.MinMaxRect(left, bottom - Sunk / PictureMetres, left + wide / PictureMetres, bottom + high.y / PictureMetres));
            }
        }
    }
}
