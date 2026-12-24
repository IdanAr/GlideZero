using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>Back Alleys as it is drawn: the things on its road, the walls beside it, and its look.</summary>
    public class ObstacleViewTests
    {
        const float LongEnough = 3f;

        static readonly TrackDefinition Track = TrackLibrary.BackAlleys();

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown()
        {
            _made.DestroyAll();
            WorldLook.ClearFromScene(null);
        }

        TrackView Build()
        {
            var view = TrackMeshBuilder.Build(Track, _made.Add(WorldLook.For(Track)));
            _made.Add(view.gameObject);
            return view;
        }

        static IEnumerable<int> Obstacles => Enumerable.Range(0, Track.Obstacles.Count);

        static IEnumerable<int> Barrels => Obstacles.Where(i => Track.Obstacles[i].Kind == ObstacleKind.Barrel);

        /// <summary>How far along the road and right of its middle a point is, searched near s.</summary>
        static (float along, float lateral, float up) OnRoad(float s, Vector3 point)
        {
            var best = (float.MaxValue, 0f, 0f, 0f);
            for (var d = -9f; d <= 9f; d += 0.02f)
            {
                var frame = Track.Main.Sample(s + d);
                var away = point - SimToUnity.ToUnity(frame.Position);
                var ahead = Mathf.Abs(Vector3.Dot(away, SimToUnity.ToUnity(frame.Forward)));
                if (ahead < best.Item1) best = (ahead, d, Vector3.Dot(away, SimToUnity.ToUnity(frame.Right)), away.y);
            }
            return (best.Item2, best.Item3, best.Item4);
        }

        static IEnumerable<Vector3> Corners(GameObject shown)
        {
            foreach (var filter in shown.GetComponentsInChildren<MeshFilter>())
                foreach (var vertex in filter.sharedMesh.vertices)
                    yield return filter.transform.TransformPoint(vertex);
        }

        [TestCaseSource(nameof(Obstacles))]
        public void EveryObstacle_IsDrawnWhereItIs_AndAsLargeAsItIs(int index)
        {
            var view = Build();
            Assert.AreEqual(Track.Obstacles.Count, view.Obstacles.Count);
            var obstacle = Track.Obstacles[index];
            var corners = Corners(view.Obstacles[index].gameObject).Distinct().ToArray();
            Assert.IsNotEmpty(corners);

            var box = new Bounds();
            for (var i = 0; i < corners.Length; i++)
            {
                var (along, lateral, up) = OnRoad(obstacle.S, corners[i]);
                var at = new Vector3(lateral, up, along);
                if (i == 0) box = new Bounds(at, Vector3.zero);
                box.Encapsulate(at);
            }
            Assert.AreEqual(obstacle.Lateral, box.center.x, 0.1f, "place across the road");
            Assert.AreEqual(0f, box.center.z, 0.1f, "place along the road");
            Assert.AreEqual(obstacle.HalfWidth, box.extents.x, 0.1f, "half its width");
            Assert.AreEqual(obstacle.HalfLength, box.extents.z, 0.1f, "half its length");
            Assert.AreEqual(obstacle.Height, box.max.y, 0.1f, "height");
            Assert.AreEqual(0f, box.min.y, 0.1f, "on the road");
            if (obstacle.IsFlat) Assert.Greater(box.min.y, 0f, "over the road, not in it");
        }

        /// <summary>A build keeps no model's points where code can read them, only its bounds.</summary>
        [Test]
        public void StandingObstacles_AreMeasuredWithoutReadingAnyPoints()
        {
            var made = _made.Add(new GameObject("Closed"));
            var mesh = _made.Add(new Mesh { vertices = new[] { Vector3.zero, new Vector3(2f, 4f, 0f), new Vector3(0f, 0f, 1f) },
                triangles = new[] { 0, 1, 2 } });
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            var box = ObstacleView.BoxOf(made.transform, made);
            Assert.AreEqual(new Vector3(2f, 4f, 1f), box.size);
        }

        [TestCaseSource(nameof(Barrels))]
        public void Barrel_LiesOffTheRoadWhileTipped_AndStandsUpAgain(int index)
        {
            var view = Build();
            var barrel = view.Obstacles[index];
            var place = barrel.transform.position;
            Assert.Greater(barrel.transform.up.y, 0.99f);

            view.SetTipped(index, true);
            view.Animate(LongEnough);
            Assert.Less(Mathf.Abs(barrel.transform.up.y), 0.2f, "it lies down");
            var half = Track.Main.Sample(Track.Obstacles[index].S).HalfWidth;
            foreach (var corner in Corners(barrel.gameObject))
            {
                Assert.Greater(Mathf.Abs(OnRoad(Track.Obstacles[index].S, corner).lateral), half + 0.8f, "out of the way");
                Assert.Greater(corner.y, GroundBuilder.HeightAt(Track, corner.x, corner.z) - 0.25f, "on the ground");
            }

            view.SetTipped(index, false);
            view.Animate(LongEnough);
            Assert.Greater(barrel.transform.up.y, 0.99f, "it stands");
            Assert.Less(Vector3.Distance(place, barrel.transform.position), 0.01f);
        }

        [Test]
        public void TippedBarrels_FlyInAnArc_AndLandApart()
        {
            var view = Build();
            foreach (var i in Barrels) view.SetTipped(i, true);
            view.Animate(0.3f);
            foreach (var i in Barrels)
            {
                var (_, _, up) = OnRoad(Track.Obstacles[i].S, view.Obstacles[i].transform.position);
                Assert.Greater(up, 1f, "over the barrier");
            }
            view.Animate(LongEnough);
            var lying = Barrels.Select(i => view.Obstacles[i].transform.position).ToArray();
            for (var a = 0; a < lying.Length; a++)
                for (var b = 0; b < a; b++) Assert.Greater(Vector3.Distance(lying[a], lying[b]), 1.6f);
        }

        [Test]
        public void NothingStandsWhereABarrelLands()
        {
            var plan = SceneryPlanner.Plan(Track, SceneryThemes.Of(Track),
                id => SceneryView.SizeOf(ArtLibrary.Load(), id), SceneryView.Seed);
            foreach (var (at, radius) in ObstacleView.Landings(Track))
                foreach (var prop in plan)
                {
                    var room = radius + prop.Scale * SceneryView.SizeOf(ArtLibrary.Load(), prop.PropId).radius;
                    Assert.Greater(Vector2.Distance(at, new Vector2(prop.Position.x, prop.Position.z)), room, prop.PropId);
                }
        }

        [Test]
        public void TheAlley_HasItsOwnTheme()
        {
            Assert.AreSame(SceneryThemes.Alley, SceneryThemes.Of(Track));
            Assert.AreSame(SceneryThemes.SkyPark, SceneryThemes.Of(TrackLibrary.SkyPark()));
            Assert.AreSame(SceneryThemes.NeonDistrict, SceneryThemes.Of(TrackLibrary.NeonDistrict()));
            Assert.IsEmpty(SceneryThemes.Alley.Signs, "no words on its walls");
        }

        [Test]
        public void Walls_StandBesideTheRoad_AndOutOfTheCamerasSight()
        {
            var panels = AlleyWalls.Panels(Track);
            Assert.Greater(panels.Count * AlleyWalls.PanelMetres, 0.5f * Track.LapLength, "half the way along one side");
            foreach (AlleyWalls.Kind kind in System.Enum.GetValues(typeof(AlleyWalls.Kind)))
                Assert.IsTrue(panels.Any(panel => panel.Kind == kind), kind.ToString());
            foreach (var panel in panels)
                foreach (var foot in new[] { panel.Left, panel.Right, (panel.Left + panel.Right) * 0.5f })
                {
                    Assert.Greater(RoadMap.Of(Track).Beyond(foot.x, foot.z), 5f, "never over a road");
                    Assert.IsFalse(SightLine.Blocks(Track, foot, 0.2f, AlleyWalls.Height), $"{panel.Kind} at {foot}");
                }
        }

        [Test]
        public void Walls_AreBuilt_OnlyInTheAlley()
        {
            foreach (var track in new[] { Track, TrackLibrary.SkyPark(), TrackLibrary.NeonDistrict() })
            {
                var world = _made.Add(new GameObject(track.Id));
                WorldView.Build(world.transform, track, _made.Add(WorldLook.For(track)));
                Assert.AreEqual(track == Track, world.transform.Find("World/AlleyWalls") != null, track.Id);
            }
        }

        [Test]
        public void EachTrack_GetsItsLook()
        {
            Assert.AreEqual("road-alley", _made.Add(WorldLook.For(Track)).Road.mainTexture.name);
            Assert.AreEqual("road-day", _made.Add(WorldLook.For(TrackLibrary.SkyPark())).Road.mainTexture.name);
            Assert.AreEqual("road-night", _made.Add(WorldLook.For(TrackLibrary.NeonDistrict())).Road.mainTexture.name);
            Assert.AreEqual("road-city", _made.Add(WorldLook.For(TrackLibrary.NeonCity())).Road.mainTexture.name);
        }

        [Test]
        public void AnimeInk_IsOnlyForTheAlley()
        {
            var camera = _made.Add(new GameObject("Cam")).AddComponent<Camera>();
            var sun = _made.Add(new GameObject("Sun")).AddComponent<Light>();
            Vector4 Shade() => Shader.GetGlobalVector("_LookShade");
            float Thinner() => Shader.GetGlobalFloat("_LookThinner");

            _made.Add(WorldLook.Alley()).ApplyToScene(camera, sun);
            Assert.AreEqual(1f, Shade().w, "its own shadows, on everything");
            Assert.AreEqual(0.5f, Thinner(), "half the ink");
            Assert.Greater(Shade().z, Shade().x, "cool");
            Assert.Less(Shade().x, new Color(0.5f, 0.55f, 0.75f).linear.r, "darker than the other tracks'");
            Assert.Less(-sun.transform.forward.y, Mathf.Sin(40f * Mathf.Deg2Rad), "a low sun");

            foreach (var look in new[] { WorldLook.Day(), WorldLook.Night() })
            {
                _made.Add(WorldLook.Alley()).ApplyToScene(camera, sun);
                _made.Add(look).ApplyToScene(camera, sun);
                Assert.AreEqual(Vector4.zero, Shade());
                Assert.AreEqual(0f, Thinner());
                Assert.AreEqual(50f, sun.transform.eulerAngles.x, 0.01f);
            }

            _made.Add(WorldLook.Alley()).ApplyToScene(camera, sun);
            WorldLook.ClearFromScene(camera);
            Assert.AreEqual(Vector4.zero, Shade());
            Assert.AreEqual(0f, Thinner());
        }
    }
}
