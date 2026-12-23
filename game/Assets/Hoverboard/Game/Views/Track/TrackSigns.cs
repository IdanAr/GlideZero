using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// The track's name by the start line, the sign before the first boost pad, and a tower on
    /// each side of the start. All stand beside the road: nothing may cross above it.
    /// </summary>
    static class TrackSigns
    {
        const float BoostSignLead = 8f;
        // From the road's edge to the nearest part of a sign: past the wall.
        const float Clearance = 1.6f;
        const float TowerClearance = 2f;
        const float TowerWidth = 1.5f;
        const float TowerHeight = 4.5f;
        // Leaning back toward the race camera, which looks down on them.
        const float Lean = 35f;
        const float PostWidth = 0.25f;
        const float ThemeSignScale = 2f;
        // From the ground to the top of one, a little over.
        internal const float ThemeSignHeight = 3.5f;

        public static void Build(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var trackColor = ViewMaterials.Hex(look.IsNight ? "#00F0FF" : "#FF3D7F");
            AddSign(parent, assets, track.Main, look, "TrackName", track.DisplayName, trackColor, 0f, -1f,
                TowerClearance + TowerWidth + 2.6f, 2.2f);

            foreach (var sign in SceneryThemes.Of(track).Signs)
                AddSign(parent, assets, track.Main, look, sign.Text, sign.Text, ViewMaterials.Hex(sign.Colour),
                    sign.S, sign.Side, Clearance, ThemeSignScale);

            if (track.BoostPads.Count == 0) return;
            var boostColor = ViewMaterials.Hex(look.IsNight ? "#FF2BD6" : "#FF8A00");
            AddSign(parent, assets, track.Main, look, "Boost", "BOOST", boostColor,
                track.BoostPads[0].S - BoostSignLead, 1f, Clearance, 2f);
        }

        public static void Towers(Transform parent, GeneratedAssets assets, TrackDefinition track, WorldLook look)
        {
            var facing = Facing(track.Main, 0f);
            var lateral = track.Main.Sample(0f).HalfWidth + TowerClearance + TowerWidth * 0.5f;
            foreach (var side in new[] { -1f, 1f })
            {
                var tower = Group(parent, side < 0f ? "Left" : "Right");
                var foot = Point(track.Main, 0f, side * lateral);

                void Block(string name, Material material, float from, float height, float width, float picture = 1f) =>
                    AddMesh(tower, name, assets, material, mesh => mesh.Box(foot + Vector3.up * from, facing,
                        new Vector3(width, height, width), picture));

                Block("Base", look.Post, 0f, 0.6f, TowerWidth + 0.5f);
                Block("Shaft", look.StartLine, 0.6f, TowerHeight - 0.6f, TowerWidth, TowerWidth);
                Block("Cap", look.Post, TowerHeight, 0.35f, TowerWidth + 0.5f);
                Block("Light", side < 0f ? look.NeonLeft : look.NeonEdge, TowerHeight + 0.35f, 0.3f, TowerWidth * 0.6f);
            }
        }

        /// <summary>The ground the signs and towers take up, seen from above, for whoever builds beside them.</summary>
        public static IEnumerable<(Vector2 at, float radius)> Footprints(TrackDefinition track)
        {
            (Vector2, float) Round(float s, float lateral, float radius)
            {
                var at = Point(track.Main, s, lateral);
                return (new Vector2(at.x, at.z), radius);
            }

            var edge = track.Main.Sample(0f).HalfWidth;
            yield return Round(0f, -(edge + 8f), 7f);
            yield return Round(0f, edge + 3f, 2.5f);
            foreach (var sign in SceneryThemes.Of(track).Signs) yield return Footprint(track, sign);
            if (track.BoostPads.Count == 0) yield break;
            var s = track.BoostPads[0].S - BoostSignLead;
            yield return Round(s, track.Main.Sample(s).HalfWidth + 4f, 3.5f);
        }

        public static (Vector2 at, float radius) Footprint(TrackDefinition track, ThemeSign sign)
        {
            var half = SignFactory.HalfWidth(sign.Text) * ThemeSignScale;
            var at = Point(track.Main, sign.S, sign.Side * (track.Main.Sample(sign.S).HalfWidth + Clearance + half));
            return (new Vector2(at.x, at.z), half + 0.3f);
        }

        static void AddSign(Transform parent, GeneratedAssets assets, TrackPath path, WorldLook look, string name,
            string text, Color frame, float s, float side, float clearance, float scale)
        {
            var sign = SignFactory.Create(text, frame, look.IsNight).transform;
            sign.name = name;
            var half = SignFactory.HalfSize(sign) * scale;
            var foot = Point(path, s, side * (path.Sample(s).HalfWidth + clearance + half.x));
            var facing = Facing(path, s);

            sign.SetParent(parent, false);
            sign.localScale = Vector3.one * scale;
            sign.SetPositionAndRotation(foot + Vector3.up * (half.y + 1f), facing * Quaternion.Euler(Lean, 0f, 0f));

            var posts = AddMesh(sign, "Posts", assets, look.Post, mesh =>
            {
                foreach (var at in new[] { -0.6f, 0.6f })
                    mesh.Box(foot + facing * new Vector3(at * half.x, 0f, PostWidth), facing,
                        new Vector3(PostWidth, half.y + 1f, PostWidth));
            }).transform;
            // The posts are measured in the world, and don't lean or grow with the sign.
            posts.SetParent(null, false);
            posts.SetParent(sign, true);
        }
    }
}
