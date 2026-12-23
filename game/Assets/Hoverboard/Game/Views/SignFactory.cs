using System;
using Hoverboard.Game.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Signs that stay readable at night: unbloomed text on a plain panel, with only
    /// the frame glowing. A sign faces the viewer who looks along its forward axis; from
    /// behind, the solid panel hides the text.
    /// </summary>
    public static class SignFactory
    {
        const string TextShader = "UI/Default";
        internal const string FontId = "font-heading";
        const int FontSize = 96;
        const float CharacterSize = 0.05f;
        // A TextMesh draws one font pixel as a tenth of a unit at character size 1.
        const float UnitsPerFontPixel = CharacterSize * 0.1f;
        const float Padding = 0.9f;
        const float Height = 1f;
        const float Bar = 0.08f;
        const float FrameGlow = 3f;
        const float PanelDepth = 0.1f;
        const float FrameDepth = 0.18f;
        // Just off the panel's face, so the two don't z-fight.
        const float TextDepth = PanelDepth * 0.5f + 0.03f;

        public static GameObject Create(string text, Color frameColor, bool night)
        {
            var sign = new GameObject("Sign");
            var assets = sign.AddComponent<GeneratedAssets>();

            var font = SignFont();
            var width = TextWidth(font, text) + Padding;

            var panel = assets.Own(ViewMaterials.Unlit("SignPanel", ViewMaterials.Hex(night ? "#0C0818" : "#FFFFFF")));
            AddBlock(sign.transform, "Panel", panel, Vector3.zero, new Vector3(width, Height, PanelDepth));

            var textColor = ViewMaterials.Hex(night ? "#9A96B0" : "#202020");
            AddText(sign.transform, assets, font, text, textColor);

            var frame = new GameObject("Frame").transform;
            frame.SetParent(sign.transform, false);
            var glow = assets.Own(ViewMaterials.Lit("SignFrame", frameColor, night ? FrameGlow : 0f));
            var side = (width + Bar) * 0.5f;
            var top = (Height + Bar) * 0.5f;
            var across = new Vector3(width + 2f * Bar, Bar, FrameDepth);
            var upright = new Vector3(Bar, Height, FrameDepth);
            AddBlock(frame, "Top", glow, new Vector3(0f, top, 0f), across);
            AddBlock(frame, "Bottom", glow, new Vector3(0f, -top, 0f), across);
            AddBlock(frame, "Left", glow, new Vector3(-side, 0f, 0f), upright);
            AddBlock(frame, "Right", glow, new Vector3(side, 0f, 0f), upright);

            return sign;
        }

        /// <summary>From the middle of a sign to its edges, frame included, at a scale of 1.</summary>
        internal static Vector2 HalfSize(Transform sign)
        {
            var panel = sign.Find("Panel").localScale;
            return new Vector2(panel.x * 0.5f + Bar, panel.y * 0.5f + Bar);
        }

        /// <summary>The same for a sign that isn't made yet.</summary>
        internal static float HalfWidth(string text) =>
            (TextWidth(SignFont(), text) + Padding) * 0.5f + Bar;

        static Font SignFont()
        {
            var library = ArtLibrary.Load();
            var font = library != null ? library.Font(FontId) : null;
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
            go.transform.localPosition = new Vector3(0f, 0f, -TextDepth);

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

        static void AddBlock(Transform parent, string name, Material material, Vector3 position, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
