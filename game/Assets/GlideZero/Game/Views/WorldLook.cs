using System;
using GlideZero.Game.Art;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlideZero.Game.Views
{
    /// <summary>The materials, sky and lighting of a race: by day, by night or in the alleys.</summary>
    public sealed class WorldLook
    {
        const string VolumeName = "WorldLook.Volume";
        const float BloomThreshold = 1.0f;
        internal const float NightBloom = 0.75f;
        // Its lights are many and near, so each has less of a halo.
        const float CityBloom = 0.45f;
        const float StripGlow = 2f;
        const float NeonIntensity = 4f;
        // Any brighter and pink burns out to white.
        const float PinkNeonIntensity = 1.8f;
        const float PlankEdgeGlow = 2f;
        const float PadGlow = 1.5f;
        // Its arrows show up in the dark and stay under the bloom.
        const float RampGlow = 0.6f;
        static readonly int HazeColor = Shader.PropertyToID("_HazeColor");
        static readonly int HazeRange = Shader.PropertyToID("_HazeRange");
        static readonly int LookShade = Shader.PropertyToID("_LookShade");
        static readonly int LookThinner = Shader.PropertyToID("_LookThinner");
        /// <summary>Repeats a second. The picture moves on when the point it is read from moves back.</summary>
        const float PadScroll = -1.5f;

        public Material Road { get; private set; }
        public Material Planks { get; private set; }

        /// <summary>The raised strips along a shortcut, whose edges have no walls.</summary>
        public Material PlankEdge { get; private set; }

        public Material Wall { get; private set; }
        public Material Ramp { get; private set; }
        public Material Pad { get; private set; }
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

        /// <summary>The light that falls on the ground along the left and the right of the road.</summary>
        public Color LampLeft { get; private set; }
        public Color LampRight { get; private set; }

        /// <summary>How much of the road one picture of it covers.</summary>
        public float RoadPictureMetres { get; private set; } = 8f;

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
        float _sunHeight = 50f;
        /// <summary>Set for a look with shadows of its own colour and a hard edge, on everything there.</summary>
        Color? _shade;
        /// <summary>The share of every outline's width that is left out.</summary>
        float _thinner;

        WorldLook()
        {
        }

        public static WorldLook For(TrackDefinition track) =>
            track.Rules == RidingRules.Street ? track.IsNight ? City() : Alley() : track.IsNight ? Night() : Day();

        public static WorldLook Day() => new WorldLook
        {
            Road = Painted("Road", "road-day"),
            Planks = Painted("Planks", "planks-day"),
            PlankEdge = ViewMaterials.Toon("PlankEdge", ViewMaterials.Hex("#FFF3DF")),
            Wall = Painted("Wall", "barrier-day"),
            Ramp = Painted("Ramp", "ramp-day"),
            Pad = Scrolling(Painted("Pad", "pad")),
            StartLine = Painted("StartLine", "checker"),
            Post = ViewMaterials.Toon("Post", ViewMaterials.Hex("#7A4A86")),
            NeonEdge = ViewMaterials.Toon("NeonEdge", ViewMaterials.Hex("#FFFFFF")),
            NeonLeft = ViewMaterials.Toon("NeonLeft", ViewMaterials.Hex("#FFFFFF")),
            Ground = Land("grass-day", "paving-day", "#FFF3DF", "#FFE2A8"),
            Water = ViewMaterials.Custom(ViewMaterials.WaterShader, "Water", ("_BaseColor", "#2CC4EC"),
                ("_DeepColor", "#22B4E2"), ("_GlintColor", "#C8F4FF"), ("_GlintColorB", "#C8F4FF"),
                ("_FoamColor", "#F2FDFF")),
            SkyBox = SkyOf("#BFEAFF", "#3FA4FF", "#FFFFFF", clouds: 1f, stars: 0f),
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
            Road = Painted("Road", "road-night"),
            Planks = Painted("Planks", "planks-night"),
            PlankEdge = ViewMaterials.Toon("PlankEdge", ViewMaterials.Hex("#FFC24A"), PlankEdgeGlow),
            Wall = Painted("Wall", "barrier-night"),
            Ramp = ViewMaterials.LightUp(Painted("Ramp", "ramp-night"), RampGlow),
            Pad = ViewMaterials.LightUp(Scrolling(Painted("Pad", "pad")), PadGlow),
            // Dim enough to stay out of the bloom.
            StartLine = Painted("StartLine", "checker", tint: "#C8C8E0"),
            Post = ViewMaterials.Toon("Post", ViewMaterials.Hex("#3A2F66")),
            NeonEdge = ViewMaterials.Toon("NeonEdge", ViewMaterials.Hex("#00F0FF"), NeonIntensity),
            NeonLeft = ViewMaterials.Toon("NeonLeft", ViewMaterials.Hex("#FF2BD6"), PinkNeonIntensity),
            Ground = Land("grass-night", "paving-night", "#8A5BB0", "#3E3A66"),
            Water = ViewMaterials.Custom(ViewMaterials.WaterShader, "Water", ("_BaseColor", "#101A52"),
                ("_DeepColor", "#0C1444"), ("_GlintColor", "#1FB6E0"), ("_GlintColorB", "#E03AB8"),
                ("_FoamColor", "#2F7FA8")),
            SkyBox = SkyOf("#2A1B5C", "#070512", "#2A1B5C", clouds: 0f, stars: 0.8f),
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

        /// <summary>A late afternoon between sheds, drawn like an anime background: hard cool shadows and thin ink.</summary>
        public static WorldLook Alley() => new WorldLook
        {
            Road = Painted("Road", "road-alley"),
            RoadPictureMetres = 16f,
            Planks = Painted("Planks", "planks-day"),
            PlankEdge = ViewMaterials.Toon("PlankEdge", ViewMaterials.Hex("#C9C1B4")),
            Wall = Painted("Wall", "barrier-alley"),
            Ramp = Painted("Ramp", "ramp-alley"),
            Pad = Scrolling(Painted("Pad", "pad")),
            StartLine = Painted("StartLine", "checker"),
            Post = ViewMaterials.Toon("Post", ViewMaterials.Hex("#4A4E5C")),
            NeonEdge = ViewMaterials.Toon("NeonEdge", ViewMaterials.Hex("#F5B417")),
            NeonLeft = ViewMaterials.Toon("NeonLeft", ViewMaterials.Hex("#F5B417")),
            Ground = Slabs(Land("yard-alley", "gravel-alley", "#66645F", "#9D9C98")),
            Water = ViewMaterials.Custom(ViewMaterials.WaterShader, "Water", ("_BaseColor", "#4E93CF"),
                ("_DeepColor", "#3F80BC"), ("_GlintColor", "#B9E2F7"), ("_GlintColorB", "#B9E2F7"),
                ("_FoamColor", "#EAF8FF")),
            SkyBox = SkyOf("#CFE3EE", "#3E8FDB", "#FFF6E8", clouds: 1f, stars: 0f),
            Sky = ViewMaterials.Hex("#CFE3EE"),
            _haze = 0.8f,
            _hazeFrom = 90f,
            _hazeTo = 360f,
            BloomIntensity = 0f,
            IsNight = false,
            _sunColor = ViewMaterials.Hex("#FFE8C2"),
            _sunIntensity = 1.45f,
            _sunHeight = 35f,
            _ambient = ViewMaterials.Hex("#6A7396"),
            _shade = ViewMaterials.Hex("#4A5A9C"),
            _thinner = 0.5f,
        };

        /// <summary>A wet city at night, drawn like the alleys: hard shadows and thin ink, by the light of its signs.</summary>
        public static WorldLook City() => new WorldLook
        {
            Road = Painted("Road", "road-city"),
            RoadPictureMetres = 16f,
            Planks = Painted("Planks", "planks-night"),
            PlankEdge = ViewMaterials.Toon("PlankEdge", ViewMaterials.Hex("#FFC24A"), PlankEdgeGlow),
            Wall = Painted("Wall", "barrier-city"),
            Ramp = ViewMaterials.LightUp(Painted("Ramp", "ramp-city"), RampGlow),
            Pad = ViewMaterials.LightUp(Scrolling(Painted("Pad", "pad")), PadGlow),
            StartLine = Painted("StartLine", "checker", tint: "#C8C8E0"),
            Post = ViewMaterials.Toon("Post", ViewMaterials.Hex("#3A4262")),
            NeonEdge = Strip("NeonEdge", "strip-city-right"),
            NeonLeft = Strip("NeonLeft", "strip-city-left"),
            Ground = Slabs(Land("yard-city", "yard-city", "#3E4A70", "#2C3145")),
            Water = ViewMaterials.Custom(ViewMaterials.WaterShader, "Water", ("_BaseColor", "#0E1C3E"),
                ("_DeepColor", "#0A1530"), ("_GlintColor", "#1FB6E0"), ("_GlintColorB", "#B03AA8"),
                ("_FoamColor", "#2F6FA0")),
            SkyBox = SkyOf("#1C2450", "#060814", "#1C2450", clouds: 0f, stars: 0.15f),
            LampLeft = ViewMaterials.Hex("#C02BB0"),
            LampRight = ViewMaterials.Hex("#0098D8"),
            Sky = ViewMaterials.Hex("#1C2450"),
            _haze = 0.85f,
            _hazeFrom = 60f,
            _hazeTo = 260f,
            BloomIntensity = CityBloom,
            IsNight = true,
            _sunColor = ViewMaterials.Hex("#A8C4FF"),
            _sunIntensity = 0.75f,
            // High enough that no building throws a shadow over the road.
            _sunHeight = 68f,
            _ambient = ViewMaterials.Hex("#56608C"),
            _shade = ViewMaterials.Hex("#4450A0"),
            _thinner = 0.5f,
        };

        /// <summary>Lights in a row: one picture shows four of them.</summary>
        static Material Strip(string name, string picture)
        {
            var strip = ViewMaterials.LightUp(Painted(name, picture), StripGlow);
            strip.mainTextureScale = new Vector2(1f, 0.25f);
            return strip;
        }

        /// <summary>The yard's picture covers twice the ground that grass does.</summary>
        static Material Slabs(Material ground)
        {
            ground.mainTextureScale = Vector2.one * 0.5f;
            return ground;
        }

        /// <summary>A surface with a picture from the library.</summary>
        static Material Painted(string name, string texture, string tint = "#FFFFFF") =>
            ViewMaterials.Toon(name, ViewMaterials.Hex(tint), map: ArtLibrary.Load().Texture(texture));

        static Material Land(string texture, string patch, string rim, string shore)
        {
            var material = Painted("Ground", texture);
            material.SetFloat("_Ground", 1f);
            material.SetTexture("_PatchMap", ArtLibrary.Load().Texture(patch));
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

        /// <summary>For the whole scene, so riders, props and road all take part without materials of their own.</summary>
        static void SetInk(Color? shade, float thinner)
        {
            var colour = shade.GetValueOrDefault().linear;
            Shader.SetGlobalVector(LookShade, shade.HasValue ? new Vector4(colour.r, colour.g, colour.b, 1f) : Vector4.zero);
            Shader.SetGlobalFloat(LookThinner, thinner);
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
            sun.transform.rotation = Quaternion.Euler(_sunHeight, -30f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = _ambient;
            RenderSettings.skybox = SkyBox;
            SetHaze(Sky, _haze, _hazeFrom, _hazeTo);
            SetInk(_shade, _thinner);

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
            SetInk(null, 0f);
            RemoveBloom();
        }

        /// <summary>For whoever made the look, once nothing draws with it.</summary>
        public void DestroyMaterials()
        {
            foreach (var material in new[]
                { Road, Planks, PlankEdge, Wall, Ramp, Pad, StartLine, Post, NeonEdge, NeonLeft,
                    Ground, Water, SkyBox })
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
