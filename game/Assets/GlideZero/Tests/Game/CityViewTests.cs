using System.Collections.Generic;
using System.Linq;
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
