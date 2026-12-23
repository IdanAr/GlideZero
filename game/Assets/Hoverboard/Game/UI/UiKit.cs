using System;
using UnityEngine;

namespace Hoverboard.Game.UI
{
    /// <summary>
    /// What the debug panels and the camera's name share, in IMGUI. They are laid out for a
    /// 1920x1080 screen and scaled to fit any other. The game's own screens are in UI Toolkit.
    /// </summary>
    public sealed class UiKit
    {
        const float ReferenceWidth = 1920f;
        const float ReferenceHeight = 1080f;

        public static readonly Color Accent = new Color(0.1f, 0.85f, 1f);
        static readonly Color PanelColor = new Color(0.03f, 0.02f, 0.08f, 0.99f);

        Texture2D _white;
        GUIStyle _text;
        GUIStyle _button;

        /// <summary>The screen in layout units: 1080 high or 1920 wide, and larger the other way.</summary>
        public float Width { get; private set; }
        public float Height { get; private set; }

        /// <summary>Call first in each OnGUI.</summary>
        public void Begin()
        {
            var scale = Mathf.Max(0.01f, Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            Width = Screen.width / scale;
            Height = Screen.height / scale;

            if (_white != null) return;
            _white = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _white.SetPixel(0, 0, Color.white);
            _white.Apply();
            _text = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
            _button = new GUIStyle(GUI.skin.button) { wordWrap = true };
        }

        public void Fill(Rect area, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, _white);
            GUI.color = previous;
        }

        void Frame(Rect area, float width, Color color)
        {
            var across = area.width + 2f * width;
            Fill(new Rect(area.x - width, area.y - width, across, width), color);
            Fill(new Rect(area.x - width, area.yMax, across, width), color);
            Fill(new Rect(area.x - width, area.y, width, area.height), color);
            Fill(new Rect(area.xMax, area.y, width, area.height), color);
        }

        public void Panel(Rect area) => Fill(area, PanelColor);

        public void Label(Rect area, string text, int size, TextAnchor anchor = TextAnchor.MiddleLeft,
            Color? color = null)
        {
            _text.fontSize = size;
            _text.alignment = anchor;
            _text.normal.textColor = color ?? Color.white;
            GUI.Label(area, text, _text);
        }

        public bool Button(Rect area, string text, bool selected = false, int size = 30)
        {
            _button.fontSize = size;
            var pressed = GUI.Button(area, text, _button);
            // A frame rather than a fill, which would wash out the button's own text.
            if (selected) Frame(area, 5f, Accent);
            return pressed;
        }

        public void Destroy()
        {
            if (_white == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(_white);
            else UnityEngine.Object.DestroyImmediate(_white);
            _white = null;
        }
    }
}
