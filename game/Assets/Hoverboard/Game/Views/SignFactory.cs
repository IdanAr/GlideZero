using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Signs that stay readable at night: unbloomed text on a plain panel, with only
    /// the frame glowing. A sign faces the viewer who looks along its forward axis.
    /// </summary>
    public static class SignFactory
    {
        const string TextShader = "UI/Default";
        const int FontSize = 96;
        const float CharacterSize = 0.05f;
        // A TextMesh draws one font pixel as a tenth of a unit at character size 1.
        const float UnitsPerFontPixel = CharacterSize * 0.1f;
        const float Padding = 0.6f;
        const float Height = 1f;
        const float Bar = 0.08f;
        const float FrameGlow = 3f;

        public static GameObject Create(string text, Color frameColor, bool night)
        {
            var sign = new GameObject("Sign");
            var assets = sign.AddComponent<GeneratedAssets>();

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var width = TextWidth(font, text) + Padding;

            var panel = assets.Own(ViewMaterials.Unlit("SignPanel", ViewMaterials.Hex(night ? "#0C0818" : "#FFFFFF")));
            AddQuad(sign.transform, "Panel", panel, Vector3.zero, new Vector2(width, Height));

            var textColor = ViewMaterials.Hex(night ? "#9A96B0" : "#202020");
            AddText(sign.transform, assets, font, text, textColor);

            var frame = new GameObject("Frame").transform;
            frame.SetParent(sign.transform, false);
            var glow = assets.Own(ViewMaterials.Lit("SignFrame", frameColor, night ? FrameGlow : 0f));
            var side = (width + Bar) * 0.5f;
            var top = (Height + Bar) * 0.5f;
            var across = new Vector2(width + 2f * Bar, Bar);
            var upright = new Vector2(Bar, Height);
            AddQuad(frame, "Top", glow, new Vector3(0f, top, 0f), across);
            AddQuad(frame, "Bottom", glow, new Vector3(0f, -top, 0f), across);
            AddQuad(frame, "Left", glow, new Vector3(-side, 0f, 0f), upright);
            AddQuad(frame, "Right", glow, new Vector3(side, 0f, 0f), upright);

            return sign;
        }

        static float TextWidth(Font font, string text)
        {
            font.RequestCharactersInTexture(text, FontSize);
            var pixels = 0;
            foreach (var character in text)
                if (font.GetCharacterInfo(character, out var info, FontSize))
                    pixels += info.advance;
            return pixels * UnitsPerFontPixel;
        }

        static void AddText(Transform sign, GeneratedAssets assets, Font font, string text, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(sign, false);
            // In front of the panel, so the two don't z-fight.
            go.transform.localPosition = new Vector3(0f, 0f, -0.05f);

            var mesh = go.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.fontSize = FontSize;
            mesh.characterSize = CharacterSize;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.text = text;
            // The tint goes on the material, which converts it to linear space; vertex
            // colours are not converted and would wash out.
            mesh.color = Color.white;

            var material = assets.Own(TextMaterial(font, color));
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<SignText>().Init(font, material);
        }

        /// <summary>
        /// The font's material, moved to UI/Default. The atlas holds only alpha, so URP
        /// Unlit draws the text black, and the font's own shader draws over everything in
        /// front of the sign. UI/Default tints the text and takes a depth test, and is
        /// already among the shaders every build includes.
        /// </summary>
        static Material TextMaterial(Font font, Color color)
        {
            var shader = Shader.Find(TextShader);
            if (shader == null) throw new InvalidOperationException($"Shader '{TextShader}' is missing.");

            var material = new Material(font.material) { name = "SignText", shader = shader };
            // Tinted here, not through TextMesh.color: a material colour is converted to
            // linear space, while vertex colours are not and would wash out.
            material.color = color;
            // What the UI system sets for an alpha-only atlas: white, shaped by the alpha.
            material.SetVector("_TextureSampleAdd", new Vector4(1f, 1f, 1f, 0f));
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            return material;
        }

        static void AddQuad(Transform parent, string name, Material material, Vector3 position, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
