using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>All the tracks in a row, and about the chosen one its map, facts, records and the rivals' level.</summary>
    public sealed class TrackPicker : HubPage
    {
        /// <summary>Layout units the row of cards has across, as in Theme.uss.</summary>
        const float Room = 1776f;
        /// <summary>A notch of the wheel moves the row by this much.</summary>
        const float WheelStep = 120f;

        readonly GameFlow _flow;
        readonly MedalStore _medals;
        readonly Action<TrackDefinition> _choose;
        readonly Dictionary<TrackDefinition, Button> _cards = new Dictionary<TrackDefinition, Button>();
        readonly List<(Button chip, Func<bool> picked)> _chips = new List<(Button, Func<bool>)>();
        readonly Button[] _levels;
        readonly VisualElement _rivals;
        readonly VisualElement _row;
        readonly VisualElement _bar;
        readonly VisualElement _barFill;
        readonly Label _level;
        readonly Label _title;
        readonly Label _facts;
        readonly Label _best;
        readonly TrackMap _map;

        internal event Action RacePressed;

        internal TrackList List { get; }
        internal VisualElement Facts { get; }
        internal VisualElement Filters { get; }
        internal Button RaceButton { get; }
        internal override Button Default => _cards[List.Chosen];

        internal Button TrackButton(TrackDefinition track) => _cards[track];
        internal Button LevelButton(BotDifficulty level) => _levels[(int)level];

        internal TrackPicker(GameFlow flow, IReadOnlyList<TrackDefinition> tracks, MedalStore medals, ArtLibrary art,
            Action<TrackDefinition> choose, Action<BotDifficulty> chooseLevel) : base("Tracks")
        {
            _flow = flow;
            _medals = medals;
            _choose = choose;
            List = new TrackList(tracks, Room);

            Facts = ScreenParts.Box(Root, "panel", "track-facts");
            _level = ScreenParts.Text(Facts, "", "track-level", "accent");
            _title = ScreenParts.Text(Facts, "", "track-title");
            _facts = ScreenParts.Text(Facts, "");
            _best = ScreenParts.Text(Facts, "", "quiet-text");
            _map = new TrackMap(452f, 290f);
            Facts.Add(_map);

            _rivals = ScreenParts.Box(Root, "panel", "track-rivals");
            ScreenParts.Text(_rivals, "Rival level", "quiet-text");
            var levels = ScreenParts.Box(_rivals, "row");
            _levels = ((BotDifficulty[])Enum.GetValues(typeof(BotDifficulty))).Select(level =>
                ScreenParts.Button(levels, level.ToString(), () => chooseLevel(level), "chip", "share")).ToArray();
            RaceButton = ScreenParts.Button(Root, "RACE", () => RacePressed?.Invoke(), "go", "track-race");

            Filters = ScreenParts.Box(Root, "track-filters");
            Filters.style.display = List.HasFilters ? DisplayStyle.Flex : DisplayStyle.None;
            Chip($"All {tracks.Count}", ShowAll, () => List.World == null && List.Level == null);
            foreach (TrackWorld world in Enum.GetValues(typeof(TrackWorld)))
                Chip(world.ToString(), () => Filter(world), () => List.World == world);
            foreach (TrackLevel level in Enum.GetValues(typeof(TrackLevel)))
                Chip(level.ToString(), () => Filter(level), () => List.Level == level);
            _chips[_chips.Count - Enum.GetValues(typeof(TrackLevel)).Length].chip.AddToClassList("gap");

            var window = ScreenParts.Box(Root, "track-window");
            window.pickingMode = PickingMode.Position;
            window.RegisterCallback<WheelEvent>(turned =>
            {
                List.Scroll(Math.Sign(turned.delta.y) * WheelStep);
                Place();
            });
            _row = ScreenParts.Box(window, "track-row");
            foreach (var track in tracks)
            {
                var card = _cards[track] = ScreenParts.Button(_row, "", () => Press(track), "card", "track-card");
                card.style.width = TrackList.CardWidth;
                var (picture, note, name) = FillCard(card);
                SetPicture(picture, art, "picture-" + track.Id);
                (note.text, name.text) = (TrackWords.LevelOf(track), TrackWords.Title(track));
            }
            _bar = ScreenParts.Box(Root, "progress", "track-bar");
            _barFill = ScreenParts.Box(_bar, "progress-fill");
            ScreenParts.Text(Root, "Left / Right: choose a track     Enter: ready to race     Esc: back", "hint", "track-hint");

            Root.RegisterCallback<NavigationMoveEvent>(Move);
            flow.ChoiceChanged += Show;
            Refresh();
        }

        internal override void Refresh() => Show();

        void Chip(string text, Action pressed, Func<bool> picked)
        {
            var chip = ScreenParts.Button(Filters, text, pressed, "chip");
            _chips.Add((chip, picked));
        }

        void ShowAll()
        {
            List.Filter((TrackWorld?)null);
            List.Filter((TrackLevel?)null);
            _choose(List.Chosen);
        }

        /// <summary>Pressed again, a filter goes away.</summary>
        internal void Filter(TrackWorld world)
        {
            List.Filter(List.World == world ? (TrackWorld?)null : world);
            _choose(List.Chosen);
        }

        internal void Filter(TrackLevel level)
        {
            List.Filter(List.Level == level ? (TrackLevel?)null : level);
            _choose(List.Chosen);
        }

        /// <summary>Chooses it, and the next press races.</summary>
        void Press(TrackDefinition track)
        {
            _choose(track);
            RaceButton.Focus();
        }

        /// <summary>
        /// Left and right along the cards choose, so that the row can be longer than the screen.
        /// Up and down go from row to row, whatever is above or below.
        /// </summary>
        void Move(NavigationMoveEvent move)
        {
            var from = move.target as Button;
            var direction = move.direction;
            var card = _cards.ContainsValue(from);
            var chip = _chips.FindIndex(one => one.chip == from) >= 0;
            if (card && (direction == NavigationMoveEvent.Direction.Left || direction == NavigationMoveEvent.Direction.Right))
            {
                List.Step(direction == NavigationMoveEvent.Direction.Left ? -1 : 1);
                _choose(List.Chosen);
                Select(move, Default);
            }
            else if (direction == NavigationMoveEvent.Direction.Down)
            {
                if (card) Select(move, from);
                else if (from == RaceButton && List.HasFilters) Select(move, PickedChip);
                else if (from == RaceButton || chip) Select(move, Default);
                else if (_levels.Contains(from)) Select(move, RaceButton);
            }
            else if (direction == NavigationMoveEvent.Direction.Up)
            {
                if (card && List.HasFilters) Select(move, PickedChip);
                else if (card || chip) Select(move, RaceButton);
                else if (from == RaceButton && _flow.Mode == RaceMode.Solo) Select(move, LevelButton(_flow.BotLevel));
            }
        }

        Button PickedChip => _chips.First(one => one.picked()).chip;

        void Show()
        {
            var track = _flow.Track;
            // One that isn't in the row can only be ridden, not picked.
            var own = List.All.FirstOrDefault(one => one.RecordId == track.RecordId);
            if (own != null && own != List.Chosen)
            {
                if (!List.Shown.Contains(own))
                {
                    List.Filter((TrackWorld?)null);
                    List.Filter((TrackLevel?)null);
                }
                List.Choose(own);
            }
            _level.text = TrackWords.LevelOf(track).ToUpperInvariant();
            _title.text = TrackWords.Title(track);
            _facts.text = TrackWords.Facts(track);
            _best.text = TrackWords.Best(track, _medals);
            _map.Show(track);
            _rivals.style.display = _flow.Mode == RaceMode.Solo ? DisplayStyle.Flex : DisplayStyle.None;
            for (var i = 0; i < _levels.Length; i++) _levels[i].EnableInClassList("picked", i == (int)_flow.BotLevel);
            foreach (var (chip, picked) in _chips) chip.EnableInClassList("picked", picked());
            Place();
        }

        void Place()
        {
            foreach (var card in _cards.Values) card.style.display = DisplayStyle.None;
            for (var i = 0; i < List.Shown.Count; i++)
            {
                var card = _cards[List.Shown[i]];
                card.style.display = DisplayStyle.Flex;
                card.style.left = List.Place(i);
                card.EnableInClassList("picked", List.Shown[i] == List.Chosen);
            }
            _row.style.translate = new Translate(-List.Offset, 0f);
            _bar.style.display = List.ShareInView < 1f ? DisplayStyle.Flex : DisplayStyle.None;
            _barFill.style.width = Length.Percent(100f * List.ShareInView);
            _barFill.style.left = Length.Percent(100f * List.ShareScrolled * (1f - List.ShareInView));
        }
    }
}
