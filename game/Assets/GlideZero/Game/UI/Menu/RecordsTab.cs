using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>The best time and medal on every track, and what the next medal takes. Pressing one goes there.</summary>
    public sealed class RecordsTab : HubPage
    {
        internal const float RowHeight = 78f;
        const int RowsInView = 9;
        internal const float Room = RowsInView * RowHeight;
        static readonly string[] MedalClasses = { "none", "bronze", "silver", "gold" };

        sealed class Line
        {
            public TrackDefinition Track;
            public Button Button;
            public Label Best;
            public VisualElement Medal;
            public Label MedalName;
            public Label Next;
        }

        readonly IReadOnlyList<TrackDefinition> _tracks;
        readonly MedalStore _medals;
        readonly Line[] _lines;
        readonly VisualElement _list;
        readonly Label _count;

        internal event Action<TrackDefinition> TrackPressed;

        internal float Offset { get; private set; }
        internal Button Row(int track) => _lines[track].Button;
        internal override Button Default => _lines[0].Button;

        internal RecordsTab(IReadOnlyList<TrackDefinition> tracks, MedalStore medals) : base("Records")
        {
            _tracks = tracks;
            _medals = medals;
            var panel = ScreenParts.Box(Root, "panel", "records-panel");
            var head = ScreenParts.Box(panel, "row");
            ScreenParts.Text(head, "TIME ATTACK RECORDS", "heading");
            _count = ScreenParts.Text(head, "", "quiet-text");
            var names = ScreenParts.Box(panel, "record-line", "record-head");
            foreach (var (name, place) in new[]
                { ("Track", "record-track"), ("Level", "record-level"), ("Your best", "record-best"), ("Medal", "record-medal"), ("Next medal", "record-next") })
                ScreenParts.Text(names, name, "quiet-text", place);

            var window = ScreenParts.Box(panel, "records-window");
            window.pickingMode = PickingMode.Position;
            window.style.height = Math.Min(Room, tracks.Count * RowHeight);
            window.RegisterCallback<WheelEvent>(turned => Scroll(Offset + Math.Sign(turned.delta.y) * RowHeight));
            _list = ScreenParts.Box(window);
            _lines = tracks.Select(MakeLine).ToArray();
            ScreenParts.Text(Root, "Enter: ride this track against the clock     Esc: back", "hint", "records-hint");
            Refresh();
        }

        Line MakeLine(TrackDefinition track, int index)
        {
            var line = new Line { Track = track, Button = ScreenParts.Button(_list, "", () => TrackPressed?.Invoke(track), "record-line", "line") };
            line.Button.style.height = RowHeight - 8f;
            ScreenParts.Text(line.Button, TrackWords.Title(track), "record-track", "line-name");
            ScreenParts.Text(line.Button, track.Level.ToString(), "record-level");
            line.Best = ScreenParts.Text(line.Button, "", "record-best");
            var medal = ScreenParts.Box(line.Button, "record-medal");
            line.Medal = ScreenParts.Box(medal, "medal");
            line.MedalName = ScreenParts.Text(medal, "");
            line.Next = ScreenParts.Text(line.Button, "", "record-next");
            line.Button.RegisterCallback<FocusEvent>(_ => Reveal(index));
            line.Button.RegisterCallback<NavigationMoveEvent>(move =>
            {
                var next = index + (move.direction == NavigationMoveEvent.Direction.Down ? 1 : -1);
                var vertical = move.direction == NavigationMoveEvent.Direction.Down || move.direction == NavigationMoveEvent.Direction.Up;
                if (vertical && next >= 0) Select(move, _lines[Math.Min(next, _lines.Length - 1)].Button);
            });
            return line;
        }

        internal override void Refresh()
        {
            foreach (var line in _lines)
            {
                var best = _medals.BestTime(line.Track.RecordId);
                var medal = NextGoal.Held(line.Track, _medals);
                var next = NextGoal.Next(line.Track, _medals);
                line.Best.text = best == null ? "No time yet" : HudMath.FormatTime(best.Value);
                line.MedalName.text = medal == Medal.None ? "No medal" : medal.ToString();
                line.Next.text = next == null ? "All medals" : $"{next.Value.medal}: {HudMath.FormatTime(next.Value.seconds)}";
                for (var i = 0; i < MedalClasses.Length; i++) line.Medal.EnableInClassList(MedalClasses[i], i == (int)medal);
            }
            var (reached, of) = NextGoal.Count(_tracks, _medals);
            _count.text = $"Medals: {reached} of {of}";
        }

        /// <summary>Scrolls as little as it takes to have the row in view.</summary>
        internal void Reveal(int row) =>
            Scroll(Math.Max((row + 1) * RowHeight - Room, Math.Min(Offset, row * RowHeight)));

        void Scroll(float to)
        {
            Offset = Math.Max(0f, Math.Min(to, _lines.Length * RowHeight - Room));
            _list.style.translate = new Translate(0f, -Offset);
        }
    }
}
