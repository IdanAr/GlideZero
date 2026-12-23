using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>The walls along the main road, open where a shortcut's road crosses its edge.</summary>
    static class TrackWalls
    {
        public const float WallHeight = 1f;
        const float NeonWidth = 0.3f;
        // How finely the edges of the wall openings are found.
        const float GapScan = 0.25f;
        // Around the opening, only the opening decides where the wall stands.
        const float MouthMargin = 1f;

        public static void Build(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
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
            // In the simulation's own terms, so the wall opens exactly where its road is.
            var frame = track.Main.Sample(s);
            var point = frame.Position + frame.Right * (side * frame.HalfWidth);
            foreach (var shortcut in track.Shortcuts)
            {
                if (side == shortcut.Side)
                {
                    if (shortcut.InOpening(s)) return true;
                    if (NearMouth(track, shortcut, s)) continue;
                }
                if (shortcut.OnRoad(point)) return true;
            }
            return false;
        }

        static bool NearMouth(TrackDefinition track, Shortcut shortcut, float s)
        {
            var along = Mathf.Repeat(s - shortcut.OpeningStartS + MouthMargin, track.LapLength);
            return along <= shortcut.OpeningLength + 2f * MouthMargin;
        }

        /// <summary>The flat neon strip along the top of a wall.</summary>
        public static (Vector3 left, Vector3 right) Cap(TrackPath path, float s, float side)
        {
            var lateral = side * path.Sample(s).HalfWidth;
            var up = Vector3.up * (WallHeight + 0.01f);
            return (Point(path, s, lateral - NeonWidth * 0.5f) + up, Point(path, s, lateral + NeonWidth * 0.5f) + up);
        }
    }
}
