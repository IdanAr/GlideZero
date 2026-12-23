using System;
using System.Collections.Generic;
using System.Linq;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class SceneryTests
    {
        static readonly string[] TrackIds = { "skypark", "neon" };

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        static TrackDefinition Track(string id) =>
            id == "neon" ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark();

        static SceneryTheme Theme(string id) => id == "neon" ? SceneryThemes.NeonDistrict : SceneryThemes.SkyPark;

        static (float radius, float height) Size(SceneryTheme theme, string id)
        {
            var prop = theme.Prop(id);
            return (prop.Radius, prop.Height);
        }

        static IReadOnlyList<PropPlacement> Plan(string id, uint seed = 1) =>
            SceneryPlanner.Plan(Track(id), Theme(id), prop => Size(Theme(id), prop), seed);

        static Vector3 At(TrackPath path, float s, float lateral)
        {
            var frame = path.Sample(s);
            return SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * lateral;
        }

        static float DistanceToRoads(TrackDefinition track, Vector3 point)
        {
            var best = float.MaxValue;
            foreach (var path in track.Shortcuts.Select(shortcut => shortcut.Path).Prepend(track.Main))
                for (var s = 0f; s <= path.Length; s += 0.5f)
                {
                    var away = point - At(path, s, 0f);
                    best = Mathf.Min(best, new Vector2(away.x, away.z).magnitude - path.Sample(s).HalfWidth);
                }
            return best;
        }

        /// <summary>The first jump is just past a right turn, so the camera there is over the turn's inside.</summary>
        [Test]
        public void SightLine_TallPropInsideACorner_Blocks()
        {
            var track = Track("skypark");
            // Nine metres back from the middle of the camera's line, where the line is 11 m up.
            var s = 80f;
            var frame = track.Main.Sample(s);
            var under = At(track.Main, s, 9f) - SimToUnity.ToUnity(frame.Forward) * 9f;
            Assert.IsTrue(SightLine.Blocks(track, under, 1f, 14f));
            Assert.IsFalse(SightLine.Blocks(track, under + Vector3.down * 14f, 1f, 14f), "all of it is below");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void SightLine_LowPropBesideTheRoad_DoesNot(string id)
        {
            var track = Track(id);
            for (var s = 0f; s < track.LapLength; s += 10f)
                foreach (var side in new[] { -1f, 1f })
                {
                    var beside = At(track.Main, s, side * (track.Main.Sample(s).HalfWidth + 3f));
                    // Not on a shortcut, where anything would be in the way.
                    if (DistanceToRoads(track, beside) < 2f) continue;
                    Assert.IsFalse(SightLine.Blocks(track, beside, 0.5f, 1f), $"{s} m, side {side}");
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Plan_NeverBlocksCameraB(string id)
        {
            var track = Track(id);
            for (uint seed = 1; seed <= 20; seed++)
                foreach (var prop in Plan(id, seed))
                {
                    var (radius, height) = Size(Theme(id), prop.PropId);
                    Assert.IsFalse(SightLine.Blocks(track, prop.Position, radius * prop.Scale, height * prop.Scale),
                        $"seed {seed}: {prop.PropId} at {prop.Position}");
                }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Plan_StillFillsTheRoadside(string id)
        {
            var track = Track(id);
            var near = Theme(id).Bands[0];
            var nearProps = new HashSet<string>(near.Props);
            var plan = SceneryPlanner.Plan(track, Theme(id), _ => (0.5f, 2f), 1);
            var placed = plan.Count(prop => nearProps.Contains(prop.PropId)
                && DistanceToRoads(track, prop.Position) < near.To + SceneryPlanner.WallThickness + 0.5f);
            Assert.GreaterOrEqual(placed, 0.8f * near.Per100Metres * track.LapLength / 100f);
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Plan_KeepsOffTheRoad(string id)
        {
            var track = Track(id);
            foreach (var prop in Plan(id))
            {
                var radius = Size(Theme(id), prop.PropId).radius * prop.Scale;
                Assert.GreaterOrEqual(DistanceToRoads(track, prop.Position), radius + 1.5f - 0.05f, prop.PropId);
            }
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Plan_PropsStandOnTheGround_AndNotInEachOther(string id)
        {
            var track = Track(id);
            var theme = Theme(id);
            var plan = Plan(id);
            foreach (var prop in plan)
            {
                var ground = GroundBuilder.HeightAt(track, prop.Position.x, prop.Position.z);
                if (theme.Prop(prop.PropId).Floats) Assert.Less(ground, GroundBuilder.WaterLevel(track), prop.PropId);
                else
                {
                    Assert.AreEqual(ground, prop.Position.y, 0.5f, prop.PropId);
                    Assert.Greater(ground, GroundBuilder.WaterLevel(track), $"{prop.PropId} stands in the water");
                }
            }
            for (var i = 0; i < plan.Count; i++)
                for (var j = 0; j < i; j++)
                {
                    var away = plan[i].Position - plan[j].Position;
                    var room = Size(theme, plan[i].PropId).radius * plan[i].Scale
                        + Size(theme, plan[j].PropId).radius * plan[j].Scale;
                    Assert.GreaterOrEqual(new Vector2(away.x, away.z).magnitude, room - 0.01f,
                        $"{plan[i].PropId} in {plan[j].PropId}");
                }
        }

        [Test]
        public void Plan_SameSeed_SamePlan()
        {
            CollectionAssert.AreEqual(Plan("skypark", 7).ToArray(), Plan("skypark", 7).ToArray());
            CollectionAssert.AreNotEqual(Plan("skypark", 7).ToArray(), Plan("skypark", 8).ToArray());
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Theme_KnowsEveryPropItUses(string id)
        {
            var theme = Theme(id);
            foreach (var prop in theme.Bands.SelectMany(band => band.Props).Concat(theme.Landmarks.Select(mark => mark.PropId)))
                Assert.IsNotNull(theme.Prop(prop), prop);
            Assert.AreEqual(theme.Landmarks.Count, Plan(id).Count(prop => theme.Landmarks.Any(mark => mark.PropId == prop.PropId)));
        }

        /// <summary>A build drops the drawing of many at once unless a saved material uses it: then no prop shows.</summary>
        [TestCase("ToonInstanced", false)]
        [TestCase("ToonInstancedEmissive", true)]
        public void InstancedToon_IsKeptInBuilds(string name, bool glows)
        {
            var kept = Resources.Load<Material>("ShaderKeep/" + name);
            Assert.IsNotNull(kept);
            Assert.AreEqual("Hoverboard/Toon", kept.shader.name);
            Assert.IsTrue(kept.enableInstancing);
            Assert.AreEqual(glows, kept.IsKeywordEnabled("_EMISSION"));
        }

        [TestCaseSource(nameof(TrackIds))]
        public void View_DrawsEveryProp(string id)
        {
            var track = Track(id);
            var look = _made.Add(track.IsNight ? WorldLook.Night() : WorldLook.Day());
            var root = _made.Add(new GameObject("World"));
            var view = SceneryView.Build(root.transform, root.AddComponent<GeneratedAssets>(), track, look);
            Assert.AreEqual(view.Planned, view.Drawn);
            Assert.Greater(view.Drawn, 100);
        }
    }
}
