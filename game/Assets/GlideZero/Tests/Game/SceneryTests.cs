using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Cameras;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    public class SceneryTests
    {
        static readonly string[] TrackIds = { "skypark", "neon", "alleys", "neon-city" };

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        static TrackDefinition Track(string id) =>
            id == "neon" ? TrackLibrary.NeonDistrict()
            : id == "neon-city" ? TrackLibrary.NeonCity()
            : id == "alleys" ? TrackLibrary.BackAlleys() : TrackLibrary.SkyPark();

        static SceneryTheme Theme(string id) => SceneryThemes.Of(Track(id));

        static (float radius, float height) Size(string id) => SceneryView.SizeOf(ArtLibrary.Load(), id);

        static IReadOnlyList<PropPlacement> Plan(string id, uint seed = 1) =>
            SceneryPlanner.Plan(Track(id), Theme(id), Size, seed);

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
                    var (radius, height) = Size(prop.PropId);
                    Assert.IsFalse(SightLine.Blocks(track, prop.Position, radius * prop.Scale, height * prop.Scale),
                        $"seed {seed}: {prop.PropId} at {prop.Position}");
                }
        }

        /// <summary>Camera A, the default, looks the same way all race long: what is hidden from it is hidden on every lap.</summary>
        [TestCaseSource(nameof(TrackIds))]
        public void Plan_NeverHidesTheRoad_FromCameraA(string id)
        {
            var track = Track(id);
            var map = RoadMap.Of(track);
            var s = CameraModes.QuarterView;
            var forward = SimToUnity.ToUnity(track.Main.Sample(0f).Forward);
            var ahead = new Vector3(forward.x, 0f, forward.z).normalized;
            var hiding = new List<string>();
            var plan = Plan(id);
            foreach (var prop in plan)
            {
                var (radius, height) = Size(prop.PropId);
                var deepest = float.MaxValue;
                for (var up = 0f; up <= height * prop.Scale; up += 0.5f)
                {
                    var hidden = prop.Position + ahead * (up * s.Back / s.Up);
                    deepest = Mathf.Min(deepest, map.Beyond(hidden.x, hidden.z));
                }
                if (deepest < 0f) hiding.Add($"{prop.PropId} ({radius * prop.Scale:F1} m round, {height * prop.Scale:F1} m high): {-deepest:F1} m");
            }
            Assert.IsEmpty(hiding, $"{hiding.Count} of {plan.Count}");
        }

        [TestCaseSource(nameof(TrackIds))]
        public void Plan_StillFillsTheRoadside(string id)
        {
            var track = Track(id);
            var near = SceneryTheme.Bands[0];
            var nearProps = new HashSet<string>(Theme(id).Zones.SelectMany(zone => zone.Props[0]));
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
                var radius = Size(prop.PropId).radius * prop.Scale;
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
                    var radius = Size(prop.PropId).radius * prop.Scale;
                    foreach (var way in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                    {
                        var foot = prop.Position + way * (radius + 1f);
                        Assert.Greater(GroundBuilder.HeightAt(track, foot.x, foot.z), GroundBuilder.WaterLevel(track),
                            $"{prop.PropId} stands in the water");
                    }
                }
            }
            for (var i = 0; i < plan.Count; i++)
                for (var j = 0; j < i; j++)
                {
                    var away = plan[i].Position - plan[j].Position;
                    var room = Size(plan[i].PropId).radius * plan[i].Scale
                        + Size(plan[j].PropId).radius * plan[j].Scale;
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
            foreach (var prop in theme.Zones.SelectMany(zone => zone.Props).SelectMany(band => band).Concat(theme.Landmarks.Select(mark => mark.PropId)))
                Assert.IsNotNull(theme.Prop(prop), prop);
            Assert.AreEqual(theme.Landmarks.Count, Plan(id).Count(prop => theme.Landmarks.Any(mark => mark.PropId == prop.PropId)));
        }

        [Test]
        public void SkyPark_IsDressed() => IsDressed("skypark");

        [Test]
        public void NeonDistrict_IsDressed() => IsDressed("neon");

        [Test]
        public void BackAlleys_IsDressed() => IsDressed("alleys");

        [Test]
        public void NeonCity_IsDressed() => IsDressed("neon-city");

        [Test]
        public void NightSigns_TextStaysBelowBloom()
        {
            var track = Track("neon");
            var parent = _made.Add(new GameObject("Signs"));
            var look = WorldLook.Night();
            try
            {
                TrackSigns.Build(parent.transform, parent.AddComponent<GeneratedAssets>(), track, look);
                var texts = parent.GetComponentsInChildren<TextMesh>();
                Assert.GreaterOrEqual(SceneryThemes.NeonDistrict.Signs.Count, 3);
                foreach (var sign in SceneryThemes.NeonDistrict.Signs)
                    Assert.IsTrue(texts.Any(text => text.text == sign.Text), sign.Text);
                foreach (var text in texts)
                {
                    var material = text.GetComponent<MeshRenderer>().sharedMaterial;
                    Assert.Less(ViewTestObjects.MaxChannel(material.color * text.color), 1f, text.text);
                    Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"), text.text);
                }
            }
            finally
            {
                look.DestroyMaterials();
            }
        }

        [Test]
        public void ThemeSigns_KeepOffTheRoadAndOutOfSightLines()
        {
            var track = Track("neon");
            foreach (var sign in SceneryThemes.NeonDistrict.Signs)
            {
                var (at, radius) = TrackSigns.Footprint(track, sign);
                var foot = new Vector3(at.x, 0f, at.y);
                foot.y = GroundBuilder.HeightAt(track, at.x, at.y);
                Assert.Greater(DistanceToRoads(track, foot), radius, sign.Text);
                Assert.IsFalse(SightLine.Blocks(track, foot, radius, TrackSigns.ThemeSignHeight), sign.Text);
                Assert.IsTrue(TrackSigns.Footprints(track).Any(taken => taken.at == at), "props keep clear of it");
            }
        }

        [Test]
        public void NightProps_OnlyTheirBrightPaintGlows()
        {
            var source = ViewMaterials.Toon("Prop", Color.white);
            var glowing = ViewMaterials.NeonPaint(source, 2f);
            try
            {
                Assert.IsTrue(glowing.IsKeywordEnabled("_EMISSION"));
                Assert.Greater(glowing.GetFloat("_GlowFrom"), 0.5f, "dark and pale paint stays unlit");
                Assert.Zero(source.GetFloat("_GlowFrom"));
            }
            finally
            {
                ViewMaterials.Destroy(source);
                ViewMaterials.Destroy(glowing);
            }
        }

        /// <summary>The roadside is full and varied all the way round.</summary>
        static void IsDressed(string id)
        {
            var track = Track(id);
            var theme = Theme(id);
            var library = ArtLibrary.Load();
            var plan = SceneryPlanner.Plan(track, theme,
                prop => (library.Prop(prop).Radius, library.Prop(prop).Height), SceneryView.Seed);
            var places = plan.Select(prop => (prop.PropId, Place: NearestOnMain(track, prop.Position))).ToArray();
            for (var from = 0f; from < track.LapLength; from += 10f)
            {
                var here = places.Where(prop => prop.Place.beyond <= 25f
                    && Mathf.Repeat(prop.Place.s - from, track.LapLength) < 50f).ToArray();
                Assert.GreaterOrEqual(here.Length, 8, $"from {from} m");
                foreach (var same in here.GroupBy(prop => prop.PropId))
                    Assert.LessOrEqual(same.Count(), 3, $"{same.Key} from {from} m");
            }
        }

        static (float s, float beyond) NearestOnMain(TrackDefinition track, Vector3 point)
        {
            var best = (s: 0f, beyond: float.MaxValue);
            for (var s = 0f; s < track.LapLength; s += 1f)
            {
                var away = point - At(track.Main, s, 0f);
                var beyond = new Vector2(away.x, away.z).magnitude - track.Main.Sample(s).HalfWidth;
                if (beyond < best.beyond) best = (s, beyond);
            }
            return best;
        }

        /// <summary>A build drops the drawing of many at once unless a saved material uses it: then no prop shows.</summary>
        [TestCase("ToonInstanced", false)]
        [TestCase("ToonInstancedEmissive", true)]
        public void InstancedToon_IsKeptInBuilds(string name, bool glows)
        {
            var kept = Resources.Load<Material>("ShaderKeep/" + name);
            Assert.IsNotNull(kept);
            Assert.AreEqual("GlideZero/Toon", kept.shader.name);
            Assert.IsTrue(kept.enableInstancing);
            Assert.AreEqual(glows, kept.IsKeywordEnabled("_EMISSION"));
        }

        [TestCaseSource(nameof(TrackIds))]
        public void View_DrawsEveryProp(string id)
        {
            var track = Track(id);
            var look = _made.Add(WorldLook.For(track));
            var root = _made.Add(new GameObject("World"));
            var view = SceneryView.Build(root.transform, root.AddComponent<GeneratedAssets>(), track, look);
            Assert.AreEqual(view.Planned, view.Drawn);
            Assert.Greater(view.Drawn, 100);
        }
    }
}
