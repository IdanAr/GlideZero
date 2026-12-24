using System;
using System.Collections.Generic;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>The four tricks, the board and the outfit, on a rider who shows them.</summary>
    public sealed class Loadout
    {
        // The range the bars span, wide enough for every board's multipliers. An even 1 is the middle.
        const float BarMin = 0.7f;
        const float BarMax = 1.3f;

        static readonly (string name, Func<BoardDefinition, float> of)[] Stats =
        {
            ("Top speed", board => board.MaxSpeedMul), ("Acceleration", board => board.AccelMul),
            ("Grip", board => board.GripMul), ("Cornering", board => board.LateralAccelMul)
        };

        readonly GameFlow _flow;
        readonly Button[] _tricks;
        readonly Label[] _keys;
        readonly Button[] _boards;
        readonly Button[] _outfits = new Button[3];
        readonly Button[] _characters;
        readonly Button[] _colours = new Button[StreetLooks.ColoursEach];
        readonly VisualElement[] _swatches = new VisualElement[StreetLooks.ColoursEach];
        readonly Label[] _colourNames = new Label[StreetLooks.ColoursEach];
        readonly ArtLibrary _art;
        readonly VisualElement[] _bars = new VisualElement[Stats.Length];
        readonly Label _count;

        public event Action ConfirmPressed;
        public event Action BackPressed;

        internal VisualElement Root { get; }
        internal Button ConfirmButton { get; }
        internal RiderPreview Preview { get; }
        /// <summary>The choice of outfit, on the classic tracks.</summary>
        internal VisualElement Outfits { get; }
        /// <summary>The choice of rider and of their colours, on the street tracks.</summary>
        internal VisualElement StreetRiders { get; }

        /// <param name="preview">Null shows no rider.</param>
        public Loadout(GameFlow flow, ArtLibrary art, RiderPreview preview)
        {
            _flow = flow;
            _art = art;
            Preview = preview;
            Root = new VisualElement { name = "Loadout" };
            Root.AddToClassList("screen");
            Root.AddToClassList("loadout");
            Root.Add(new Sunburst());
            var page = ScreenParts.Box(Root, "page");
            var columns = ScreenParts.Box(page, "columns");

            var left = ScreenParts.Box(columns, "panel", "tricks");
            var head = ScreenParts.Box(left, "row", "between");
            ScreenParts.Text(head, "Pick 4 tricks", "heading");
            _count = ScreenParts.Text(head, "", "count");
            var grid = ScreenParts.Box(left, "trick-grid");
            _tricks = new Button[flow.Tricks.All.Count];
            _keys = new Label[_tricks.Length];
            for (var i = 0; i < _tricks.Length; i++) MakeTrick(grid, i);

            var stage = ScreenParts.Box(columns, "stage");
            if (preview != null) stage.style.backgroundImage = Background.FromRenderTexture(preview.Picture);

            var right = ScreenParts.Box(columns, "panel", "gear");
            ScreenParts.Text(right, "Board", "heading");
            var row = ScreenParts.Box(right, "row");
            IReadOnlyList<BoardDefinition> boards = Boards.All;
            _boards = new Button[boards.Count];
            for (var i = 0; i < _boards.Length; i++)
            {
                var board = boards[i];
                _boards[i] = ScreenParts.Button(row, board.Name, () => Choose(board), "choice", "third");
            }
            for (var i = 0; i < Stats.Length; i++) MakeBar(right, i);

            Outfits = ScreenParts.Box(right, "outfits");
            ScreenParts.Text(Outfits, "Outfit", "heading", "spaced");
            row = ScreenParts.Box(Outfits, "row");
            for (var i = 0; i < _outfits.Length; i++)
            {
                var outfit = i;
                var worn = art.Outfit(i);
                _outfits[i] = ScreenParts.Button(row, "", () => Choose(outfit), "choice", "third", "outfit");
                var colour = ScreenParts.Box(_outfits[i], "swatch");
                colour.style.backgroundColor = worn.MainColor;
                ScreenParts.Text(_outfits[i], worn.DisplayName, "outfit-name");
            }

            StreetRiders = ScreenParts.Box(right, "outfits");
            ScreenParts.Text(StreetRiders, "Rider", "heading", "spaced");
            row = ScreenParts.Box(StreetRiders, "row");
            _characters = new Button[art.StreetOutfits.Count];
            for (var i = 0; i < _characters.Length; i++)
            {
                var character = i;
                _characters[i] = ScreenParts.Button(row, "", () => ChooseCharacter(character), "choice", "character");
                ScreenParts.Text(_characters[i], art.StreetOutfits[i].DisplayName, "character-name");
            }
            row = ScreenParts.Box(StreetRiders, "row");
            for (var i = 0; i < _colours.Length; i++)
            {
                var colours = i;
                _colours[i] = ScreenParts.Button(row, "", () => ChooseColours(colours), "choice", "colours");
                _swatches[i] = ScreenParts.Box(_colours[i], "swatch", "small");
                _colourNames[i] = ScreenParts.Text(_colours[i], "", "outfit-name");
            }

            var foot = ScreenParts.Box(page, "foot");
            ScreenParts.Button(foot, "Back", () => BackPressed?.Invoke(), "quiet");
            ScreenParts.Text(foot, "Esc or B to go back", "hint");
            ConfirmButton = ScreenParts.Button(foot, "RACE", () => ConfirmPressed?.Invoke(), "go");
            ShowChoices();
        }

        internal Button TrickButton(int trick) => _tricks[trick];
        internal Button BoardButton(int board) => _boards[board];
        internal Button OutfitButton(int outfit) => _outfits[outfit];
        internal Button CharacterButton(int character) => _characters[character];
        internal Button ColourButton(int colours) => _colours[colours];

        /// <summary>Call when the screen comes up: the rider may have been the last race's winner.</summary>
        internal void Refresh()
        {
            if (Preview != null)
            {
                Preview.Cheering = false;
                Preview.Trick = -1;
            }
            ShowChoices();
        }

        internal void GoBack() => BackPressed?.Invoke();

        void MakeTrick(VisualElement grid, int index)
        {
            var trick = _flow.Tricks[index];
            var button = _tricks[index] = ScreenParts.Button(grid, "", () => Toggle(index), "choice", "trick");
            ScreenParts.Text(button, trick.Name, "trick-name");
            ScreenParts.Text(button, FormattableString.Invariant(
                $"{trick.SmallSeconds:0.00} s, big {trick.BigSeconds:0.00} s"), "trick-time");
            _keys[index] = ScreenParts.Text(button, "", "trick-key");
            button.RegisterCallback<FocusEvent>(_ => Perform(index));
            button.RegisterCallback<BlurEvent>(_ => Perform(-1));
        }

        void Perform(int trick)
        {
            if (Preview != null) Preview.Trick = trick;
        }

        void MakeBar(VisualElement parent, int stat)
        {
            var line = ScreenParts.Box(parent, "stat");
            ScreenParts.Text(line, Stats[stat].name, "stat-name");
            var bar = ScreenParts.Box(line, "stat-bar");
            _bars[stat] = ScreenParts.Box(bar, "stat-fill");
            ScreenParts.Box(bar, "stat-even");
        }

        void Toggle(int trick)
        {
            // A press can still come in the frame the race begins.
            if (_flow.Current != GameScreen.Loadout) return;
            _flow.ToggleTrick(trick);
            ShowChoices();
        }

        void Choose(BoardDefinition board)
        {
            _flow.Board = board;
            ShowChoices();
        }

        void Choose(int outfit)
        {
            _flow.Outfit = outfit;
            ShowChoices();
        }

        void ChooseCharacter(int character)
        {
            _flow.StreetOutfit = character;
            ShowChoices();
        }

        void ChooseColours(int colours)
        {
            _flow.StreetColours = colours;
            ShowChoices();
        }

        void ShowStreetRiders()
        {
            for (var i = 0; i < _characters.Length; i++) _characters[i].EnableInClassList("picked", i == _flow.StreetOutfit);
            var worn = _art.Outfit(_flow.StreetOutfit, RidingRules.Street);
            for (var i = 0; i < _colours.Length; i++)
            {
                _colours[i].EnableInClassList("picked", i == _flow.StreetColours);
                _swatches[i].style.backgroundColor = worn.Colours[i].MainColor;
                _colourNames[i].text = worn.Colours[i].DisplayName;
            }
        }

        void ShowChoices()
        {
            var picks = _flow.Loadout;
            for (var i = 0; i < _tricks.Length; i++)
            {
                var key = Array.IndexOf(picks, i);
                _tricks[i].EnableInClassList("picked", key >= 0);
                _keys[i].text = key >= 0 ? ControlNames.Tricks[key] : "";
                _keys[i].style.display = key >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            _count.text = $"{picks.Length} of 4";
            for (var i = 0; i < _boards.Length; i++)
                _boards[i].EnableInClassList("picked", Boards.All[i] == _flow.Board);
            var street = _flow.Rules == RidingRules.Street;
            Outfits.style.display = street ? DisplayStyle.None : DisplayStyle.Flex;
            StreetRiders.style.display = street ? DisplayStyle.Flex : DisplayStyle.None;
            ShowStreetRiders();
            for (var i = 0; i < _outfits.Length; i++) _outfits[i].EnableInClassList("picked", i == _flow.Outfit);
            for (var i = 0; i < _bars.Length; i++)
                _bars[i].style.width = Length.Percent(100f * Mathf.InverseLerp(BarMin, BarMax, Stats[i].of(_flow.Board)));
            ConfirmButton.SetEnabled(_flow.CanConfirmLoadout);
            if (Preview != null) Preview.Wear(_flow.Board.Id, _flow.OutfitWorn, _flow.ColoursWorn, _flow.Rules);
        }
    }
}
