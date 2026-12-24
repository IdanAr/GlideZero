using System;
using System.Collections.Generic;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// A time in minutes, seconds and hundredths, one label for each digit: it changes every
    /// frame without making a string, and nothing jumps about as the digits change width.
    /// </summary>
    sealed class Clock : VisualElement
    {
        const int MostMinutes = 99;
        static readonly string[] Numbers = MakeNumbers();

        readonly Label _minutes;
        readonly Label[] _digits = new Label[4];
        int _shown = -1;

        static string[] MakeNumbers()
        {
            var numbers = new string[MostMinutes + 1];
            for (var i = 0; i < numbers.Length; i++) numbers[i] = i.ToString();
            return numbers;
        }

        public Clock()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("clock");
            _minutes = ScreenParts.Text(this, "0", "clock-minutes");
            ScreenParts.Text(this, ":", "clock-mark");
            for (var i = 0; i < _digits.Length; i++)
            {
                if (i == 2) ScreenParts.Text(this, ".", "clock-mark");
                _digits[i] = ScreenParts.Text(this, "0", "clock-digit");
            }
        }

        public void Show(float seconds)
        {
            var hundredths = Mathf.Max(0, Mathf.RoundToInt(seconds * 100f));
            if (hundredths == _shown) return;
            _shown = hundredths;
            _minutes.text = Numbers[Mathf.Min(hundredths / 6000, MostMinutes)];
            _digits[0].text = Numbers[hundredths / 1000 % 6];
            _digits[1].text = Numbers[hundredths / 100 % 10];
            _digits[2].text = Numbers[hundredths / 10 % 10];
            _digits[3].text = Numbers[hundredths % 10];
        }
    }

    /// <summary>The track from above, drawn once; the riders are dots laid over it.</summary>
    sealed class MapView : VisualElement
    {
        public const float Size = 250f;
        static readonly Color Line = new Color32(0xE8, 0xEC, 0xF2, 0xFF);

        Minimap _map;

        public MapView()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("map");
            generateVisualContent += Draw;
        }

        public void Show(TrackDefinition track)
        {
            _map = new Minimap(track, Size);
            MarkDirtyRepaint();
        }

        public Vector2 Project(Vector3 world) => _map.Project(world);

        void Draw(MeshGenerationContext context)
        {
            if (_map == null) return;
            var painter = context.painter2D;
            painter.strokeColor = Line;
            painter.lineWidth = 9f;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(_map.Dots[0]);
            for (var i = 1; i < _map.Dots.Count; i++) painter.LineTo(_map.Dots[i]);
            painter.ClosePath();
            painter.Stroke();
        }
    }

    /// <summary>A flat arrow pointing down in one colour, outlined in the night colour.</summary>
    sealed class ArrowMark : VisualElement
    {
        static readonly Color Ink = new Color32(0x0B, 0x0E, 0x15, 0xFF);
        Color _colour = Color.white;

        public ArrowMark()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("arrow");
            generateVisualContent += Draw;
        }

        public Color Colour
        {
            set
            {
                if (_colour == value) return;
                _colour = value;
                MarkDirtyRepaint();
            }
        }

        void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            var painter = context.painter2D;
            painter.fillColor = _colour;
            painter.strokeColor = Ink;
            painter.lineWidth = 5f;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(new Vector2(4f, 4f));
            painter.LineTo(new Vector2(area.width - 4f, 4f));
            painter.LineTo(new Vector2(area.width / 2f, area.height - 4f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }
    }

    /// <summary>The held perk as a simple shape: a ring, a drop of oil, a shield, two arrowheads or a ball with a bolt.</summary>
    sealed class ItemIcon : VisualElement
    {
        static readonly Color Ink = new Color32(0x0B, 0x0E, 0x15, 0xFF);

        static readonly Dictionary<ItemType, Action<Painter2D, Vector2, float>> Shapes =
            new Dictionary<ItemType, Action<Painter2D, Vector2, float>>
            {
                [ItemType.Shockwave] = Shockwave, [ItemType.Slick] = Slick, [ItemType.Shield] = Shield,
                [ItemType.Boost] = Boost, [ItemType.Lightning] = Lightning,
            };

        ItemType _item;

        public ItemIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("item-icon");
            generateVisualContent += Draw;
        }

        public ItemType Item
        {
            set
            {
                if (_item == value) return;
                _item = value;
                MarkDirtyRepaint();
            }
        }

        internal static bool Has(ItemType item) => Shapes.ContainsKey(item);

        void Draw(MeshGenerationContext context)
        {
            if (!Shapes.TryGetValue(_item, out var shape)) return;
            var painter = context.painter2D;
            painter.strokeColor = Ink;
            painter.lineWidth = 4f;
            painter.lineJoin = LineJoin.Round;
            shape(painter, contentRect.center, contentRect.width / 2f);
        }

        static void Shockwave(Painter2D painter, Vector2 middle, float size)
        {
            Disc(painter, middle, size * 0.85f, new Color32(0xFF, 0x6A, 0x1A, 0xFF));
            Disc(painter, middle, size * 0.4f, Color.white);
        }

        /// <summary>The green of the oil's rim.</summary>
        static void Slick(Painter2D painter, Vector2 middle, float size)
        {
            painter.fillColor = new Color32(0xA8, 0xE0, 0x1E, 0xFF);
            painter.BeginPath();
            painter.MoveTo(middle + size * new Vector2(0f, -0.9f));
            painter.BezierCurveTo(middle + size * new Vector2(0.2f, -0.4f), middle + size * new Vector2(0.75f, -0.1f),
                middle + size * new Vector2(0.7f, 0.35f));
            painter.BezierCurveTo(middle + size * new Vector2(0.6f, 1.05f), middle + size * new Vector2(-0.6f, 1.05f),
                middle + size * new Vector2(-0.7f, 0.35f));
            painter.BezierCurveTo(middle + size * new Vector2(-0.75f, -0.1f), middle + size * new Vector2(-0.2f, -0.4f),
                middle + size * new Vector2(0f, -0.9f));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }

        static void Shield(Painter2D painter, Vector2 middle, float size) =>
            Shape(painter, middle, size, new Color32(0x2E, 0xC8, 0xFF, 0xFF), (-0.7f, -0.7f), (0f, -0.9f), (0.7f, -0.7f),
                (0.65f, 0.15f), (0f, 0.9f), (-0.65f, 0.15f));

        /// <summary>Not a bolt: that is the lightning ball's.</summary>
        static void Boost(Painter2D painter, Vector2 middle, float size)
        {
            foreach (var down in new[] { -0.15f, -0.95f })
                Shape(painter, middle, size, new Color32(0xFF, 0xC4, 0x2E, 0xFF), (0f, down), (0.75f, down + 0.6f),
                    (0.75f, down + 1.1f), (0f, down + 0.55f), (-0.75f, down + 1.1f), (-0.75f, down + 0.6f));
        }

        /// <summary>A white bolt on a blue ball.</summary>
        static void Lightning(Painter2D painter, Vector2 middle, float size)
        {
            Disc(painter, middle, size * 0.95f, new Color32(0x2B, 0x8C, 0xFF, 0xFF));
            painter.lineWidth = 2f;
            Shape(painter, middle, size, Color.white, (0.3f, -0.85f), (-0.5f, 0.12f), (-0.06f, 0.12f), (-0.3f, 0.85f),
                (0.5f, -0.18f), (0.06f, -0.18f));
        }

        static void Disc(Painter2D painter, Vector2 middle, float radius, Color fill)
        {
            painter.fillColor = fill;
            painter.BeginPath();
            painter.Arc(middle, radius, 0f, 360f);
            painter.Fill();
            painter.Stroke();
        }

        static void Shape(Painter2D painter, Vector2 middle, float size, Color fill, params (float x, float y)[] corners)
        {
            painter.fillColor = fill;
            painter.BeginPath();
            for (var i = 0; i < corners.Length; i++)
            {
                var at = middle + size * new Vector2(corners[i].x, corners[i].y);
                if (i == 0) painter.MoveTo(at);
                else painter.LineTo(at);
            }
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }
    }
}
