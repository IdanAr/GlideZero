using System;
using Hoverboard.Game.Art;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hoverboard.Game.Views
{
    /// <summary>The materials, sky and lighting of a day or a night race.</summary>
    public sealed class WorldLook
    {
        const string VolumeName = "WorldLook.Volume";
        const float BloomThreshold = 1.0f;
        internal const float NightBloom = 0.75f;
        const float NeonIntensity = 4f;
        // Any brighter and pink burns out to white.
        const float PinkNeonIntensity = 1.8f;
        const float PlankEdgeGlow = 2f;
        const float PadGlow = 1.5f;
        // Its arrows show up in the dark and stay under the bloom.
        const float RampGlow = 0.6f;
        const float BoxOutline = 1.5f;
        /// <summary>Repeats a second. The picture moves on when the point it is read from moves back.</summary>
        const float PadScroll = -1.5f;

        public Material Road { get; private set; }
        public Material Planks { get; private set; }

        /// <summary>The raised strips along a shortcut, whose edges have no walls.</summary>
        public Material PlankEdge { get; private set; }

        public Material Wall { get; private set; }
        public Material Ramp { get; private set; }
        public Material Pad { get; private set; }
        public Material Box { get; private set; }
        public Material StartLine { get; private set; }

        /// <summary>What holds up signs and start towers.</summary>
        public Material Post { get; private set; }

        /// <summary>The tube along the right wall.</summary>
        public Material NeonEdge { get; private set; }

        /// <summary>The tube along the left wall: another colour, so a rider knows which way they face.</summary>
        public Material NeonLeft { get; private set; }

        public Color Sky { get; private set; }

        /// <summary>Zero for a look without bloom.</summary>
        public float BloomIntensity { get; private set; }

        public bool IsNight { get; private set; }

        Color _sunColor;
        float _sunIntensity;
        Color _ambient;

        WorldLook()
        {
        }

        public static WorldLook Day() => new WorldLook
        {
            Road = Painted("Road", "road-day", "#67748F"),
            Planks = Painted("Planks", "planks-day", "#D39A5F"),
            PlankEdge = ViewMaterials.Toon("PlankEdge", ViewMaterials.Hex("#FFF3DF")),
            Wall = Painted("Wall", "barrier-day", "#FF6FB0"),
            Ramp = Painted("Ramp", "ramp-day", "#FFB81C"),
            Pad = Scrolling(Painted("Pad", "pad", "#19E0C0")),
            Box = ViewMaterials.Toon("Box", ViewMaterials.Hex("#B04CFF"), outlinePixels: BoxOutline),
            StartLine = Painted("StartLine", "checker", "#FFFFFF"),
            Post = ViewMaterials.Toon("Post", ViewMaterials.Hex("#7A4A86")),
            NeonEdge = ViewMaterials.Toon("NeonEdge", ViewMaterials.Hex("#FFFFFF")),
            NeonLeft = ViewMaterials.Toon("NeonLeft", ViewMaterials.Hex("#FFFFFF")),
            Sky = ViewMaterials.Hex("#6EC6FF"),
            BloomIntensity = 0f,
            IsNight = false,
            _sunColor = ViewMaterials.Hex("#FFF4E0"),
            _sunIntensity = 1.3f,
            _ambient = ViewMaterials.Hex("#8C9AB4"),
        };

        public static WorldLook Night() => new WorldLook
        {
            Road = Painted("Road", "road-night", "#2F2B58"),
            Planks = Painted("Planks", "planks-night", "#4A3458"),
            PlankEdge = ViewMaterials.Toon("PlankEdge", ViewMaterials.Hex("#FFC24A"), PlankEdgeGlow),
            Wall = Painted("Wall", "barrier-night", "#2A2350"),
            Ramp = ViewMaterials.LightUp(Painted("Ramp", "ramp-night", "#34246E"), RampGlow),
            Pad = ViewMaterials.LightUp(Scrolling(Painted("Pad", "pad", "#19E0C0")), PadGlow),
            Box = ViewMaterials.Toon("Box", ViewMaterials.Hex("#FF2BD6"), 1.5f, BoxOutline),
            // Dim enough to stay out of the bloom.
            StartLine = Painted("StartLine", "checker", "#FFFFFF", tint: "#C8C8E0"),
            Post = ViewMaterials.Toon("Post", ViewMaterials.Hex("#3A2F66")),
            NeonEdge = ViewMaterials.Toon("NeonEdge", ViewMaterials.Hex("#00F0FF"), NeonIntensity),
            NeonLeft = ViewMaterials.Toon("NeonLeft", ViewMaterials.Hex("#FF2BD6"), PinkNeonIntensity),
            Sky = ViewMaterials.Hex("#070512"),
            BloomIntensity = NightBloom,
            IsNight = true,
            _sunColor = ViewMaterials.Hex("#8C99FF"),
            _sunIntensity = 0.3f,
            _ambient = ViewMaterials.Hex("#4A4670"),
        };

        /// <summary>A surface with a picture from the library, or in the plain colour without it.</summary>
        static Material Painted(string name, string texture, string plain, string tint = "#FFFFFF")
        {
            var library = ArtLibrary.Load();
            var map = library != null ? library.Texture(texture) : null;
            return ViewMaterials.Toon(name, ViewMaterials.Hex(map != null ? tint : plain), map: map);
        }

        static Material Scrolling(Material material)
        {
            material.SetVector("_Scroll", new Vector4(0f, PadScroll, 0f, 0f));
            return material;
        }

        public void ApplyToScene(Camera cam, Light sun)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = BloomIntensity > 0f;

            sun.color = _sunColor;
            sun.intensity = _sunIntensity;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ambient;

            if (BloomIntensity > 0f) ApplyBloom();
            else RemoveBloom();
        }

        /// <summary>
        /// Takes any look's bloom out of the scene and turns the camera's post-processing off,
        /// so that nothing of a race's look outlives it.
        /// </summary>
        public static void ClearFromScene(Camera cam)
        {
            if (cam != null) cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            RemoveBloom();
        }

        /// <summary>For whoever made the look, once nothing draws with it.</summary>
        public void DestroyMaterials()
        {
            foreach (var material in new[]
                { Road, Planks, PlankEdge, Wall, Ramp, Pad, Box, StartLine, Post, NeonEdge, NeonLeft })
                ViewMaterials.Destroy(material);
        }

        void ApplyBloom()
        {
            var existing = GameObject.Find(VolumeName);
            var volume = existing != null ? existing.GetComponent<Volume>() : CreateVolume();
            if (!volume.sharedProfile.TryGet<Bloom>(out var bloom))
                throw new InvalidOperationException($"{VolumeName} has no Bloom.");
            SetBloom(bloom, BloomIntensity);
        }

        /// <summary>
        /// ProjectSetup saves a profile set the same way, so a build keeps the shader variant.
        /// </summary>
        internal static void SetBloom(Bloom bloom, float intensity)
        {
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(intensity);
            // Thin neon lines flicker with the cheaper filter.
            bloom.highQualityFiltering.Override(true);
        }

        /// <summary>The object owns its profile and Bloom, so they go when it does.</summary>
        static Volume CreateVolume()
        {
            var go = new GameObject(VolumeName);
            var assets = go.AddComponent<GeneratedAssets>();
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            assets.Own(profile.Add<Bloom>());
            assets.Own(profile);

            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        static void RemoveBloom() => ViewMaterials.Destroy(GameObject.Find(VolumeName));
    }
}
