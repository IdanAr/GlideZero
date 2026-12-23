using System;
using System.Collections.Generic;
using Hoverboard.Game.Art;
using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// The walls of Back Alleys: painted concrete, sheet metal and wire fences in turn, some way
    /// outside the barriers, with openings to look through. None crosses a road or the camera's sight.
    /// </summary>
    static class AlleyWalls
    {
        public enum Kind { PaintA, Metal, Fence, PaintB }

        /// <summary>A piece of wall. Left and right are as seen from the road.</summary>
        public readonly struct Panel
        {
            public readonly Kind Kind;
            public readonly Vector3 Left;
            public readonly Vector3 Right;
            /// <summary>Metres from the start of its stretch to its left end, for the picture.</summary>
            public readonly float From;

            public Panel(Kind kind, Vector3 left, Vector3 right, float from)
            {
                Kind = kind;
                Left = left;
                Right = right;
                From = from;
            }
        }

        public const float Height = 3.2f;
        public const float PanelMetres = 2f;
        // From the road's edge.
        const float Beyond = 7.6f;
        const float LeastBeyond = 6f;
        const int PanelsEach = 6;
        // One stretch in this many is left open.
        const int OpenEvery = 5;
        const int LeastPanels = 3;
        const float Thickness = 0.3f;
        const float CapHeight = 0.18f;
        const float CapWidth = 0.5f;
        // Into the ground, which isn't level between a panel's ends.
        const float Sunk = 0.4f;
        const float PaintMetres = 6f;
        const float MetalMetres = 8f;
        const float FenceBase = 0.5f;
        const float WireEvery = 0.4f;
        const float WireWidth = 0.035f;
        const float PostWidth = 0.12f;

        static readonly Kind[] Order = { Kind.PaintA, Kind.Metal, Kind.Fence, Kind.PaintB, Kind.Fence };

        public static IReadOnlyList<Panel> Panels(TrackDefinition track)
        {
            var map = RoadMap.Of(track);
            var signs = new List<(Vector2 at, float radius)>(TrackSigns.Footprints(track));
            var panels = new List<Panel>();
            var run = new List<Panel>();
            var stretch = PanelsEach * PanelMetres;
            foreach (var side in new[] { -1f, 1f })
            {
                var count = Mathf.FloorToInt(track.LapLength / stretch);
                for (var i = 0; i < count; i++)
                {
                    // The two sides out of step, so the road never runs between two of the same.
                    var turn = side < 0f ? i : i + 2;
                    if (turn % (OpenEvery + 1) == OpenEvery) continue;
                    var kind = Order[turn % Order.Length];
                    run.Clear();
                    for (var k = 0; k < PanelsEach; k++)
                    {
                        var s = track.LapLength * i / count + k * PanelMetres;
                        var a = Foot(track, s, side);
                        var b = Foot(track, s + PanelMetres, side);
                        // Seen from the road, the way riders go is to the right on its left side.
                        var panel = side < 0f
                            ? new Panel(kind, a, b, k * PanelMetres)
                            : new Panel(kind, b, a, (PanelsEach - 1 - k) * PanelMetres);
                        if (Fits(track, map, signs, panel)) run.Add(panel);
                        else Keep();
                    }
                    Keep();
                }
            }
            return panels;

            void Keep()
            {
                if (run.Count >= LeastPanels) panels.AddRange(run);
                run.Clear();
            }
        }

        static Vector3 Foot(TrackDefinition track, float s, float side)
        {
            var at = Point(track.Main, s, side * (track.Main.Sample(s).HalfWidth + Beyond));
            at.y = GroundBuilder.HeightAt(track, at.x, at.z);
            return at;
        }

        static bool Fits(TrackDefinition track, RoadMap map, List<(Vector2 at, float radius)> signs, in Panel panel)
        {
            // On the inside of a bend the pieces crowd together, or turn round.
            var length = Vector3.Distance(panel.Left, panel.Right);
            if (length < 0.5f * PanelMetres || length > 2f * PanelMetres) return false;
            foreach (var foot in new[] { panel.Left, panel.Right, (panel.Left + panel.Right) * 0.5f })
            {
                if (map.Beyond(foot.x, foot.z) < LeastBeyond) return false;
                if (SightLine.Blocks(track, foot, 0.2f, Height)) return false;
                foreach (var (at, radius) in signs)
                    if (Vector2.Distance(at, new Vector2(foot.x, foot.z)) < radius) return false;
            }
            return true;
        }

        /// <summary>The ground the walls take up, seen from above, for whoever builds beside them.</summary>
        public static IEnumerable<(Vector2 at, float radius)> Footprints(TrackDefinition track)
        {
            foreach (var panel in Panels(track))
                foreach (var along in new[] { 0.25f, 0.75f })
                {
                    var at = Vector3.Lerp(panel.Left, panel.Right, along);
                    yield return (new Vector2(at.x, at.z), 0.6f);
                }
        }

        public static void Build(Transform world, GeneratedAssets assets, TrackDefinition track)
        {
            var library = ArtLibrary.Load();
            var parent = Group(world, "AlleyWalls");
            var panels = Panels(track);
            Material Made(string name, string colour, string picture = null) => assets.Own(ViewMaterials.Toon(name,
                ViewMaterials.Hex(colour), map: picture == null ? null : library.Texture(picture)));

            void Walls(Kind kind, string picture, float metresWide, float metresHigh) =>
                AddMesh(parent, kind.ToString(), assets, Made(kind.ToString(), "#FFFFFF", picture), mesh =>
                {
                    foreach (var panel in panels)
                        if (panel.Kind == kind)
                            Slab(mesh, panel, 0f, Height, Thickness, 1f / metresWide, 1f / metresHigh);
                });

            Walls(Kind.PaintA, "graffiti-a", PaintMetres, Height);
            Walls(Kind.PaintB, "graffiti-b", PaintMetres, Height);
            Walls(Kind.Metal, "sheet-metal", MetalMetres, MetalMetres * 0.5f);
            AddMesh(parent, "Concrete", assets, Made("Concrete", "#A79F92"), mesh =>
            {
                foreach (var panel in panels)
                    if (panel.Kind == Kind.Fence) Slab(mesh, panel, 0f, FenceBase, Thickness, 0f, 0f);
                    else Slab(mesh, panel, Height, Height + CapHeight, CapWidth, 0f, 0f);
            });
            AddMesh(parent, "Posts", assets, Made("Posts", "#5B6472"), mesh =>
            {
                foreach (var panel in panels)
                {
                    if (panel.Kind != Kind.Fence) continue;
                    Slab(mesh, panel, Height - 0.1f, Height, PostWidth, 0f, 0f);
                    var facing = Quaternion.LookRotation(Flat(panel.Right - panel.Left));
                    foreach (var foot in new[] { panel.Left, panel.Right })
                        mesh.Box(foot, facing, new Vector3(PostWidth, Height, PostWidth));
                }
            });
            var wire = Made("Wire", "#8E99A8");
            AddMesh(parent, "Wire", assets, ViewMaterials.TwoSided(wire), mesh =>
            {
                foreach (var panel in panels)
                    if (panel.Kind == Kind.Fence) Wires(mesh, panel);
            });
        }

        static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z).normalized;

        /// <summary>A closed piece between two heights over the ground. Its front and back carry the picture.</summary>
        static void Slab(MeshData mesh, in Panel panel, float from, float to, float thickness, float acrossRepeats, float upRepeats)
        {
            var along = Flat(panel.Right - panel.Left);
            // Toward the road.
            var front = new Vector3(along.z, 0f, -along.x) * (thickness * 0.5f);
            var bottom = Vector3.up * (from > 0f ? from : -Sunk);
            var top = Vector3.up * to;
            var left = panel.Left;
            var right = panel.Right;
            var picture = Rect.MinMaxRect(panel.From * acrossRepeats, bottom.y * upRepeats,
                (panel.From + PanelMetres) * acrossRepeats, to * upRepeats);
            var plain = new Rect(picture.xMin, 0.02f, 0f, 0f);
            mesh.Quad(left + front + bottom, right + front + bottom, left + front + top, right + front + top, picture);
            mesh.Quad(right - front + bottom, left - front + bottom, right - front + top, left - front + top, picture);
            mesh.Quad(left + front + top, right + front + top, left - front + top, right - front + top, plain);
            mesh.Quad(left - front + bottom, left + front + bottom, left - front + top, left + front + top, plain);
            mesh.Quad(right + front + bottom, right - front + bottom, right + front + top, right - front + top, plain);
        }

        /// <summary>Two sets of wires across each other, cut off at the panel's edges.</summary>
        static void Wires(MeshData mesh, in Panel panel)
        {
            var width = Vector3.Distance(panel.Left, panel.Right);
            var low = FenceBase;
            var tall = Height - 0.1f - low;
            var (left, right) = (panel.Left, panel.Right);
            Vector3 At(float across, float up) => Vector3.Lerp(left, right, across / width) + Vector3.up * (low + up);
            foreach (var lean in new[] { 1f, -1f })
                for (var start = -tall; start < width; start += WireEvery)
                {
                    // A wire climbs one metre for each metre across.
                    var from = Mathf.Max(0f, start);
                    var to = Mathf.Min(width, start + tall);
                    if (to - from < 0.1f) continue;
                    float Up(float across) => lean > 0f ? across - start : tall - (across - start);
                    var half = Vector3.up * WireWidth * 0.7f;
                    mesh.Quad(At(from, Up(from)) - half, At(to, Up(to)) - half, At(from, Up(from)) + half, At(to, Up(to)) + half);
                }
        }
    }
}
