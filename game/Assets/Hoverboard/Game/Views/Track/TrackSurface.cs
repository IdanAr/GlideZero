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
        const float StartLineLength = 1.5f;
        // Below the main road, so the two don't z-fight where they overlap.
        const float ShortcutDrop = 0.02f;

        public static void Road(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var rows = Steps(0f, track.LapLength, RowSpacing);
            rows.RemoveAt(rows.Count - 1);
            AddStrip(parent, "Road", assets, look.Road, rows, s => Across(track.Main, s, 0f), loop: true);
        }

        public static void Ramps(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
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

        public static void Pads(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.BoostPads.Count; i++)
            {
                var pad = track.BoostPads[i];
                AddStrip(parent, "Pad" + i, assets, look.Pad, Steps(pad.S, pad.S + pad.Length, FineSpacing), s =>
                    (Point(track.Main, s, pad.LateralMin) + Vector3.up * PadLift,
                        Point(track.Main, s, pad.LateralMax) + Vector3.up * PadLift));
            }
        }

        public static void StartLine(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            // White, and at night dim enough to stay out of the bloom.
            var paint = assets.Own(ViewMaterials.Lit("StartLine",
                ViewMaterials.Hex(look.IsNight ? "#C8C8E0" : "#FFFFFF")));
            var half = StartLineLength * 0.5f;
            AddStrip(parent, "StartLine", assets, paint, Steps(-half, half, FineSpacing),
                s => Across(track.Main, s, StartLineLift));
        }

        public static void Shortcuts(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var shortcut = track.Shortcuts[i];
                var path = shortcut.Path;
                var group = Group(parent, "Shortcut" + i);
                var rows = Steps(0f, path.Length, RowSpacing);
                AddStrip(group, "Road", assets, look.Road, rows, s => Across(path, s, -ShortcutDrop));
                if (!shortcut.HasWalls) continue;

                var up = Vector3.up * TrackWalls.WallHeight;
                AddStrip(group, "Left", assets, look.Wall, rows,
                    s => (Edge(path, s, -1f) + up, Edge(path, s, -1f)));
                AddStrip(group, "Right", assets, look.Wall, rows,
                    s => (Edge(path, s, 1f), Edge(path, s, 1f) + up));
                if (!look.IsNight) continue;
                AddStrip(group, "LeftNeonEdge", assets, look.NeonEdge, rows, s => TrackWalls.Cap(path, s, -1f));
                AddStrip(group, "RightNeonEdge", assets, look.NeonEdge, rows, s => TrackWalls.Cap(path, s, 1f));
            }
        }
    }
}
