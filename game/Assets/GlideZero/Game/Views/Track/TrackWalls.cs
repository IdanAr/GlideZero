using System.Collections.Generic;
using GlideZero.Simulation;
using UnityEngine;
using static GlideZero.Game.Views.TrackShapes;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// The barriers along the main road, open where a shortcut's road crosses its edge. They
    /// stand wholly outside the road, and at night a neon tube runs along their tops.
    /// </summary>
    static class TrackWalls
    {
        const float Height = 1f;
        internal const float Thickness = 0.8f;
        const float Bevel = 0.2f;
        const float NeonWidth = 0.34f;
        const float NeonHeight = 0.12f;
        // One padded block of each colour.
        const float PictureMetres = 4f;
        // How finely the edges of the wall openings are found.
        const float GapScan = 0.25f;

        // Across the picture: up the inner face, over the cap and down the outer face.
        static readonly float[] ProfilePicture = { 0f, 0.3f, 0.4f, 0.6f, 0.7f, 1f };
        static readonly Rect Plain = new Rect(0.02f, 0.25f, 0f, 0f);

        public static void Build(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var openings = new WallOpenings(track);
            var repeats = WholeRepeats(track.LapLength, PictureMetres);
            foreach (var side in new[] { -1f, 1f })
            {
                var segments = Segments(track, openings, side);
                Vector3[] Wall(float s) => WallProfile(track.Main, openings, side, s);
                Vector3[] Neon(float s) => NeonProfile(track.Main, openings, side, s);

                var wall = AddMesh(parent, side < 0f ? "Left" : "Right", assets, look.Wall,
                    mesh => Extrude(mesh, segments, Wall, side, repeats));
                if (!look.IsNight) continue;
                AddMesh(wall.transform, "NeonEdge", assets, side < 0f ? look.NeonLeft : look.NeonEdge,
                    mesh => Extrude(mesh, segments, Neon, side, repeats));
            }
        }

        delegate Vector3[] Profile(float s);

        /// <summary>Pulls a six-point outline along the segments, and closes it at both ends of each run.</summary>
        static void Extrude(MeshData mesh, List<(float a, float b)> segments, Profile profile, float side, float repeats)
        {
            for (var i = 0; i < segments.Count; i++)
            {
                var (a, b) = segments[i];
                var from = profile(a);
                var to = profile(b);
                for (var k = 1; k < from.Length; k++)
                {
                    var u0 = ProfilePicture[k - 1];
                    var u1 = ProfilePicture[k];
                    // Ordered so that every face looks out of the wall.
                    if (side > 0f)
                        mesh.Quad(from[k - 1], from[k], to[k - 1], to[k], Rect.MinMaxRect(u0, a * repeats, u1, b * repeats));
                    else
                        mesh.Quad(from[k], from[k - 1], to[k], to[k - 1], Rect.MinMaxRect(u1, a * repeats, u0, b * repeats));
                }
                if (i == 0 || segments[i - 1].b < a - 0.001f) Close(mesh, from, side > 0f);
                if (i == segments.Count - 1 || segments[i + 1].a > b + 0.001f) Close(mesh, to, side < 0f);
            }
        }

        static void Close(MeshData mesh, Vector3[] outline, bool innerIsLeft)
        {
            for (var k = 0; k < 2; k++)
            {
                var inner = outline[k];
                var outer = outline[5 - k];
                var innerUp = outline[k + 1];
                var outerUp = outline[4 - k];
                if (innerIsLeft) mesh.Quad(inner, outer, innerUp, outerUp, Plain);
                else mesh.Quad(outer, inner, outerUp, innerUp, Plain);
            }
        }

        static Vector3[] WallProfile(TrackPath path, WallOpenings openings, float side, float s)
        {
            var thickness = Mathf.Max(openings.Thickness(side, s, Thickness), 0.01f);
            var bevel = Mathf.Min(Bevel, thickness * 0.5f);
            var edge = path.Sample(s).HalfWidth;
            Vector3 At(float outward, float height) => Point(path, s, side * (edge + outward)) + Vector3.up * height;
            return new[]
            {
                At(0f, 0f), At(0f, Height - bevel), At(bevel, Height),
                At(thickness - bevel, Height), At(thickness, Height - bevel), At(thickness, 0f)
            };
        }

        static Vector3[] NeonProfile(TrackPath path, WallOpenings openings, float side, float s)
        {
            var thickness = Mathf.Max(openings.Thickness(side, s, Thickness), 0.01f);
            var half = Mathf.Min(NeonWidth, thickness) * 0.5f;
            var middle = path.Sample(s).HalfWidth + thickness * 0.5f;
            Vector3 At(float outward, float height) =>
                Point(path, s, side * (middle + outward)) + Vector3.up * (Height + height);
            return new[]
            {
                At(-half, 0f), At(-half, NeonHeight * 0.5f), At(-half * 0.6f, NeonHeight),
                At(half * 0.6f, NeonHeight), At(half, NeonHeight * 0.5f), At(half, 0f)
            };
        }

        /// <summary>The stretches of one edge that carry a wall, at most a row long.</summary>
        static List<(float a, float b)> Segments(TrackDefinition track, WallOpenings openings, float side)
        {
            var length = track.LapLength;
            var marks = Steps(0f, length, RowSpacing);
            var wasBlocked = openings.Blocked(side, 0f);
            var wasThick = openings.Thickness(side, 0f, Thickness);
            var scan = Steps(0f, length, GapScan);
            for (var i = 1; i < scan.Count; i++)
            {
                var blocked = openings.Blocked(side, scan[i]);
                var thick = openings.Thickness(side, scan[i], Thickness);
                if (blocked != wasBlocked || thick != wasThick)
                {
                    marks.Add(scan[i - 1]);
                    marks.Add(scan[i]);
                }
                wasBlocked = blocked;
                wasThick = thick;
            }
            marks.Sort();

            var segments = new List<(float, float)>();
            var a = marks[0];
            for (var i = 1; i < marks.Count; i++)
            {
                var b = marks[i];
                if (b - a < 0.001f) continue;
                if (!openings.Blocked(side, a) && !openings.Blocked(side, b) && !openings.Blocked(side, (a + b) * 0.5f))
                    segments.Add((a, b));
                a = b;
            }
            return segments;
        }
    }
}
