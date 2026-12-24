using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>Rows with a picture to pick one from. What doesn't fit scrolls, with the selected one always in view.</summary>
    sealed class RowList
    {
        internal struct Row
        {
            /// <summary>Null leaves no room for one.</summary>
            public Texture2D Picture;
            public string Name;
            public string Under;
            /// <summary>At the end of the row.</summary>
            public string Note;
            /// <summary>The note is a price.</summary>
            public bool InCoins;
            public bool Picked;
            /// <summary>The colours it comes in; null for no choice.</summary>
            public Color[] Colours;
        }

        /// <summary>One row, also used by itself where there is no list.</summary>
        internal sealed class Line
        {
            const int MostColours = 2;

            readonly VisualElement _picture;
            readonly Label _name;
            readonly Label _under;
            readonly VisualElement[] _colours = new VisualElement[MostColours];
            readonly VisualElement _coin;
            readonly Label _note;

            internal Button Button { get; }

            internal Line(VisualElement parent, Action pressed)
            {
                Button = ScreenParts.Button(parent, "", pressed, "piece");
                _picture = ScreenParts.Box(Button, "piece-picture");
                var words = ScreenParts.Box(Button, "piece-words");
                _name = ScreenParts.Text(words, "", "piece-name");
                var under = ScreenParts.Box(words, "piece-line");
                _under = ScreenParts.Text(under, "", "piece-under");
                for (var i = 0; i < MostColours; i++) _colours[i] = ScreenParts.Box(under, "dab");
                ScreenParts.Box(under, "filler");
                _coin = ScreenParts.Box(under, "coin");
                _note = ScreenParts.Text(under, "", "piece-note");
            }

            internal void Show(in Row row)
            {
                Button.EnableInClassList("picked", row.Picked);
                Button.EnableInClassList("wide", row.Picture == null);
                ShowIf(_picture, row.Picture != null);
                _picture.style.backgroundImage = row.Picture;
                _name.text = row.Name;
                _under.text = row.Under;
                for (var i = 0; i < MostColours; i++)
                {
                    var has = row.Colours != null && i < row.Colours.Length;
                    ShowIf(_colours[i], has);
                    if (has) _colours[i].style.backgroundColor = row.Colours[i];
                }
                ShowIf(_coin, row.InCoins);
                ShowIf(_note, !string.IsNullOrEmpty(row.Note));
                _note.text = row.Note ?? "";
            }
        }

        readonly float _rowHeight;
        readonly int _inView;
        readonly VisualElement _window;
        readonly VisualElement _rows;
        readonly List<Line> _lines = new List<Line>();

        internal event Action<int> Pressed;

        internal int Count { get; private set; }
        internal float Offset { get; private set; }
        internal Button Button(int row) => _lines[row].Button;
        internal bool Contains(VisualElement part) => _window.Contains(part);
        /// <summary>Which row it is, or -1.</summary>
        internal int IndexOf(VisualElement button)
        {
            for (var i = 0; i < Count; i++)
                if (_lines[i].Button == button) return i;
            return -1;
        }

        internal RowList(VisualElement parent, float rowHeight, int inView)
        {
            _rowHeight = rowHeight;
            _inView = inView;
            _window = ScreenParts.Box(parent, "piece-window");
            _window.pickingMode = PickingMode.Position;
            _window.style.height = rowHeight * inView;
            _window.RegisterCallback<WheelEvent>(turned => Scroll(Offset + Math.Sign(turned.delta.y) * _rowHeight));
            _rows = ScreenParts.Box(_window);
        }

        internal void Show(IReadOnlyList<Row> rows)
        {
            while (_lines.Count < rows.Count)
            {
                var index = _lines.Count;
                var line = new Line(_rows, () => Pressed?.Invoke(index));
                line.Button.RegisterCallback<FocusEvent>(_ => Reveal(index));
                _lines.Add(line);
            }
            Count = rows.Count;
            for (var i = 0; i < _lines.Count; i++)
            {
                ShowIf(_lines[i].Button, i < Count);
                if (i < Count) _lines[i].Show(rows[i]);
            }
            Scroll(Offset);
        }

        internal void ShowIf(bool shown) => ShowIf(_window, shown);

        static void ShowIf(VisualElement part, bool shown) => part.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Scrolls as little as it takes to have the row in view.</summary>
        internal void Reveal(int row) =>
            Scroll(Math.Max((row + 1 - _inView) * _rowHeight, Math.Min(Offset, row * _rowHeight)));

        void Scroll(float to)
        {
            Offset = Math.Max(0f, Math.Min(to, (Count - _inView) * _rowHeight));
            _rows.style.translate = new Translate(0f, -Offset);
        }
    }
}
