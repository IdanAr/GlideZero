using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>What riders ride on: the road, its ramps, boost pads and shortcuts, and the start line.</summary>
    static class TrackSurface
    {
        const float PadLift = 0.04f;
        const float StartLineLift = 0.03f;
        const float StartLineLength = 3f;
        const float RoadPicture = 8f;
        const float PlankPicture = 4f;
        const float ArrowPicture = 4f;
        const float ChevronPicture = 2f;
        // The chequers' picture is two squares wide.
        const float CheckerPicture = 1.5f;
        // How far past the main road's edge the planks stay under it: a cell of their grid.
        const float PlankOverlap = 1.5f;
        const float PlankDip = 0.08f;
        const float EdgeWidth = 0.3f;
        const float EdgeHeight = 0.16f;
        // The rim of the ramp's picture, for the faces without arrows.
        static readonly Rect RampRim = new Rect(0.02f, 0.5f, 0f, 0f);
        // Below the main road, so the two don't z-fight where they overlap.
        const float ShortcutDrop = 0.02f;

        public static void Road(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            // The first row comes again at the end, where the picture has repeated a whole number of times.
            var repeats = WholeRepeats(track.LapLength, RoadPicture);
            AddStrip(parent, "Road", assets, look.Road, Steps(0f, track.LapLength, RowSpacing),
                s => Across(track.Main, s, 0f), s => s * repeats);
        }

        public static void Ramps(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ramp = track.Ramps[i];
                var rows = Steps(ramp.SStart, ramp.SLip, FineSpacing);
                var repeats = WholeRepeats(ramp.SLip - ramp.SStart, ArrowPicture);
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
                        mesh.Quad(topLeftA, topRightA, topLeftB, topRightB, Rect.MinMaxRect(
                            0f, (rows[k - 1] - ramp.SStart) * repeats, 1f, (rows[k] - ramp.SStart) * repeats));
                        mesh.Quad(footLeftA, topLeftA, footLeftB, topLeftB, RampRim);
                        mesh.Quad(topRightA, footRightA, topRightB, footRightB, RampRim);
                    }

                    var (footLeft, footRight) = Across(track.Main, ramp.SLip, 0f);
                    var (topLeft, topRight) = Top(ramp.SLip);
                    // The lip face looks down the track, at the landing side.
                    mesh.Quad(topLeft, topRight, footLeft, footRight, RampRim);
                });
            }
        }

        public static void Pads(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.BoostPads.Count; i++)
            {
                var pad = track.BoostPads[i];
                AddStrip(parent, "Pad" + i, assets, look.Pad, Steps(pad.S, pad.S + pad.Length, FineSpacing), s =>
                    (Point(track.Main, s, pad.LateralMin) + Vector3.up * PadLift,
                        Point(track.Main, s, pad.LateralMax) + Vector3.up * PadLift),
                    s => (s - pad.S) / ChevronPicture);
            }
        }

        public static void StartLine(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var half = StartLineLength * 0.5f;
            var width = 2f * track.Main.Sample(0f).HalfWidth;
            AddStrip(parent, "StartLine", assets, look.StartLine, Steps(-half, half, FineSpacing),
                s => Across(track.Main, s, StartLineLift), s => (s + half) / CheckerPicture,
                Mathf.Round(width / CheckerPicture));
        }

        public static void Shortcuts(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var path = track.Shortcuts[i].Path;
                var group = Group(parent, "Shortcut" + i);
                var road = new List<(Vector3 centre, float halfWidth)>();
                for (var s = 0f; s < track.LapLength; s += FineSpacing)
                    road.Add((Point(track.Main, s, 0f), track.Main.Sample(s).HalfWidth));
                AddMesh(group, "Road", assets, look.Planks, mesh => Planks(mesh, road, path));
                AddMesh(group, "Edges", assets, look.PlankEdge, mesh => RaisedEdges(mesh, road, path));
            }
        }

        /// <summary>
        /// A grid fine enough to dip under the main road where the two overlap. They slope
        /// differently, so the planks would otherwise show through it in places.
        /// </summary>
        static void Planks(MeshData mesh, List<(Vector3 centre, float halfWidth)> road, TrackPath path)
        {
            var rows = Steps(0f, path.Length, FineSpacing);
            var columns = Mathf.CeilToInt(2f * path.Sample(0f).HalfWidth / FineSpacing);
            foreach (var s in rows)
                for (var c = 0; c <= columns; c++)
                {
                    var across = (float)c / columns;
                    var point = Point(path, s, (2f * across - 1f) * path.Sample(s).HalfWidth) + Vector3.down * ShortcutDrop;
                    if (Under(road, point, PlankOverlap, out var height)) point.y = Mathf.Min(point.y, height - PlankDip);
                    mesh.Vertices.Add(point);
                    mesh.Uvs.Add(new Vector2(across, s / PlankPicture));
                }
            for (var k = 0; k < rows.Count - 1; k++)
                for (var c = 0; c < columns; c++)
                {
                    var a = k * (columns + 1) + c;
                    var b = a + columns + 1;
                    mesh.Triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        /// <summary>Whether a point, seen from above, is on the main road or this close beside it, and how high that is.</summary>
        static bool Under(List<(Vector3 centre, float halfWidth)> road, Vector3 point, float beside, out float height)
        {
            var nearest = float.MaxValue;
            var reach = 0f;
            height = 0f;
            foreach (var (centre, halfWidth) in road)
            {
                var distance = new Vector2(point.x - centre.x, point.z - centre.z).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                reach = halfWidth + beside;
                height = centre.y;
            }
            return nearest < reach * reach;
        }

        /// <summary>A low strip along both edges of a shortcut, except where it lies over the main road.</summary>
        static void RaisedEdges(MeshData mesh, List<(Vector3 centre, float halfWidth)> road, TrackPath path)
        {
            bool OnMain(Vector3 point) => Under(road, point, 0f, out _);

            var rows = Steps(0f, path.Length, FineSpacing);
            foreach (var side in new[] { -1f, 1f })
                for (var k = 1; k < rows.Count; k++)
                {
                    var (innerA, outerA) = EdgeFeet(path, rows[k - 1], side);
                    var (innerB, outerB) = EdgeFeet(path, rows[k], side);
                    if (OnMain(innerA) || OnMain(outerA) || OnMain(innerB) || OnMain(outerB)) continue;

                    var up = Vector3.up * EdgeHeight;
                    var (leftA, rightA) = side > 0f ? (innerA, outerA) : (outerA, innerA);
                    var (leftB, rightB) = side > 0f ? (innerB, outerB) : (outerB, innerB);
                    mesh.Quad(leftA + up, rightA + up, leftB + up, rightB + up);
                    mesh.Quad(leftA, leftA + up, leftB, leftB + up);
                    mesh.Quad(rightA + up, rightA, rightB + up, rightB);
                    // Ends too: each piece is a closed block, so a run may stop anywhere.
                    mesh.Quad(leftA, rightA, leftA + up, rightA + up);
                    mesh.Quad(leftB + up, rightB + up, leftB, rightB);
                }
        }

        static (Vector3 inner, Vector3 outer) EdgeFeet(TrackPath path, float s, float side)
        {
            var edge = path.Sample(s).HalfWidth;
            var down = Vector3.down * ShortcutDrop;
            return (Point(path, s, side * (edge - EdgeWidth)) + down, Point(path, s, side * edge) + down);
        }
    }
}
