using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Cameras;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GlideZero.Game.Tests
{
    /// <summary>Neon city's gates and barriers, drawn as the rules have them at every moment.</summary>
    public class CityViewTests
    {
        static readonly TrackDefinition Track = TrackLibrary.NeonCity();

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

        /// <summary>Twenty moments over a whole round of every gate and barrier.</summary>
        static IEnumerable<float> Moments => Enumerable.Range(0, 20).Select(i => i * 0.61f);

        static IEnumerable<HazardView> Of(TrackView view, ObstacleKind kind) =>
            view.Hazards.Where(h => Track.Obstacles[h.Index].Kind == kind);

        /// <summary>How far across, up and along a shape reaches, seen from the road's middle where the obstacle is.</summary>
        static Bounds OnRoad(in TrackObstacle o, GameObject shown)
        {
            var frame = Track.Main.Sample(o.S);
            var middle = SimToUnity.ToUnity(frame.Position);
            var right = SimToUnity.ToUnity(frame.Right);
            var forward = SimToUnity.ToUnity(frame.Forward);
            var box = new Bounds();
            var first = true;
            foreach (var filter in shown.GetComponentsInChildren<MeshFilter>(true))
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var away = filter.transform.TransformPoint(vertex) - middle;
                    var at = new Vector3(Vector3.Dot(away, right), away.y, Vector3.Dot(away, forward));
                    if (first) box = new Bounds(at, Vector3.zero);
                    first = false;
                    box.Encapsulate(at);
                }
            Assert.IsFalse(first, "nothing drawn");
            return box;
        }

        [Test]
        public void EveryTrackInTheMenu_CanBeBuilt()
        {
            foreach (var track in TrackLibrary.All)
            {
                var view = TrackMeshBuilder.Build(track, _made.Add(WorldLook.For(track)));
                _made.Add(view.gameObject);
                Assert.AreEqual(track.Obstacles.Count, view.Obstacles.Count, track.Id);
            }
        }

        [Test]
        public void EveryTimedObstacle_IsDrawn_AndNothingElseIs()
        {
            var timed = Enumerable.Range(0, Track.Obstacles.Count).Where(i => Track.Obstacles[i].IsTimed);
            CollectionAssert.AreEqual(timed, Build().Hazards.Select(h => h.Index));
        }

        [Test]
        public void Barrier_IsDrawnWhereTheRulesHaveIt()
        {
            var view = Build();
            Assert.IsNotEmpty(Of(view, ObstacleKind.SlidingBarrier));
            foreach (var time in Moments)
            {
                view.ShowHazards(time);
                foreach (var hazard in Of(view, ObstacleKind.SlidingBarrier))
                {
                    var o = Track.Obstacles[hazard.Index].At(time);
                    var box = OnRoad(in o, hazard.Body);
                    Assert.AreEqual(o.Lateral, box.center.x, 0.05f, $"across, {time} s");
                    Assert.AreEqual(0f, box.center.z, 0.05f, "along");
                    Assert.AreEqual(o.HalfWidth, box.extents.x, 0.1f);
                    Assert.AreEqual(o.HalfLength, box.extents.z, 0.1f);
                    Assert.AreEqual(o.Height, box.max.y, 0.1f);
                }
            }
        }

        [Test]
        public void Rail_ShowsTheWholeWayOfABarrier_AndStaysPut()
        {
            var view = Build();
            foreach (var hazard in Of(view, ObstacleKind.SlidingBarrier))
            {
                var o = Track.Obstacles[hazard.Index];
                foreach (var time in Moments)
                {
                    view.ShowHazards(time);
                    var box = OnRoad(in o, hazard.Mark.gameObject);
                    Assert.AreEqual(o.Lateral, box.center.x, 0.05f);
                    Assert.AreEqual(o.Travel + o.HalfWidth, box.extents.x, 0.1f);
                    Assert.That(box.max.y, Is.InRange(0.01f, 0.1f), "on the road, not over it");
                }
            }
        }

        [Test]
        public void Beam_IsAsWideAsTheRule()
        {
            var view = Build();
            Assert.IsNotEmpty(Of(view, ObstacleKind.Laser));
            foreach (var hazard in Of(view, ObstacleKind.Laser))
            {
                var o = Track.Obstacles[hazard.Index];
                foreach (var shown in new[] { hazard.Body, hazard.Mark.gameObject })
                {
                    var box = OnRoad(in o, shown);
                    Assert.AreEqual(o.Lateral, box.center.x, 0.1f);
                    Assert.AreEqual(o.HalfWidth, box.extents.x, 0.1f);
                    Assert.AreEqual(0f, box.center.z, 0.1f);
                }
                Assert.AreEqual(o.Height, OnRoad(in o, hazard.Body).max.y, 0.1f);
            }
        }

        /// <summary>Seen over the riders in front: the owner found the first gate, 1.2 m, too easy to miss.</summary>
        [Test]
        public void Gate_IsTallerThanARider_WithLightAllTheWayUp()
        {
            const float rider = 2.2f;
            var view = Build();
            foreach (var hazard in Of(view, ObstacleKind.Laser))
            {
                var o = Track.Obstacles[hazard.Index];
                Assert.Greater(OnRoad(in o, hazard.Lights).max.y, rider);
                // No dark band wide enough to look like a way through.
                var heights = hazard.Lights.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => v.y).Append(0f).OrderBy(y => y).ToList();
                for (var i = 1; i < heights.Count; i++) Assert.Less(heights[i] - heights[i - 1], 0.7f);
                Assert.GreaterOrEqual(OnRoad(in o, hazard.Post).max.y, o.Height - 0.1f, "the post is no lower than its light");
            }
        }

        [Test]
        public void Beam_ShowsOnlyWhileOn()
        {
            var view = Build();
            foreach (var time in Moments)
            {
                view.ShowHazards(time);
                foreach (var hazard in Of(view, ObstacleKind.Laser))
                {
                    Assert.AreEqual(Track.Obstacles[hazard.Index].IsOn(time), hazard.Body.activeInHierarchy, $"{time} s");
                    Assert.IsTrue(hazard.Mark.enabled && hazard.Mark.gameObject.activeInHierarchy, "its strip is always there");
                }
            }
        }

        [Test]
        public void Beam_WarnsHalfASecondBefore()
        {
            var view = Build();
            var seen = new HashSet<bool>();
            for (var time = 0f; time < 8f; time += 0.05f)
            {
                view.ShowHazards(time);
                foreach (var hazard in Of(view, ObstacleKind.Laser))
                {
                    var lit = Track.Obstacles[hazard.Index].SecondsUntilOn(time) < 0.5f;
                    seen.Add(lit);
                    Assert.AreEqual(lit, hazard.Lit, $"{time} s");
                }
            }
            Assert.AreEqual(2, seen.Count);
        }

        [Test]
        public void LitStrip_IsBrighterThanAnUnlitOne()
        {
            var view = Build();
            var beam = Of(view, ObstacleKind.Laser).First();
            var o = Track.Obstacles[beam.Index];
            float Brightness(bool lit)
            {
                var time = 0f;
                while (o.SecondsUntilOn(time) < 0.5f != lit) time += 0.05f;
                view.ShowHazards(time);
                return ViewTestObjects.MaxChannel(beam.Mark.sharedMaterial.GetColor("_BaseColor"));
            }
            Assert.Greater(Brightness(true), 2f * Brightness(false));
        }

        /// <summary>A gate's light comes from a post behind each wall, so its place is seen while it is off.</summary>
        [Test]
        public void GatePosts_StandBehindTheWalls()
        {
            var view = Build();
            foreach (var hazard in Of(view, ObstacleKind.Laser))
            {
                var o = Track.Obstacles[hazard.Index];
                Assert.IsNotNull(hazard.Post, "each beam has its post");
                var box = OnRoad(in o, hazard.Post);
                var edge = Track.Main.Sample(o.S).HalfWidth;
                Assert.AreEqual(Mathf.Sign(o.Lateral), Mathf.Sign(box.center.x), "at its own side");
                Assert.Greater(Mathf.Abs(box.center.x) - box.extents.x, edge + 0.8f, "behind the wall");
                Assert.Less(Mathf.Abs(box.center.x), edge + 3f, "near enough to belong to it");
                Assert.Greater(box.max.y, 1.5f, "over the wall");
                var foot = Track.Main.Sample(o.S);
                var at = SimToUnity.ToUnity(foot.Position) + SimToUnity.ToUnity(foot.Right) * box.center.x;
                Assert.IsFalse(SightLine.Blocks(Track, at, box.extents.x, box.max.y));
            }
        }

        [Test]
        public void Barrier_IsTheModel()
        {
            foreach (var hazard in Of(Build(), ObstacleKind.SlidingBarrier))
                Assert.IsNotNull(hazard.Body.GetComponentInChildren<MeshRenderer>().sharedMaterial.mainTexture);
        }

        [Test]
        public void NeonCity_WearsTheCity()
        {
            var look = _made.Add(WorldLook.For(Track));
            Assert.AreEqual("road-city", look.Road.mainTexture.name);
            Assert.IsTrue(look.IsNight);
            Assert.AreSame(SceneryThemes.City, SceneryThemes.Of(Track));
            Assert.AreSame(SceneryThemes.Alley, SceneryThemes.Of(TrackLibrary.BackAlleys()));
            Assert.AreSame(SceneryThemes.SkyPark, SceneryThemes.Of(TrackLibrary.SkyPark()));
            Assert.AreSame(SceneryThemes.NeonDistrict, SceneryThemes.Of(TrackLibrary.NeonDistrict()));
            Assert.AreEqual("road-alley", _made.Add(WorldLook.For(TrackLibrary.BackAlleys())).Road.mainTexture.name);
            Assert.AreEqual("road-night", _made.Add(WorldLook.For(TrackLibrary.NeonDistrict())).Road.mainTexture.name);
        }

        /// <summary>The anime look's hard shadows, and the bloom of a night.</summary>
        [Test]
        public void City_IsInked_AndGlows()
        {
            var camera = _made.Add(new GameObject("Cam")).AddComponent<Camera>();
            var sun = _made.Add(new GameObject("Sun")).AddComponent<Light>();
            var look = _made.Add(WorldLook.City());
            look.ApplyToScene(camera, sun);
            Assert.AreEqual(1f, Shader.GetGlobalVector("_LookShade").w);
            Assert.AreEqual(0.5f, Shader.GetGlobalFloat("_LookThinner"));
            Assert.Greater(look.BloomIntensity, 0f);
        }

        [Test]
        public void Buildings_LineTheRoad_ClearOfItAndOfTheCamera()
        {
            var blocks = CityWalls.Blocks(Track);
            Assert.Greater(blocks.Sum(block => block.Size.x), 0.6f * Track.LapLength, "over half the way along one side");
            Assert.GreaterOrEqual(blocks.Select(block => block.Size.y).Distinct().Count(), 3, "an uneven skyline");
            foreach (var block in blocks)
                foreach (var (foot, radius) in block.Rounds())
                {
                    Assert.Greater(RoadMap.Of(Track).Beyond(foot.x, foot.z), radius + 3f, "never over a road");
                    Assert.IsFalse(SightLine.Blocks(Track, foot, radius, block.Size.y), $"{block.Size} at {foot}");
                }
        }

        /// <summary>Camera A looks the same way all race long, so what is hidden from it is hidden on every lap.</summary>
        [Test]
        public void Buildings_NeverHideTheRoad_FromCameraA()
        {
            var s = CameraModes.QuarterView;
            var forward = SimToUnity.ToUnity(Track.Main.Sample(0f).Forward);
            var ahead = new Vector3(forward.x, 0f, forward.z).normalized;
            var map = RoadMap.Of(Track);
            var hiding = new List<string>();
            foreach (var block in CityWalls.Blocks(Track))
            {
                var deepest = float.MaxValue;
                for (var x = -0.5f; x <= 0.5f; x += 0.125f)
                    for (var z = -0.5f; z <= 0.5f; z += 0.125f)
                        for (var up = 0f; up <= block.Size.y; up += 1f)
                        {
                            // The ground right behind this bit of the building, as A sees it.
                            var hidden = block.Middle + block.Facing * new Vector3(x * block.Size.x, 0f, z * block.Size.z)
                                + ahead * (up * s.Back / s.Up);
                            deepest = Mathf.Min(deepest, map.Beyond(hidden.x, hidden.z));
                        }
                if (deepest < 0f) hiding.Add($"{block.Size.y} m high at {block.Middle}: {-deepest:F1} m of road");
            }
            Assert.IsEmpty(hiding, $"{hiding.Count} of {CityWalls.Blocks(Track).Count}: {string.Join("; ", hiding)}");
        }

        [Test]
        public void Buildings_DontStandInEachOther()
        {
            var blocks = CityWalls.Blocks(Track);
            for (var i = 0; i < blocks.Count; i++)
                for (var j = 0; j < i; j++)
                    foreach (var across in new[] { -0.49f, 0f, 0.49f })
                        foreach (var along in new[] { -0.49f, 0f, 0.49f })
                        {
                            var corner = blocks[i].Middle + blocks[i].Facing * new Vector3(across * blocks[i].Size.x, 0f, along * blocks[i].Size.z);
                            var seen = Quaternion.Inverse(blocks[j].Facing) * (corner - blocks[j].Middle);
                            Assert.IsFalse(Mathf.Abs(seen.x) < 0.49f * blocks[j].Size.x && Mathf.Abs(seen.z) < 0.49f * blocks[j].Size.z,
                                $"{blocks[i].Middle} in {blocks[j].Middle}");
                        }
        }

        /// <summary>From the race camera, the next forty metres of road are never behind a building or a tower.</summary>
        [Test]
        public void RoadAhead_IsNeverHidden()
        {
            var library = ArtLibrary.Load();
            var tall = CityWalls.Blocks(Track)
                .SelectMany(block => block.Rounds().Select(round => (round.foot, round.radius, top: round.foot.y + block.Size.y)))
                .Concat(SceneryPlanner.Plan(Track, SceneryThemes.City, id => SceneryView.SizeOf(library, id), SceneryView.Seed)
                    .Select(prop => (foot: prop.Position, radius: 0.7f * prop.Scale * SceneryView.SizeOf(library, prop.PropId).radius,
                        top: prop.Position.y + prop.Scale * SceneryView.SizeOf(library, prop.PropId).height)))
                .ToArray();
            Vector3 On(float s) => SimToUnity.ToUnity(Track.Main.Sample(Mathf.Repeat(s, Track.LapLength)).Position);
            for (var s = 0f; s < Track.LapLength; s += 7f)
            {
                var eye = On(s) - SimToUnity.ToUnity(Track.Main.Sample(s).Forward) * 18f + Vector3.up * 22f;
                foreach (var ahead in new[] { 10f, 25f, 40f })
                {
                    var to = On(s + ahead);
                    var way = new Vector2(to.x - eye.x, to.z - eye.z);
                    foreach (var (foot, radius, top) in tall)
                    {
                        var away = new Vector2(foot.x - eye.x, foot.z - eye.z);
                        var part = Vector2.Dot(away, way) / way.sqrMagnitude;
                        if (part <= 0f || part >= 1f || (away - way * part).magnitude >= radius) continue;
                        Assert.Less(top, Mathf.Lerp(eye.y, to.y, part) + 0.01f, $"{ahead} m ahead of {s} m, by what stands at {foot}");
                    }
                }
            }
        }

        [Test]
        public void Buildings_AreBuilt_OnlyInTheCity()
        {
            foreach (var track in new[] { Track, TrackLibrary.BackAlleys(), TrackLibrary.NeonDistrict() })
            {
                var world = _made.Add(new GameObject(track.Id));
                WorldView.Build(world.transform, track, _made.Add(WorldLook.For(track)));
                Assert.AreEqual(track == Track, world.transform.Find("World/CityWalls") != null, track.Id);
                Assert.AreEqual(track == Track, world.GetComponentInChildren<Rain>() != null, track.Id);
            }
        }

        /// <summary>Red says one thing here: a gate that is on, or about to be.</summary>
        [Test]
        public void OnlyGatesAreRed()
        {
            var world = _made.Add(new GameObject("City"));
            WorldView.Build(world.transform, Track, _made.Add(WorldLook.For(Track)));
            var view = Build();
            var gates = new HashSet<Material>(Of(view, ObstacleKind.Laser)
                .SelectMany(gate => gate.GetComponentsInChildren<MeshRenderer>(true)).Select(part => part.sharedMaterial));
            Assert.IsTrue(gates.Any(Red));
            foreach (var part in world.GetComponentsInChildren<MeshRenderer>(true).Concat(view.GetComponentsInChildren<MeshRenderer>(true)))
                if (!gates.Contains(part.sharedMaterial))
                    Assert.IsFalse(Red(part.sharedMaterial), part.name);

            static bool Red(Material material)
            {
                if (!material.HasProperty("_BaseColor")) return false;
                var colour = material.GetColor("_BaseColor");
                return colour.r > 0.7f && colour.g < 0.4f && colour.b < 0.4f;
            }
        }

        /// <summary>A building's shadow on the road looks like something lying there.</summary>
        [Test]
        public void MoonIsHigh_SoThatNoBuildingDarkensTheRoad()
        {
            var sun = _made.Add(new GameObject("Sun")).AddComponent<Light>();
            _made.Add(WorldLook.City()).ApplyToScene(_made.Add(new GameObject("Cam")).AddComponent<Camera>(), sun);
            var way = sun.transform.forward;
            foreach (var block in CityWalls.Blocks(Track))
            {
                var roof = block.Middle + block.Facing * Vector3.forward * (block.Size.z * 0.5f) + Vector3.up * block.Size.y;
                var shadow = roof + way * (block.Size.y / -way.y);
                Assert.Greater(RoadMap.Of(Track).Beyond(shadow.x, shadow.z), -1f, $"{block.Size.y} m high at {block.Middle}");
            }
        }

        /// <summary>Yellow and black stripes mean a hazard on the road, and stand nowhere beside it.</summary>
        [Test]
        public void HazardStripes_AreOnlyOnTheRoad() =>
            CollectionAssert.DoesNotContain(SceneryThemes.City.PropIds, "prop-alley-block");

        [Test]
        public void SignText_IsNotBloomed()
        {
            var parent = _made.Add(new GameObject("Signs"));
            TrackSigns.Build(parent.transform, parent.AddComponent<GeneratedAssets>(), Track, _made.Add(WorldLook.City()));
            var texts = parent.GetComponentsInChildren<TextMesh>();
            Assert.That(texts.Length, NUnit.Framework.Is.InRange(3, 5), "a few, the track's name and the boost sign among them");
            foreach (var text in texts)
            {
                var material = text.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.Less(ViewTestObjects.MaxChannel(material.color * text.color), 1f, text.text);
                Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"), text.text);
            }
        }

        [Test]
        public void Signs_KeepOffTheRoadAndOutOfSight()
        {
            foreach (var sign in SceneryThemes.City.Signs)
            {
                var (at, radius) = TrackSigns.Footprint(Track, sign);
                var foot = new Vector3(at.x, GroundBuilder.HeightAt(Track, at.x, at.y), at.y);
                Assert.Greater(RoadMap.Of(Track).Beyond(at.x, at.y), radius, sign.Text);
                Assert.IsFalse(SightLine.Blocks(Track, foot, radius, TrackSigns.ThemeSignHeight), sign.Text);
            }
        }

        Rain MakeRain()
        {
            var parent = _made.Add(new GameObject("Rain"));
            return Rain.Create(parent.transform, parent.AddComponent<GeneratedAssets>());
        }

        [Test]
        public void Rain_FallsAroundTheCamera_FromTheFirstPicture()
        {
            var rain = MakeRain();
            foreach (var eye in new[] { new Vector3(5f, 22f, 9f), new Vector3(400f, 22f, -90f) })
            {
                rain.Follow(eye, Vector3.forward);
                var drops = new ParticleSystem.Particle[Rain.MostDrops];
                var count = rain.Particles.GetParticles(drops);
                Assert.Greater(count, Rain.MostDrops / 4, "already raining");
                foreach (var drop in drops.Take(count))
                {
                    Assert.Less(Vector3.Distance(drop.position, eye), 80f);
                    Assert.Greater(drop.position.z - eye.z, 8f, "none right before the lens");
                }
            }
        }

        /// <summary>Thin and see-through, so that the road is always seen through it.</summary>
        [Test]
        public void Rain_NeverHidesTheRoad()
        {
            var rain = MakeRain();
            Assert.LessOrEqual(rain.GetComponentInChildren<ParticleSystemRenderer>().sharedMaterial.GetColor("_BaseColor").a, 0.35f);
            Assert.LessOrEqual(rain.Particles.main.startSize.constantMax, 0.04f);
            Assert.LessOrEqual(rain.Particles.main.maxParticles, 600);
        }

        [Test]
        public void Rain_AllocatesNothing()
        {
            var rain = MakeRain();
            rain.Follow(Vector3.up * 22f, Vector3.forward);
            Assert.That(() => { for (var i = 0; i < 100; i++) rain.Follow(new Vector3(i * 0.4f, 22f, 0f), Vector3.forward); },
                Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void ShowingHazards_AllocatesNothing()
        {
            var view = Build();
            view.ShowHazards(0f);
            Assert.That(() => { for (var i = 0; i < 100; i++) view.ShowHazards(i * 0.1f); },
                Is.Not.AllocatingGCMemory());
        }
    }
}
