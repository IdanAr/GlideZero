using System.Linq;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class GroundTests
    {
        static readonly string[] TrackIds = { "skypark", "neon" };

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        static TrackDefinition Track(string id) =>
            id == "neon" ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark();

        static Vector3 At(TrackPath path, float s, float lateral)
        {
            var frame = path.Sample(s);
            return SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * lateral;
        }

        /// <summary>The highest corner of the ground's cell that holds a point: the drawn ground is never above it.</summary>
        static float HighestAround(TrackDefinition track, Vector3 point)
        {
            const float cell = GroundBuilder.CellSize;
            var x = Mathf.Floor(point.x / cell) * cell;
            var z = Mathf.Floor(point.z / cell) * cell;
            return new[] { (x, z), (x + cell, z), (x, z + cell), (x + cell, z + cell) }
                .Max(corner => GroundBuilder.HeightAt(track, corner.Item1, corner.Item2));
        }

        static float DistanceToMainEdge(TrackDefinition track, Vector3 point)
        {
            var best = float.MaxValue;
            for (var s = 0f; s < track.LapLength; s += 1f)
            {
                var away = point - At(track.Main, s, 0f);
                best = Mathf.Min(best, new Vector2(away.x, away.z).magnitude - track.Main.Sample(s).HalfWidth);
            }
            return best;
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Ground_NeverAboveTheRoad(string id)
        {
            var track = Track(id);
            for (var s = 0f; s < track.LapLength; s += 1f)
                foreach (var across in new[] { -1f, -0.5f, 0f, 0.5f, 1f })
                {
                    var point = At(track.Main, s, across * track.Main.Sample(s).HalfWidth);
                    Assert.LessOrEqual(HighestAround(track, point), point.y - 0.05f, $"{s} m, {across}");
                }
            foreach (var shortcut in track.Shortcuts)
                for (var s = 0f; s < shortcut.Path.Length; s += 1f)
                {
                    var point = At(shortcut.Path, s, 0f);
                    if (DistanceToMainEdge(track, point) < 0f) continue;
                    Assert.LessOrEqual(HighestAround(track, point), point.y - 0.05f, $"shortcut, {s} m");
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Shortcuts_AreOverWater(string id)
        {
            var track = Track(id);
            var path = track.Shortcuts[0].Path;
            var level = GroundBuilder.WaterLevel(track);
            var over = 0;
            for (var s = 0f; s < path.Length; s += 1f)
            {
                var plank = At(path, s, 0f);
                Assert.Less(level, plank.y - 1f, "the water is well under the planks");
                if (DistanceToMainEdge(track, plank) < 6f) continue;
                over++;
                var ground = GroundBuilder.HeightAt(track, plank.x, plank.z);
                Assert.LessOrEqual(ground, plank.y - 3f, $"{s} m");
                Assert.Less(ground, level, $"{s} m");
            }
            Assert.Greater(over, 15);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void MainRoad_StaysOnLand(string id)
        {
            var track = Track(id);
            var level = GroundBuilder.WaterLevel(track);
            for (var s = 0f; s < track.LapLength; s += 1f)
                foreach (var side in new[] { -1f, 1f })
                {
                    var edge = At(track.Main, s, side * track.Main.Sample(s).HalfWidth);
                    var ground = GroundBuilder.HeightAt(track, edge.x, edge.z);
                    Assert.Greater(ground, edge.y - 0.6f, $"{s} m");
                    Assert.Greater(ground, level, $"{s} m");
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Ground_ReachesPastTheTrack_AndFacesUp(string id)
        {
            var track = Track(id);
            var look = _made.Add(track.IsNight ? WorldLook.Night() : WorldLook.Day());
            var root = _made.Add(new GameObject("World"));
            GroundBuilder.Build(root.transform, root.AddComponent<GeneratedAssets>(), track, look);

            var ground = root.transform.Find("Ground").GetComponent<MeshFilter>().sharedMesh;
            var bounds = ground.bounds;
            for (var s = 0f; s < track.LapLength; s += 5f)
            {
                var point = At(track.Main, s, 0f);
                Assert.Greater(point.x - bounds.min.x, 80f);
                Assert.Greater(bounds.max.x - point.x, 80f);
                Assert.Greater(point.z - bounds.min.z, 80f);
                Assert.Greater(bounds.max.z - point.z, 80f);
            }
            Assert.IsTrue(ground.normals.All(normal => normal.y > 0f));
            Assert.AreEqual(ground.vertexCount, ground.colors.Length);

            var water = root.transform.Find("Water").GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(GroundBuilder.WaterLevel(track), water.bounds.center.y, 0.001f);
        }

        [Test]
        public void Look_SetsSkyAndHaze_AndTakesThemAway()
        {
            var camera = _made.Add(new GameObject("Cam")).AddComponent<Camera>();
            var sun = _made.Add(new GameObject("Sun")).AddComponent<Light>();
            var before = RenderSettings.skybox;
            try
            {
                var look = _made.Add(WorldLook.Day());
                look.ApplyToScene(camera, sun);
                Assert.AreEqual(CameraClearFlags.Skybox, camera.clearFlags);
                Assert.AreSame(look.SkyBox, RenderSettings.skybox);
                Assert.Greater(Shader.GetGlobalColor("_HazeColor").a, 0f);

                WorldLook.ClearFromScene(camera);
                Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
                Assert.IsNull(RenderSettings.skybox);
                Assert.AreEqual(0f, Shader.GetGlobalColor("_HazeColor").a);
            }
            finally
            {
                RenderSettings.skybox = before;
            }
        }
    }
}
