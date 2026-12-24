using System;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Equipment;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>Who rides, in which colours, on which board and with which four tricks. Each choice is equipped at once.</summary>
    public sealed class RiderTab : HubPage
    {
        // The range the bars span, wide enough for every board. An even 1 is the middle.
        const float BarMin = 0.7f;
        const float BarMax = 1.3f;

        static readonly (string name, Func<RiderTuning, TuningSet, float> of)[] Stats =
        {
            ("Top speed", (rider, all) => rider.MaxSpeed / all.BaseMaxSpeed), ("Acceleration", (rider, all) => rider.Accel / all.BaseAccel),
            ("Grip", (rider, all) => rider.Grip / all.BaseGrip),
            ("Cornering", (rider, all) => rider.MaxLateralAccel / all.BaseMaxLateralAccel)
        };

        readonly GameFlow _flow;
        readonly ArtLibrary _art;
        readonly MenuStage _stage;
        readonly Button[] _characters;
        readonly VisualElement[] _characterSwatches;
        readonly Button[] _colours = new Button[StreetLooks.ColoursEach];
        readonly VisualElement[] _swatches = new VisualElement[StreetLooks.ColoursEach];
        readonly Label[] _colourNames = new Label[StreetLooks.ColoursEach];
        readonly Button[] _boards;
        readonly VisualElement[] _bars = new VisualElement[Stats.Length];
        readonly float[] _shares = new float[Stats.Length];
        readonly Button[] _tricks;
        readonly Label[] _keys;
        readonly Label _count;

        /// <summary>While there aren't enough tricks to race: the first that isn't picked, so that one more press picks it.</summary>
        internal override Button Default => _flow.Equipped.Ready ? _characters[_flow.Equipped.HeadIndex]
            : _tricks[Enumerable.Range(0, _tricks.Length).First(trick => !_flow.Equipped.Tricks.Contains(trick))];
        internal override bool ShowsRider => true;

        internal Button CharacterButton(int character) => _characters[character];
        internal Button ColourButton(int colours) => _colours[colours];
        internal Button BoardButton(int board) => _boards[board];
        internal Button TrickButton(int trick) => _tricks[trick];
        internal float BarShare(int stat) => _shares[stat];

        internal RiderTab(GameFlow flow, ArtLibrary art, MenuStage stage) : base("Rider")
        {
            _flow = flow;
            _art = art;
            _stage = stage;

            var left = ScreenParts.Box(Root, "panel", "rider-who");
            ScreenParts.Text(left, "RIDER", "heading");
            _characters = new Button[art.StreetOutfits.Count];
            _characterSwatches = new VisualElement[_characters.Length];
            for (var i = 0; i < _characters.Length; i++)
            {
                var character = i;
                _characters[i] = ScreenParts.Button(left, "", () => ChooseCharacter(character), "line", "tall");
                _characterSwatches[i] = ScreenParts.Box(_characters[i], "swatch");
                ScreenParts.Text(_characters[i], art.StreetOutfits[i].DisplayName, "line-name");
            }
            ScreenParts.Text(left, "COLOURS", "heading", "spaced");
            for (var i = 0; i < _colours.Length; i++)
            {
                var colours = i;
                _colours[i] = ScreenParts.Button(left, "", () => ChooseColours(colours), "line", "tall");
                _swatches[i] = ScreenParts.Box(_colours[i], "swatch");
                _colourNames[i] = ScreenParts.Text(_colours[i], "", "line-name");
            }

            var right = ScreenParts.Box(Root, "panel", "rider-gear");
            ScreenParts.Text(right, "BOARD", "heading");
            var row = ScreenParts.Box(right, "row");
            _boards = Boards.All.Select(board => ScreenParts.Button(row, board.Name, () => ChooseBoard(board), "chip", "share")).ToArray();
            for (var i = 0; i < Stats.Length; i++)
            {
                var line = ScreenParts.Box(right, "stat");
                ScreenParts.Text(line, Stats[i].name, "stat-name");
                var bar = ScreenParts.Box(line, "progress", "stat-bar");
                _bars[i] = ScreenParts.Box(bar, "progress-fill");
            }

            var head = ScreenParts.Box(right, "row", "spaced");
            ScreenParts.Text(head, "TRICKS", "heading");
            _count = ScreenParts.Text(head, "", "quiet-text");
            _tricks = new Button[flow.Tricks.All.Count];
            _keys = new Label[_tricks.Length];
            for (var i = 0; i < _tricks.Length; i++) MakeTrick(right, i);

            // Left and right cross the rider in the middle, whatever is beside them.
            Root.RegisterCallback<NavigationMoveEvent>(move =>
            {
                var button = (Button)move.target;
                if (move.direction == NavigationMoveEvent.Direction.Right && left.Contains(button))
                    Select(move, _boards[Boards.All.ToList().IndexOf(flow.Equipped.Board)]);
                else if (move.direction == NavigationMoveEvent.Direction.Left && right.Contains(button) && Array.IndexOf(_boards, button) <= 0)
                    Select(move, _characters[flow.Equipped.HeadIndex]);
            });

            flow.Equipped.Changed += Show;
            Refresh();
        }

        internal override void Refresh() => Show();

        void MakeTrick(VisualElement parent, int index)
        {
            var trick = _flow.Tricks[index];
            var button = _tricks[index] = ScreenParts.Button(parent, "", () => Toggle(index), "line");
            ScreenParts.Text(button, trick.Name, "line-name");
            ScreenParts.Text(button, FormattableString.Invariant($"{trick.SmallSeconds:0.00} or {trick.BigSeconds:0.00} s"), "quiet-text");
            _keys[index] = ScreenParts.Text(button, "", "trick-key");
            button.RegisterCallback<FocusEvent>(_ =>
            {
                if (_stage != null) _stage.ShowTrick(index);
            });
        }

        // A press can still come in the frame the race begins.
        bool InMenu => _flow.Current == GameScreen.MainMenu;

        void Toggle(int trick)
        {
            if (InMenu) _flow.Equipped.ToggleTrick(trick);
        }

        void ChooseBoard(BoardDefinition board)
        {
            if (InMenu) _flow.Equipped.Ride(board);
        }

        void ChooseCharacter(int character)
        {
            if (InMenu) _flow.Equipped.WearHead(_flow.Equipped.Heads[character]);
        }

        void ChooseColours(int colours)
        {
            if (!InMenu) return;
            foreach (Slot slot in Enum.GetValues(typeof(Slot))) _flow.Equipped.Wear(_flow.Equipped.Piece(slot), colours);
        }

        void Show()
        {
            var equipped = _flow.Equipped;
            for (var i = 0; i < _characters.Length; i++)
            {
                _characters[i].EnableInClassList("picked", i == equipped.HeadIndex);
                _characterSwatches[i].style.backgroundColor = _art.StreetOutfits[i].MainColor;
            }
            var worn = _art.Outfit(equipped.Look.Top.Outfit, RidingRules.Street);
            for (var i = 0; i < _colours.Length; i++)
            {
                _colours[i].EnableInClassList("picked", i == equipped.Colours(Slot.Top));
                _swatches[i].style.backgroundColor = worn.Colours[i].MainColor;
                _colourNames[i].text = worn.Colours[i].DisplayName;
            }

            for (var i = 0; i < _boards.Length; i++) _boards[i].EnableInClassList("picked", Boards.All[i] == equipped.Board);
            var tuning = StatModel.Derive(_flow.PlayerStats, equipped.Board, _flow.Tuning);
            for (var i = 0; i < _bars.Length; i++)
            {
                _shares[i] = Mathf.InverseLerp(BarMin, BarMax, Stats[i].of(tuning, _flow.Tuning));
                _bars[i].style.width = Length.Percent(100f * _shares[i]);
            }

            var picks = equipped.Tricks.ToArray();
            _count.text = $"{picks.Length} of {ControlNames.Tricks.Length} picked";
            for (var i = 0; i < _tricks.Length; i++)
            {
                var key = Array.IndexOf(picks, i);
                _tricks[i].EnableInClassList("picked", key >= 0);
                _keys[i].text = key >= 0 ? ControlNames.Tricks[key] : "";
                _keys[i].style.visibility = key >= 0 ? Visibility.Visible : Visibility.Hidden;
            }
        }
    }
}
