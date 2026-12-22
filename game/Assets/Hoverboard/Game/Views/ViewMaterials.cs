using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Hoverboard.Game.Views
{
    /// <summary>Makes and destroys the materials and other objects the views create in code.</summary>
    static class ViewMaterials
    {
        const string LitShader = "Universal Render Pipeline/Lit";
        const string UnlitShader = "Universal Render Pipeline/Unlit";

        /// <summary>A lit stand-in material. An intensity above zero makes it glow in its own colour.</summary>
        public static Material Lit(string name, Color color, float emission = 0f)
        {
            var material = Create(LitShader, name, color);
            material.SetFloat("_Smoothness", 0.15f);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return material;
        }

        public static Material Unlit(string name, Color color) => Create(UnlitShader, name, color);

        /// <summary>Draws both faces, for surfaces with no thickness.</summary>
        public static Material TwoSided(Material material)
        {
            material.SetFloat("_Cull", (float)CullMode.Off);
            return material;
        }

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

        static Material Create(string shaderName, string name, Color color)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException($"Shader '{shaderName}' is missing.");
            var material = new Material(shader) { name = name };
            material.color = color;
            return material;
        }
    }
}
