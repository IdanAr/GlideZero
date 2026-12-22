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
        const float NeonIntensity = 4f;

        public Material Road { get; private set; }
        public Material Wall { get; private set; }
        public Material Ramp { get; private set; }
        public Material Pad { get; private set; }
        public Material Box { get; private set; }
        public Material NeonEdge { get; private set; }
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
            Road = ViewMaterials.Lit("Road", ViewMaterials.Hex("#5A6478")),
            Wall = ViewMaterials.TwoSided(ViewMaterials.Lit("Wall", ViewMaterials.Hex("#FF5A4E"))),
            Ramp = ViewMaterials.Lit("Ramp", ViewMaterials.Hex("#FFC21E")),
            Pad = ViewMaterials.Lit("Pad", ViewMaterials.Hex("#19E0C0")),
            Box = ViewMaterials.Lit("Box", ViewMaterials.Hex("#B04CFF")),
            NeonEdge = ViewMaterials.TwoSided(ViewMaterials.Lit("NeonEdge", ViewMaterials.Hex("#FFFFFF"))),
            Sky = ViewMaterials.Hex("#6EC6FF"),
            BloomIntensity = 0f,
            IsNight = false,
            _sunColor = ViewMaterials.Hex("#FFF4E0"),
            _sunIntensity = 1.3f,
            _ambient = ViewMaterials.Hex("#8C9AB4"),
        };

        public static WorldLook Night() => new WorldLook
        {
            Road = ViewMaterials.Lit("Road", ViewMaterials.Hex("#14121F")),
            Wall = ViewMaterials.TwoSided(ViewMaterials.Lit("Wall", ViewMaterials.Hex("#241F3D"))),
            Ramp = ViewMaterials.Lit("Ramp", ViewMaterials.Hex("#4A3590")),
            Pad = ViewMaterials.Lit("Pad", ViewMaterials.Hex("#19E0C0"), 1.5f),
            Box = ViewMaterials.Lit("Box", ViewMaterials.Hex("#FF2BD6"), 1.5f),
            NeonEdge = ViewMaterials.TwoSided(
                ViewMaterials.Lit("NeonEdge", ViewMaterials.Hex("#00F0FF"), NeonIntensity)),
            Sky = ViewMaterials.Hex("#070512"),
            BloomIntensity = 0.75f,
            IsNight = true,
            _sunColor = ViewMaterials.Hex("#8C99FF"),
            _sunIntensity = 0.3f,
            _ambient = ViewMaterials.Hex("#2A2440"),
        };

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

        /// <summary>For whoever made the look, once nothing draws with it.</summary>
        public void DestroyMaterials()
        {
            foreach (var material in new[] { Road, Wall, Ramp, Pad, Box, NeonEdge })
                ViewMaterials.Destroy(material);
        }

        void ApplyBloom()
        {
            var existing = GameObject.Find(VolumeName);
            var volume = existing != null
                ? existing.GetComponent<Volume>()
                : new GameObject(VolumeName).AddComponent<Volume>();
            volume.isGlobal = true;

            if (volume.sharedProfile == null)
                volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            if (!volume.sharedProfile.TryGet<Bloom>(out var bloom))
                bloom = volume.sharedProfile.Add<Bloom>();
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
        }

        static void RemoveBloom()
        {
            var existing = GameObject.Find(VolumeName);
            if (existing == null) return;

            var profile = existing.GetComponent<Volume>().sharedProfile;
            ViewMaterials.Destroy(existing);
            if (profile == null) return;
            foreach (var component in profile.components) ViewMaterials.Destroy(component);
            ViewMaterials.Destroy(profile);
        }
    }
}
