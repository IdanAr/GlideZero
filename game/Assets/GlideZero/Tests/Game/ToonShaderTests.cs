using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Tests
{
    public class ToonShaderTests
    {
        const string ShaderName = "GlideZero/Toon";

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        Material Toon(float emission = 0f, float outlinePixels = 0f, Texture2D map = null) =>
            _made.Add(ViewMaterials.Toon("x", Color.red, emission, outlinePixels, map));

        [Test]
        public void Toon_CompilesWithoutErrors()
        {
            var shader = Shader.Find(ShaderName);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));

            var passes = Passes(shader).Select(pass => pass.Name).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "Forward", "Outline", "ShadowCaster", "DepthOnly", "DepthNormals" }, passes);
        }

        // Tests run without graphics, where importing a shader compiles little of it.
        [Test]
        public void Toon_EveryPassCompilesForMetal()
        {
            var forward = new[]
            {
                "_EMISSION", "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_SHADOWS_SOFT",
            };
            foreach (var pass in Passes(Shader.Find(ShaderName)))
            foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
            foreach (var keywords in new[] { new string[0], pass.Name == "Forward" ? forward : new[] { "INSTANCING_ON" } })
            {
                var result = pass.CompileVariant(stage, keywords, ShaderCompilerPlatform.Metal, BuildTarget.StandaloneOSX);
                Assert.IsTrue(result.Success, $"{pass.Name} {stage}: "
                    + string.Join("\n", result.Messages.Select(message => message.message)));
            }
        }

        [Test]
        public void Toon_NoOutline_DisablesThePass()
        {
            Assert.IsFalse(ViewMaterials.OutlineEnabled(Toon()));

            var outlined = Toon(outlinePixels: 2f);
            Assert.IsTrue(ViewMaterials.OutlineEnabled(outlined));
            Assert.AreEqual(2f, outlined.GetFloat("_OutlinePixels"));
        }

        [Test]
        public void Toon_OutlineSwitch_IsTheOutlinePassLightMode()
        {
            var outline = Passes(Shader.Find(ShaderName)).Single(pass => pass.Name == "Outline");
            // Unity keeps the tag in upper case and matches it either way.
            StringAssert.AreEqualIgnoringCase(ViewMaterials.OutlineLightMode,
                outline.FindTagValue(new ShaderTagId("LightMode")).name);
        }

        [Test]
        public void Toon_Emission_IsColourTimesIntensity()
        {
            var glowing = Toon(emission: 2f);
            Assert.AreEqual(2f, glowing.GetColor("_EmissionColor").r);
            Assert.IsTrue(glowing.IsKeywordEnabled("_EMISSION"));
            Assert.IsFalse(Toon().IsKeywordEnabled("_EMISSION"));
        }

        [Test]
        public void Toon_TakesColourAndMap()
        {
            var map = _made.Add(new Texture2D(2, 2));
            var material = Toon(map: map);
            Assert.AreEqual(Color.red, material.color);
            Assert.AreSame(map, material.mainTexture);
        }

        [Test]
        public void Smooth_GivesEveryCornerOfACubeOneDirection()
        {
            var source = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var smooth = _made.Add(Object.Instantiate(source));
            OutlineMesh.WriteSmoothNormals(smooth);

            var vertices = smooth.vertices;
            var tangents = smooth.tangents;
            Assert.AreEqual(source.vertexCount, tangents.Length);
            for (var i = 0; i < vertices.Length; i++)
                Assert.Less(Vector3.Distance(vertices[i].normalized, tangents[i]), 0.001f, $"vertex {i}");
        }

        [Test]
        public void Riders_AreToonWithOutlines_RoadHasNone()
        {
            var track = TrackLibrary.SkyPark();
            var rider = _made.Add(new GameObject("Rider")).AddComponent<RiderView>();
            rider.Init(track, new RiderEntry { Name = "A", Board = Boards.Allround }, 0, night: false);
            // Ink goes round things, not round light.
            foreach (var part in rider.Pose.GetComponentsInChildren<Renderer>())
                if (part.name == RiderModel.GlowPart) Assert.IsFalse(ViewMaterials.OutlineEnabled(part.sharedMaterial));
                else AssertOutline(part.sharedMaterial, 2f);

            foreach (var look in new[] { _made.Add(WorldLook.Day()), _made.Add(WorldLook.Night()) })
            {
                foreach (var plain in new[] { look.Road, look.Wall, look.Ramp, look.Pad })
                {
                    Assert.AreEqual(ShaderName, plain.shader.name, plain.name);
                    Assert.IsFalse(ViewMaterials.OutlineEnabled(plain), plain.name);
                }
            }
        }

        // Trails are wide and overlap, so a bright one blooms over the riders in it.
        [Test]
        public void NightTrails_GlowOnlyALittle()
        {
            for (var outfit = 0; outfit < 3; outfit++)
            {
                var rider = _made.Add(new GameObject("Rider")).AddComponent<RiderView>();
                rider.Init(TrackLibrary.NeonDistrict(), new RiderEntry { Name = "A", Board = Boards.Allround, Look = RiderLook.Whole(outfit) },
                    0, night: true);
                var trail = rider.Trail;

                // As the shader gets it: Unity turns a material's colour into linear light.
                var brightest = ViewTestObjects.MaxChannel(trail.sharedMaterial.color.linear);
                Assert.Greater(brightest, 1f, $"outfit {outfit}");
                Assert.Less(brightest, 1.3f, $"outfit {outfit}");
            }
        }

        static void AssertOutline(Material material, float pixels)
        {
            Assert.AreEqual(ShaderName, material.shader.name, material.name);
            Assert.IsTrue(ViewMaterials.OutlineEnabled(material), material.name);
            Assert.AreEqual(pixels, material.GetFloat("_OutlinePixels"), material.name);
        }

        static IEnumerable<ShaderData.Pass> Passes(Shader shader)
        {
            var subshader = ShaderUtil.GetShaderData(shader).GetSubshader(0);
            for (var i = 0; i < subshader.PassCount; i++) yield return subshader.GetPass(i);
        }
    }
}
