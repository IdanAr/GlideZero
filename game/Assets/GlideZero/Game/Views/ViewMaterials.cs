using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GlideZero.Game.Views
{
    /// <summary>Makes and destroys the materials and other objects the views create in code.</summary>
    static class ViewMaterials
    {
        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Universal Render Pipeline/Unlit";
        internal const string ToonShader = "GlideZero/Toon";

        internal const string WaterShader = "GlideZero/Water";
        internal const string SkyShader = "GlideZero/Sky";
        internal const string BurstShader = "GlideZero/Burst";
        internal const string BubbleShader = "GlideZero/Bubble";

        /// <summary>What the toon shader's outline pass is switched on and off by.</summary>
        internal const string OutlineLightMode = "SRPDefaultUnlit";

        /// <summary>The rim that lifts outlined things off the ground. Flat ground has none.</summary>
        const float OutlinedRimStrength = 0.35f;
        // In linear light: over the lightest purple of the bodies, under every colour of the tubes.
        const float NeonGlowFrom = 0.7f;

        /// <summary>A lit material. An intensity above zero makes it glow in its own colour.</summary>
        public static Material Lit(string name, Color color, float emission = 0f)
        {
            var material = Create(LitShader, name, color);
            material.SetFloat("_Smoothness", 0.15f);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                // No global illumination flag: nothing is baked or lit by these materials.
                material.SetColor("_EmissionColor", color * emission);
            }
            return material;
        }

        /// <summary>
        /// The game's own look. An emission above zero makes it glow in its own colour. The
        /// outline is in pixels at 1080p, on a mesh prepared by OutlineMesh. An importer passes
        /// the shader in, since Shader.Find can't see it yet while a project is first imported.
        /// </summary>
        public static Material Toon(string name, Color color, float emission = 0f, float outlinePixels = 0f,
            Texture2D map = null, Shader shader = null)
        {
            var material = shader != null ? Create(shader, name, color) : Create(ToonShader, name, color);
            if (map != null) material.mainTexture = map;
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            material.SetFloat("_OutlinePixels", outlinePixels);
            material.SetFloat("_RimStrength", outlinePixels > 0f ? OutlinedRimStrength : 0f);
            material.SetShaderPassEnabled(OutlineLightMode, outlinePixels > 0f);
            return material;
        }

        /// <summary>A copy lit by its own picture: bright paint glows and dark paint doesn't.</summary>
        public static Material Glowing(Material source, float strength)
        {
            return LightUp(new Material(source), strength);
        }

        /// <summary>Lights the material itself by its own picture.</summary>
        public static Material LightUp(Material material, float strength)
        {
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", material.mainTexture);
            material.SetColor("_EmissionColor", Color.white * strength);
            return material;
        }

        /// <summary>A copy whose brightest paint is lit, like neon tubes on a dark body.</summary>
        public static Material NeonPaint(Material source, float strength)
        {
            return LightUpNeon(new Material(source), strength);
        }

        /// <summary>The same for the material itself.</summary>
        public static Material LightUpNeon(Material material, float strength)
        {
            LightUp(material, strength);
            material.SetFloat("_GlowFrom", NeonGlowFrom);
            return material;
        }

        internal static bool OutlineEnabled(Material material) => material.GetShaderPassEnabled(OutlineLightMode);

        public static Material Unlit(string name, Color color) => Create(UnlitShader, name, color);

        /// <summary>An unlit see-through material: the colour's alpha is how solid it is.</summary>
        public static Material Translucent(string name, Color color) =>
            MakeTranslucent(Create(UnlitShader, name, color));

        /// <summary>
        /// What URP's material inspector sets for a Transparent surface with Alpha blending.
        /// ProjectSetup gives a kept material the same, so a build keeps the shader variant.
        /// </summary>
        internal static Material MakeTranslucent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        /// <summary>Draws both faces, for surfaces with no thickness.</summary>
        public static Material TwoSided(Material material)
        {
            material.SetFloat("_Cull", (float)CullMode.Off);
            return material;
        }

        /// <summary>
        /// The colour made this many times brighter in light. Multiplying it directly would
        /// do far more, since Unity turns a material's colour into linear light afterwards.
        /// </summary>
        public static Color Brighten(Color color, float times) => (color.linear * times).gamma;

        public static Color Hex(string html)
        {
            if (!ColorUtility.TryParseHtmlString(html, out var color))
                throw new ArgumentException($"Not a colour: {html}", nameof(html));
            return color;
        }

        /// <summary>Destroys at once, so a same-frame search never finds a doomed object.</summary>
        public static void Destroy(Object created)
        {
            if (created != null) Object.DestroyImmediate(created);
        }

        /// <summary>A material whose colours are set by the names in its shader.</summary>
        public static Material Custom(string shaderName, string name, params (string property, string html)[] colours)
        {
            var material = new Material(Find(shaderName)) { name = name };
            foreach (var (property, html) in colours) material.SetColor(property, Hex(html));
            return material;
        }

        static Material Create(string shaderName, string name, Color color) => Create(Find(shaderName), name, color);

        static Shader Find(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Shader '{shaderName}' is missing.");
            return shader;
        }

        static Material Create(Shader shader, string name, Color color)
        {
            var material = new Material(shader) { name = name };
            material.color = color;
            return material;
        }
    }
}
