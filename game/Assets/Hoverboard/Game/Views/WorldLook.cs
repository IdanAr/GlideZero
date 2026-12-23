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
        static readonly int HazeColor = Shader.PropertyToID("_HazeColor");
        static readonly int HazeRange = Shader.PropertyToID("_HazeRange");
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

        public Material Ground { get; private set; }
        public Material Water { get; private set; }
        public Material SkyBox { get; private set; }

        /// <summary>For props whose models aren't made yet.</summary>
        public Material StandIn { get; private set; }

        /// <summary>The light that falls on the ground along the left and the right of the road.</summary>
        public Color LampLeft { get; private set; }
        public Color LampRight { get; private set; }

        /// <summary>The colour of the horizon, and of what is far away.</summary>
        public Color Sky { get; private set; }

        /// <summary>Zero for a look without bloom.</summary>
        public float BloomIntensity { get; private set; }

        public bool IsNight { get; private set; }

        Color _sunColor;
        float _sunIntensity;
        Color _ambient;
        float _haze;
        float _hazeFrom;
        float _hazeTo;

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
            Ground = Land("grass-day", "#6CBF3C", "paving-day", "#FFF3DF", "#FFE2A8"),
            Water = ViewMaterials.Custom(ViewMaterials.WaterShader, "Water", ("_BaseColor", "#2CC4EC"),
                ("_DeepColor", "#22B4E2"), ("_GlintColor", "#C8F4FF"), ("_GlintColorB", "#C8F4FF"),
                ("_FoamColor", "#F2FDFF")),
            SkyBox = SkyOf("#BFEAFF", "#3FA4FF", "#FFFFFF", clouds: 1f, stars: 0f),
            StandIn = ViewMaterials.Toon("StandIn", ViewMaterials.Hex("#C9CDD8")),
            Sky = ViewMaterials.Hex("#BFEAFF"),
            _haze = 0.85f,
            _hazeFrom = 90f,
            _hazeTo = 420f,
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
            Ground = Land("grass-night", "#12343A", "paving-night", "#8A5BB0", "#3E3A66"),
            Water = ViewMaterials.Custom(ViewMaterials.WaterShader, "Water", ("_BaseColor", "#101A52"),
                ("_DeepColor", "#0C1444"), ("_GlintColor", "#1FB6E0"), ("_GlintColorB", "#E03AB8"),
                ("_FoamColor", "#2F7FA8")),
            SkyBox = SkyOf("#2A1B5C", "#070512", "#2A1B5C", clouds: 0f, stars: 0.8f),
            StandIn = ViewMaterials.Toon("StandIn", ViewMaterials.Hex("#4A4A66")),
            LampLeft = ViewMaterials.Hex("#FF2BD6"),
            LampRight = ViewMaterials.Hex("#00C8FF"),
            Sky = ViewMaterials.Hex("#2A1B5C"),
            _haze = 0.9f,
            _hazeFrom = 60f,
            _hazeTo = 300f,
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

        static Material Land(string texture, string plain, string patch, string rim, string shore)
        {
            var library = ArtLibrary.Load();
            var material = Painted("Ground", texture, plain);
            material.SetFloat("_Ground", 1f);
            material.SetTexture("_PatchMap", library != null ? library.Texture(patch) : null);
            material.SetColor("_PatchRim", ViewMaterials.Hex(rim));
            material.SetColor("_ShoreColor", ViewMaterials.Hex(shore));
            return material;
        }

        static Material SkyOf(string horizon, string top, string cloud, float clouds, float stars)
        {
            var material = ViewMaterials.Custom(ViewMaterials.SkyShader, "SkyBox", ("_HorizonColor", horizon),
                ("_TopColor", top), ("_CloudColor", cloud));
            material.SetFloat("_Clouds", clouds);
            material.SetFloat("_Stars", stars);
            return material;
        }

        static void SetHaze(Color color, float thickness, float from, float to)
        {
            // Global colours, unlike a material's, aren't turned into linear light by themselves.
            var haze = color.linear;
            haze.a = thickness;
            Shader.SetGlobalColor(HazeColor, haze);
            Shader.SetGlobalVector(HazeRange, new Vector4(from, 1f / Mathf.Max(to - from, 1f), 0f, 0f));
        }

        static Material Scrolling(Material material)
        {
            material.SetVector("_Scroll", new Vector4(0f, PadScroll, 0f, 0f));
            return material;
        }

        public void ApplyToScene(Camera cam, Light sun)
        {
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = Sky;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = BloomIntensity > 0f;

            sun.color = _sunColor;
            sun.intensity = _sunIntensity;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ambient;
            RenderSettings.skybox = SkyBox;
            SetHaze(Sky, _haze, _hazeFrom, _hazeTo);

            if (BloomIntensity > 0f) ApplyBloom();
            else RemoveBloom();
        }

        /// <summary>
        /// Takes any look's bloom, sky and haze out of the scene and turns the camera's
        /// post-processing off, so that nothing of a race's look outlives it.
        /// </summary>
        public static void ClearFromScene(Camera cam)
        {
            if (cam != null)
            {
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
            }
            RenderSettings.skybox = null;
            SetHaze(Color.black, 0f, 0f, 1f);
            RemoveBloom();
        }

        /// <summary>For whoever made the look, once nothing draws with it.</summary>
        public void DestroyMaterials()
        {
            foreach (var material in new[]
                { Road, Planks, PlankEdge, Wall, Ramp, Pad, Box, StartLine, Post, NeonEdge, NeonLeft,
                    Ground, Water, SkyBox, StandIn })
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
