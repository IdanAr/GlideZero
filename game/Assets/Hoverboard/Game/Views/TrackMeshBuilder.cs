using System;
using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>Builds the stand-in meshes of a track from its simulation definition.</summary>
    public static class TrackMeshBuilder
    {
        const float RowSpacing = 2f;
        const float FineSpacing = 1f;
        const float WallHeight = 1f;
        const float NeonWidth = 0.3f;
        // How finely the edges of the wall openings are found.
        const float GapScan = 0.25f;
        // Around the opening, only the opening decides where the wall stands.
        const float MouthMargin = 1f;
        const float MouthClearance = Shortcut.MouthClearance;
        const float PadLift = 0.04f;
        const float StartLineLift = 0.03f;
        const float StartLineLength = 1.5f;
        // Below the main road, so the two don't z-fight where they overlap.
        const float ShortcutDrop = 0.02f;
        const float BoxHeight = 1f;
        const float BoxSize = 1f;
        const float BoostSignLead = 8f;

        /// <summary>Two points across the track at one distance along it.</summary>
        delegate (Vector3 left, Vector3 right) CrossSection(float s);

        public static TrackView Build(TrackDefinition track, WorldLook look)
        {
            var root = new GameObject(track.Id);
            var assets = root.AddComponent<GeneratedAssets>();
            var view = root.AddComponent<TrackView>();
            var parent = root.transform;

            var rows = Steps(0f, track.LapLength, RowSpacing);
            rows.RemoveAt(rows.Count - 1);
            AddStrip(parent, "Road", assets, look.Road, rows, s => Across(track.Main, s, 0f), loop: true);

            BuildWalls(Group(parent, "Walls"), assets, track, look);
            BuildRamps(Group(parent, "Ramps"), assets, track, look);
            BuildPads(Group(parent, "BoostPads"), assets, track, look);
            view.Init(BuildBoxes(Group(parent, "ItemBoxes"), track, look));
            BuildStartLine(parent, assets, track, look);
            BuildShortcuts(Group(parent, "Shortcuts"), assets, track, look);
            BuildSigns(Group(parent, "Signs"), track, look);
            return view;
        }

        static void BuildWalls(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var name = side < 0f ? "Left" : "Right";
                var segments = WallSegments(track, side);

                var wall = AddMesh(parent, name, assets, look.Wall, mesh =>
                {
                    foreach (var (a, b) in segments)
                    {
                        var footA = Edge(track.Main, a, side);
                        var footB = Edge(track.Main, b, side);
                        var up = Vector3.up * WallHeight;
                        // Ordered so that the normals point into the track.
                        if (side > 0f) mesh.Quad(footA, footA + up, footB, footB + up);
                        else mesh.Quad(footA + up, footA, footB + up, footB);
                    }
                });

                if (!look.IsNight) continue;
                AddMesh(wall.transform, "NeonEdge", assets, look.NeonEdge, mesh =>
                {
                    foreach (var (a, b) in segments)
                    {
                        var (leftA, rightA) = Cap(track.Main, a, side);
                        var (leftB, rightB) = Cap(track.Main, b, side);
                        mesh.Quad(leftA, rightA, leftB, rightB);
                    }
                });
            }
        }

        /// <summary>
        /// The stretches of one edge that carry a wall, at most a row long. A wall opens
        /// at a shortcut's gate and wherever the shortcut's road crosses the edge, which
        /// covers both its mouth and the place it rejoins.
        /// </summary>
        static List<(float a, float b)> WallSegments(TrackDefinition track, float side)
        {
            var length = track.LapLength;
            var marks = Steps(0f, length, RowSpacing);
            var wasBlocked = Blocked(track, side, 0f);
            var scan = Steps(0f, length, GapScan);
            for (var i = 1; i < scan.Count; i++)
            {
                var blocked = Blocked(track, side, scan[i]);
                if (blocked != wasBlocked)
                {
                    marks.Add(scan[i - 1]);
                    marks.Add(scan[i]);
                }
                wasBlocked = blocked;
            }
            marks.Sort();

            var segments = new List<(float, float)>();
            for (var i = 1; i < marks.Count; i++)
            {
                var a = marks[i - 1];
                var b = marks[i];
                if (b - a < 0.001f) continue;
                if (Blocked(track, side, a) || Blocked(track, side, b) || Blocked(track, side, (a + b) * 0.5f))
                    continue;
                segments.Add((a, b));
            }
            return segments;
        }

        /// <summary>
        /// The mouth is the shortcut's own opening, the stretch the simulation lets riders in
        /// over; elsewhere, such as where it rejoins, the wall opens where its road crosses.
        /// </summary>
        static bool Blocked(TrackDefinition track, float side, float s)
        {
            var point = Edge(track.Main, s, side);
            foreach (var shortcut in track.Shortcuts)
            {
                if (side == shortcut.Side)
                {
                    if (shortcut.InOpening(s)) return true;
                    if (NearMouth(track, shortcut, s)) continue;
                }
                if (OnRoad(shortcut.Path, point)) return true;
            }
            return false;
        }

        static bool NearMouth(TrackDefinition track, Shortcut shortcut, float s)
        {
            var along = Mathf.Repeat(s - shortcut.OpeningStartS + MouthMargin, track.LapLength);
            return along <= shortcut.OpeningLength + 2f * MouthMargin;
        }

        /// <summary>Whether a point lies on a path's road, seen from above.</summary>
        static bool OnRoad(TrackPath path, Vector3 point)
        {
            // Most of the lap is out of the path's reach, and walking it is slow.
            var start = path.Sample(0f);
            var reach = path.Length + start.HalfWidth + MouthClearance;
            if ((point - SimToUnity.ToUnity(start.Position)).sqrMagnitude > reach * reach) return false;

            var steps = Steps(0f, path.Length, FineSpacing);
            for (var i = 1; i < steps.Count; i++)
            {
                var from = SimToUnity.ToUnity(path.Sample(steps[i - 1]).Position);
                var frame = path.Sample(steps[i]);
                var along = SimToUnity.ToUnity(frame.Position) - from;
                var offset = point - from;
                along.y = 0f;
                offset.y = 0f;
                var t = Vector3.Dot(offset, along) / along.sqrMagnitude;
                // The road ends square: nothing past either end is on it.
                if ((t < 0f && i == 1) || (t > 1f && i == steps.Count - 1)) continue;
                if ((offset - along * Mathf.Clamp01(t)).magnitude < frame.HalfWidth + MouthClearance)
                    return true;
            }
            return false;
        }

        static void BuildRamps(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ramp = track.Ramps[i];
                var rows = Steps(ramp.SStart, ramp.SLip, FineSpacing);
                AddMesh(parent, "Ramp" + i, assets, look.Ramp, mesh =>
                {
                    (Vector3 left, Vector3 right) Top(float s)
                    {
                        var (left, right) = Across(track.Main, s, 0f);
                        var rise = Vector3.up * track.GroundHeight(0, s);
                        return (left + rise, right + rise);
                    }

                    for (var k = 1; k < rows.Count; k++)
                    {
                        var (footLeftA, footRightA) = Across(track.Main, rows[k - 1], 0f);
                        var (footLeftB, footRightB) = Across(track.Main, rows[k], 0f);
                        var (topLeftA, topRightA) = Top(rows[k - 1]);
                        var (topLeftB, topRightB) = Top(rows[k]);
                        mesh.Quad(topLeftA, topRightA, topLeftB, topRightB);
                        mesh.Quad(footLeftA, topLeftA, footLeftB, topLeftB);
                        mesh.Quad(topRightA, footRightA, topRightB, footRightB);
                    }

                    var (footLeft, footRight) = Across(track.Main, ramp.SLip, 0f);
                    var (topLeft, topRight) = Top(ramp.SLip);
                    // The lip face looks down the track, at the landing side.
                    mesh.Quad(topLeft, topRight, footLeft, footRight);
                });
            }
        }

        static void BuildPads(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.BoostPads.Count; i++)
            {
                var pad = track.BoostPads[i];
                AddStrip(parent, "Pad" + i, assets, look.Pad, Steps(pad.S, pad.S + pad.Length, FineSpacing), s =>
                    (Point(track.Main, s, pad.LateralMin) + Vector3.up * PadLift,
                        Point(track.Main, s, pad.LateralMax) + Vector3.up * PadLift));
            }
        }

        static GameObject[] BuildBoxes(Transform parent, TrackDefinition track, WorldLook look)
        {
            var boxes = new GameObject[track.ItemBoxes.Count];
            for (var i = 0; i < boxes.Length; i++)
            {
                var slot = track.ItemBoxes[i];
                var box = new GameObject("Box" + i);
                box.transform.SetParent(parent, false);
                box.transform.position = Point(track.Main, slot.S, slot.Lateral) + Vector3.up * BoxHeight;
                box.transform.rotation = Facing(track.Main, slot.S);
                box.transform.localScale = Vector3.one * BoxSize;
                box.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                box.AddComponent<MeshRenderer>().sharedMaterial = look.Box;
                boxes[i] = box;
            }
            return boxes;
        }

        static void BuildStartLine(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            // White, and at night dim enough to stay out of the bloom.
            var paint = assets.Own(ViewMaterials.Lit("StartLine",
                ViewMaterials.Hex(look.IsNight ? "#C8C8E0" : "#FFFFFF")));
            var half = StartLineLength * 0.5f;
            AddStrip(parent, "StartLine", assets, paint, Steps(-half, half, FineSpacing),
                s => Across(track.Main, s, StartLineLift));
        }

        static void BuildShortcuts(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var shortcut = track.Shortcuts[i];
                var path = shortcut.Path;
                var group = Group(parent, "Shortcut" + i);
                var rows = Steps(0f, path.Length, RowSpacing);
                AddStrip(group, "Road", assets, look.Road, rows, s => Across(path, s, -ShortcutDrop));
                if (!shortcut.HasWalls) continue;

                var up = Vector3.up * WallHeight;
                AddStrip(group, "Left", assets, look.Wall, rows,
                    s => (Edge(path, s, -1f) + up, Edge(path, s, -1f)));
                AddStrip(group, "Right", assets, look.Wall, rows,
                    s => (Edge(path, s, 1f), Edge(path, s, 1f) + up));
                if (!look.IsNight) continue;
                AddStrip(group, "LeftNeonEdge", assets, look.NeonEdge, rows, s => Cap(path, s, -1f));
                AddStrip(group, "RightNeonEdge", assets, look.NeonEdge, rows, s => Cap(path, s, 1f));
            }
        }

        static void BuildSigns(Transform parent, TrackDefinition track, WorldLook look)
        {
            var trackColor = ViewMaterials.Hex(look.IsNight ? "#00F0FF" : "#FF3D7F");
            AddSign(parent, "TrackName", track.DisplayName, trackColor, look.IsNight,
                Point(track.Main, 0f, 0f) + Vector3.up * 5f, Facing(track.Main, 0f), 3f);

            if (track.BoostPads.Count == 0) return;
            // Beside the road, clear of the track name above the start line.
            var s = track.BoostPads[0].S - BoostSignLead;
            var lateral = track.Main.Sample(s).HalfWidth + 2f;
            var boostColor = ViewMaterials.Hex(look.IsNight ? "#FF2BD6" : "#FF8A00");
            AddSign(parent, "Boost", "BOOST", boostColor, look.IsNight,
                Point(track.Main, s, lateral) + Vector3.up * 2.5f, Facing(track.Main, s), 2f);
        }

        static void AddSign(Transform parent, string name, string text, Color frame, bool night,
            Vector3 position, Quaternion rotation, float scale)
        {
            var sign = SignFactory.Create(text, frame, night);
            sign.name = name;
            sign.transform.SetParent(parent, false);
            sign.transform.SetPositionAndRotation(position, rotation);
            sign.transform.localScale = Vector3.one * scale;
        }

        static Vector3 Point(TrackPath path, float s, float lateral)
        {
            var frame = path.Sample(s);
            return SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * lateral;
        }

        /// <summary>A road edge: side is -1 for left and 1 for right.</summary>
        static Vector3 Edge(TrackPath path, float s, float side) => Point(path, s, side * path.Sample(s).HalfWidth);

        static (Vector3 left, Vector3 right) Across(TrackPath path, float s, float lift)
        {
            var up = Vector3.up * lift;
            return (Edge(path, s, -1f) + up, Edge(path, s, 1f) + up);
        }

        /// <summary>The flat neon strip along the top of a wall.</summary>
        static (Vector3 left, Vector3 right) Cap(TrackPath path, float s, float side)
        {
            var lateral = side * path.Sample(s).HalfWidth;
            var up = Vector3.up * (WallHeight + 0.01f);
            return (Point(path, s, lateral - NeonWidth * 0.5f) + up, Point(path, s, lateral + NeonWidth * 0.5f) + up);
        }

        static Quaternion Facing(TrackPath path, float s)
        {
            var forward = SimToUnity.ToUnity(path.Sample(s).Forward);
            forward.y = 0f;
            return Quaternion.LookRotation(forward);
        }

        /// <summary>Even steps from start to end, both included, none longer than spacing.</summary>
        static List<float> Steps(float start, float end, float spacing)
        {
            var count = Math.Max(1, Mathf.CeilToInt((end - start) / spacing));
            var steps = new List<float>(count + 1);
            for (var i = 0; i < count; i++) steps.Add(start + (end - start) * i / count);
            // Exactly, because GroundHeight drops to zero just past a ramp's lip.
            steps.Add(end);
            return steps;
        }

        static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>A surface through cross sections. Seen from above, left to right faces up.</summary>
        static void AddStrip(Transform parent, string name, GeneratedAssets assets, Material material,
            List<float> rows, CrossSection section, bool loop = false)
        {
            AddMesh(parent, name, assets, material, mesh =>
            {
                foreach (var s in rows)
                {
                    var (left, right) = section(s);
                    mesh.Vertices.Add(left);
                    mesh.Vertices.Add(right);
                }
                var spans = loop ? rows.Count : rows.Count - 1;
                for (var i = 0; i < spans; i++)
                {
                    var a = 2 * i;
                    var b = 2 * ((i + 1) % rows.Count);
                    mesh.Triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            });
        }

        static GameObject AddMesh(Transform parent, string name, GeneratedAssets assets, Material material,
            Action<MeshData> fill)
        {
            var data = new MeshData();
            fill(data);

            var mesh = assets.Own(new Mesh { name = name });
            if (data.Vertices.Count > ushort.MaxValue) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(data.Vertices);
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        sealed class MeshData
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();

            /// <summary>A flat-shaded quad from two cross sections: left and right at a, then at b.</summary>
            public void Quad(Vector3 leftA, Vector3 rightA, Vector3 leftB, Vector3 rightB)
            {
                var first = Vertices.Count;
                Vertices.Add(leftA);
                Vertices.Add(rightA);
                Vertices.Add(leftB);
                Vertices.Add(rightB);
                Triangles.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3 });
            }
        }
    }
}
