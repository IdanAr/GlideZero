using Hoverboard.Game.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hoverboard.Game.Tests
{
    public class WorldLookTests
    {
        const string VolumeName = "WorldLook.Volume";

        readonly ViewTestObjects _made = new ViewTestObjects();
        AmbientMode _ambientMode;
        Color _ambientLight;
        Material _skybox;

        [SetUp]
        public void SetUp()
        {
            _ambientMode = RenderSettings.ambientMode;
            _ambientLight = RenderSettings.ambientLight;
            _skybox = RenderSettings.skybox;
        }

        [TearDown]
        public void TearDown()
        {
            var volume = GameObject.Find(VolumeName);
            if (volume != null) Object.DestroyImmediate(volume);
            _made.DestroyAll();
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientLight = _ambientLight;
            RenderSettings.skybox = _skybox;
        }

        (Camera, Light) Scene()
        {
            var cam = _made.Add(new GameObject("Cam")).AddComponent<Camera>();
            var sun = _made.Add(new GameObject("Sun")).AddComponent<Light>();
            sun.type = LightType.Directional;
            return (cam, sun);
        }

        static int VolumeCount()
        {
            var count = 0;
            foreach (var volume in Object.FindObjectsByType<Volume>())
                if (volume.name == VolumeName) count++;
            return count;
        }

        [Test]
        public void Night_HasBloomVolume_Day_DoesNot()
        {
            var (cam, sun) = Scene();
            var night = _made.Add(WorldLook.Night());
            night.ApplyToScene(cam, sun);
            night.ApplyToScene(cam, sun);

            Assert.AreEqual(1, VolumeCount());
            var volume = GameObject.Find(VolumeName).GetComponent<Volume>();
            Assert.IsTrue(volume.isGlobal);
            Assert.IsTrue(volume.sharedProfile.TryGet<Bloom>(out var bloom));
            Assert.IsTrue(bloom.threshold.overrideState);
            Assert.AreEqual(1.0f, bloom.threshold.value);
            Assert.IsTrue(bloom.intensity.overrideState);
            Assert.AreEqual(0.75f, bloom.intensity.value);
            Assert.AreEqual(0.75f, night.BloomIntensity);
            Assert.IsTrue(cam.GetUniversalAdditionalCameraData().renderPostProcessing);

            var day = _made.Add(WorldLook.Day());
            day.ApplyToScene(cam, sun);

            Assert.AreEqual(0, VolumeCount());
            Assert.AreEqual(0f, day.BloomIntensity);
            Assert.IsFalse(cam.GetUniversalAdditionalCameraData().renderPostProcessing);
        }

        // A build drops the kinds of bloom that no profile saved in the project uses, and the
        // night's profile exists only in code: without this one the night has no glow.
        [Test]
        public void NightBloom_IsKeptInBuilds()
        {
            var (cam, sun) = Scene();
            _made.Add(WorldLook.Night()).ApplyToScene(cam, sun);
            GameObject.Find(VolumeName).GetComponent<Volume>().sharedProfile.TryGet<Bloom>(out var used);

            var kept = Resources.Load<VolumeProfile>("ShaderKeep/NightBloom");
            Assert.IsNotNull(kept);
            Assert.IsTrue(kept.TryGet<Bloom>(out var bloom));
            Assert.IsTrue(bloom.IsActive());
            Assert.AreEqual(used.highQualityFiltering.value, bloom.highQualityFiltering.value);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BloomAssets_GoWithTheirVolume(bool byApplyingDay)
        {
            var (cam, sun) = Scene();
            _made.Add(WorldLook.Night()).ApplyToScene(cam, sun);
            var volume = GameObject.Find(VolumeName);
            var profile = volume.GetComponent<Volume>().sharedProfile;
            Assert.IsTrue(profile.TryGet<Bloom>(out var bloom));

            if (byApplyingDay) _made.Add(WorldLook.Day()).ApplyToScene(cam, sun);
            else Object.DestroyImmediate(volume);

            Assert.IsTrue(profile == null, "the profile outlived its volume");
            Assert.IsTrue(bloom == null, "the bloom outlived its volume");
        }

        [Test]
        public void ApplyToScene_PaintsTheSkyAndSetsTheSun()
        {
            var (cam, sun) = Scene();

            var day = _made.Add(WorldLook.Day());
            day.ApplyToScene(cam, sun);
            Assert.AreEqual(CameraClearFlags.Skybox, cam.clearFlags);
            Assert.AreEqual(day.Sky, cam.backgroundColor);
            var daylight = sun.intensity;
            var dayAmbient = RenderSettings.ambientLight;

            var night = _made.Add(WorldLook.Night());
            night.ApplyToScene(cam, sun);
            Assert.AreEqual(night.Sky, cam.backgroundColor);
            Assert.Less(sun.intensity, 0.5f * daylight);
            Assert.Less(RenderSettings.ambientLight.grayscale, 0.5f * dayAmbient.grayscale);
        }

        [Test]
        public void DayIsBrightAndUnlit_NightHasADarkRoadAndNeonEdges()
        {
            var day = _made.Add(WorldLook.Day());
            var night = _made.Add(WorldLook.Night());

            foreach (var material in new[] { day.Road, day.Wall, day.Ramp, day.Pad, day.Box, day.NeonEdge })
                Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"), material.name);
            Assert.AreEqual("road-night", night.Road.mainTexture.name);
            Assert.AreEqual("road-day", day.Road.mainTexture.name);
            Assert.IsTrue(night.NeonEdge.IsKeywordEnabled("_EMISSION"));
            var glow = night.NeonEdge.GetColor("_EmissionColor");
            Assert.AreEqual(4f * ViewTestObjects.MaxChannel(night.NeonEdge.color),
                ViewTestObjects.MaxChannel(glow), 0.01f);
        }

        [Test]
        public void NightSign_TextAndPanelBelowBloomThreshold_FrameAbove()
        {
            var sign = _made.Add(SignFactory.Create("BOOST", Color.cyan, night: true));

            var text = sign.GetComponentInChildren<TextMesh>();
            AssertColour("#9A96B0", text.GetComponent<MeshRenderer>().sharedMaterial.color * text.color);
            Assert.AreEqual(96, text.fontSize);
            Assert.AreEqual(0.05f, text.characterSize);
            Assert.AreEqual(SignFactory.FontId, text.font.name);
            AssertDark(text.GetComponent<MeshRenderer>().sharedMaterial);
            Assert.LessOrEqual(ViewTestObjects.MaxChannel(text.color), 1f);

            var panel = sign.transform.Find("Panel").GetComponent<MeshRenderer>().sharedMaterial;
            AssertColour("#0C0818", panel.color);
            AssertDark(panel);
            Assert.AreEqual("Universal Render Pipeline/Unlit", panel.shader.name);

            var frame = sign.transform.Find("Frame");
            Assert.AreEqual(4, frame.childCount);
            foreach (var renderer in frame.GetComponentsInChildren<MeshRenderer>())
            {
                var material = renderer.sharedMaterial;
                Assert.IsTrue(material.IsKeywordEnabled("_EMISSION"));
                Assert.Greater(ViewTestObjects.MaxChannel(material.GetColor("_EmissionColor")), 1f);
            }
        }

        [Test]
        public void Sign_FromBehind_ShowsNoText()
        {
            var sign = _made.Add(SignFactory.Create("BOOST", Color.cyan, night: true));
            var panel = sign.transform.Find("Panel");
            var text = sign.GetComponentInChildren<TextMesh>();

            // Solid, so its back is drawn too and hides the text in front of it.
            var mesh = panel.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(System.Array.Exists(mesh.normals, normal => normal.z > 0.9f), "a back");
            var bounds = panel.GetComponent<MeshRenderer>().bounds;
            Assert.Less(text.transform.position.z, bounds.min.z, "the text is in front of the panel");
        }

        [Test]
        public void DestroyMaterials_LeavesNone()
        {
            foreach (var look in new[] { WorldLook.Day(), WorldLook.Night() })
            {
                var all = new[] { look.Road, look.Planks, look.PlankEdge, look.Wall, look.Ramp, look.Pad, look.Box,
                    look.NeonEdge, look.NeonLeft, look.StartLine, look.Post, look.Ground, look.Water, look.SkyBox, look.StandIn };
                foreach (var material in all) Assert.IsTrue(material != null);
                look.DestroyMaterials();
                foreach (var material in all) Assert.IsTrue(material == null);
            }
        }

        [Test]
        public void SignText_IsHiddenByWhatStandsInFrontOfIt()
        {
            var sign = _made.Add(SignFactory.Create("BOOST", Color.cyan, night: true));
            var text = sign.GetComponentInChildren<TextMesh>();
            var material = text.GetComponent<MeshRenderer>().sharedMaterial;

            // The font's own shader always draws on top; UI/Default takes a depth test.
            Assert.AreEqual("UI/Default", material.shader.name);
            Assert.AreEqual((int)CompareFunction.LessEqual, material.GetInt("unity_GUIZTestMode"));
            Assert.AreEqual(new Vector4(1f, 1f, 1f, 0f), material.GetVector("_TextureSampleAdd"));
            Assert.AreSame(text.font.material.mainTexture, material.mainTexture);
        }

        [Test]
        public void DaySign_NothingEmissive()
        {
            var sign = _made.Add(SignFactory.Create("Sky Park", new Color(1f, 0.5f, 0f), night: false));

            var renderers = sign.GetComponentsInChildren<MeshRenderer>();
            Assert.AreEqual(6, renderers.Length);
            foreach (var renderer in renderers) AssertDark(renderer.sharedMaterial);

            var text = sign.GetComponentInChildren<TextMesh>();
            AssertColour("#202020", text.GetComponent<MeshRenderer>().sharedMaterial.color * text.color);
            AssertColour("#FFFFFF", sign.transform.Find("Panel").GetComponent<MeshRenderer>().sharedMaterial.color);
        }

        static void AssertDark(Material material)
        {
            Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"), material.name);
            foreach (var property in new[] { "_BaseColor", "_Color" })
                if (material.HasProperty(property))
                    Assert.LessOrEqual(ViewTestObjects.MaxChannel(material.GetColor(property)), 1f, material.name);
        }

        static void AssertColour(string html, Color actual)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(html, out var expected));
            Assert.AreEqual(expected.r, actual.r, 0.01f, html);
            Assert.AreEqual(expected.g, actual.g, 0.01f, html);
            Assert.AreEqual(expected.b, actual.b, 0.01f, html);
        }
    }
}
