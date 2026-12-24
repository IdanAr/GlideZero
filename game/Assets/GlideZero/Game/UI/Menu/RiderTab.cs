using System;
using System.Collections.Generic;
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
    public enum RiderLine
    {
        Head,
        // In the order of Slot.
        Top,
        Legs,
        Shoes,
        Board,
        Tricks,
    }

    /// <summary>
    /// The player's rider, line by line. A line opens its list, and what is chosen there is
    /// equipped at once. Clothes have a shop too, where pieces are tried on: the rider wears
    /// them in this tab only, and never in a race, until they are bought.
    /// </summary>
    public sealed class RiderTab : HubPage
    {
        const float RowHeight = 93f;
        const int RowsInView = 4;
        /// <summary>A second press sooner than this is the same press twice, not a yes.</summary>
        const float AskSeconds = 0.25f;
        static readonly RiderLine[] AllLines = (RiderLine[])Enum.GetValues(typeof(RiderLine));
        static readonly string[] SlotNames = { "Top", "Trousers", "Shoes" };

        readonly GameFlow _flow;
        readonly ArtLibrary _art;
        readonly MenuStage _stage;
        readonly RowList.Line[] _lines;
        readonly VisualElement _right;
        readonly Label _title;
        readonly Label _count;
        readonly VisualElement _ownOrShop;
        readonly Label _soldOut;
        readonly VisualElement _trickList;
        readonly Button[] _tricks;
        readonly Label[] _keys;
        readonly VisualElement _colourPart;
        readonly Button[] _colours = new Button[StreetLooks.ColoursEach];
        readonly VisualElement[] _swatches = new VisualElement[StreetLooks.ColoursEach];
        readonly Label[] _colourNames = new Label[StreetLooks.ColoursEach];
        readonly VisualElement _buyPart;
        readonly Label _buyNote;

        IReadOnlyList<Piece> _shown = Array.Empty<Piece>();
        Button _wanted;
        float _askedAt;

        /// <summary>Another button is to be selected.</summary>
        internal event Action Changed;
        /// <summary>Something else is tried on, or nothing any more.</summary>
        internal event Action LookChanged;

        internal Func<float> Clock { get; set; } = () => Time.unscaledTime;
        internal RiderLine Line { get; private set; } = RiderLine.Top;
        internal bool InShop { get; private set; }
        /// <summary>The piece that is tried on, or null.</summary>
        internal Piece Trying { get; private set; }
        /// <summary>The next press of the buy button buys.</summary>
        internal bool Asking { get; private set; }
        /// <summary>What the rider in the middle wears, with what is tried on.</summary>
        internal RiderLook Look => _flow.Equipped.LookWith(Trying, 0);

        internal RowList List { get; }
        internal StatBars Bars { get; }
        internal Label TryingNote { get; }
        internal Button YoursButton { get; }
        internal Button ShopButton { get; }
        internal Button BuyButton { get; }
        internal string BuyNote => _buyNote.text;
        internal Button LineButton(RiderLine line) => _lines[(int)line].Button;
        internal Button RowButton(int row) => List.Button(row);
        internal Button TrickButton(int trick) => _tricks[trick];
        internal Button ColourButton(int colours) => _colours[colours];

        internal override Button Default => _wanted;
        internal override bool ShowsRider => true;

        Slot OpenSlot => (Slot)(Line - RiderLine.Top);
        bool IsClothes => Line >= RiderLine.Top && Line <= RiderLine.Shoes;
        int Missing => Trying == null ? 0 : Math.Max(0, Trying.Price - _flow.Locker.Coins);
        // A press can still come in the frame the race begins.
        bool InMenu => _flow.Current == GameScreen.MainMenu;

        internal RiderTab(GameFlow flow, ArtLibrary art, MenuStage stage) : base("Rider")
        {
            _flow = flow;
            _art = art;
            _stage = stage;

            var left = ScreenParts.Box(Root, "panel", "rider-who");
            ScreenParts.Text(left, "YOUR RIDER", "heading");
            _lines = AllLines.Select(line => new RowList.Line(left, () => Open(line))).ToArray();
            ScreenParts.Text(left, "Pick a line to change it. Rivals dress from the same sets. Against the clock, clothes only change your looks. On Sky Park you ride as its old rider.",
                "quiet-text", "rider-note");

            _right = ScreenParts.Box(Root, "panel", "rider-gear");
            var head = ScreenParts.Box(_right, "row");
            _title = ScreenParts.Text(head, "", "heading");
            _count = ScreenParts.Text(head, "", "quiet-text");
            _ownOrShop = ScreenParts.Box(_right, "row", "own-or-shop");
            YoursButton = ScreenParts.Button(_ownOrShop, "", () => OpenShop(false), "chip", "share");
            ShopButton = ScreenParts.Button(_ownOrShop, "", () => OpenShop(true), "chip", "share");
            List = new RowList(_right, RowHeight, RowsInView);
            List.Pressed += Press;
            _soldOut = ScreenParts.Text(_right, "You own them all", "sold-out");

            _trickList = ScreenParts.Box(_right);
            _tricks = new Button[flow.Tricks.All.Count];
            _keys = new Label[_tricks.Length];
            for (var i = 0; i < _tricks.Length; i++) MakeTrick(i);

            _colourPart = ScreenParts.Box(_right);
            ScreenParts.Text(_colourPart, "COLOURS", "heading");
            var colours = ScreenParts.Box(_colourPart, "row");
            for (var i = 0; i < _colours.Length; i++)
            {
                var way = i;
                _colours[i] = ScreenParts.Button(colours, "", () => ChooseColours(way), "chip", "share", "colour");
                _swatches[i] = ScreenParts.Box(_colours[i], "swatch");
                _colourNames[i] = ScreenParts.Text(_colours[i], "");
            }

            ScreenParts.Box(_right, "filler");
            Bars = new StatBars(_right);
            _buyPart = ScreenParts.Box(_right);
            BuyButton = ScreenParts.Button(_buyPart, "", PressBuy, "go", "buy");
            BuyButton.RegisterCallback<BlurEvent>(_ => StopAsking());
            _buyNote = ScreenParts.Text(_buyPart, "", "quiet-text", "buy-note");
            TryingNote = ScreenParts.Text(ScreenParts.Box(Root, "trying-place"), "TRYING ON, NOT YOURS YET", "trying");

            Root.RegisterCallback<NavigationMoveEvent>(Move);
            flow.Equipped.Changed += Show;
            Refresh();
        }

        /// <summary>The tab comes up: at the top, or at the tricks while there aren't enough to race.</summary>
        internal override void Refresh()
        {
            Leave();
            var ready = _flow.Equipped.Ready;
            Line = ready ? RiderLine.Top : RiderLine.Tricks;
            // The first trick that isn't picked, so that one more press picks it.
            _wanted = ready ? LineButton(Line)
                : _tricks[Enumerable.Range(0, _tricks.Length).First(trick => !_flow.Equipped.Tricks.Contains(trick))];
            Show();
        }

        internal override bool GoBack()
        {
            if (Asking) StopAsking();
            else if (InShop) OpenShop(false);
            else return false;
            return true;
        }

        void Leave()
        {
            var tried = Trying != null;
            (InShop, Asking, Trying) = (false, false, null);
            if (tried) LookChanged?.Invoke();
        }

        internal void Open(RiderLine line)
        {
            Leave();
            Line = line;
            Show();
            Want(IsClothes ? RowButton(Chosen(OwnPieces(), _flow.Equipped.Piece(OpenSlot)))
                : line == RiderLine.Head ? RowButton(_flow.Equipped.HeadIndex)
                : line == RiderLine.Board ? RowButton(Chosen(Boards.All, _flow.Equipped.Board)) : _tricks[0]);
        }

        /// <summary>The shop of the open slot, with its first piece tried on, or the player's own pieces.</summary>
        internal void OpenShop(bool shop)
        {
            if (!shop)
            {
                Open(Line);
                return;
            }
            (InShop, Asking) = (true, false);
            Trying = ShopPieces().FirstOrDefault();
            Show();
            LookChanged?.Invoke();
            Want(Trying == null ? ShopButton : RowButton(0));
        }

        /// <summary>A row of the list was pressed.</summary>
        internal void Press(int row)
        {
            if (!InMenu) return;
            if (Line == RiderLine.Head) _flow.Equipped.WearHead(_flow.Equipped.Heads[row]);
            else if (Line == RiderLine.Board) _flow.Equipped.Ride(Boards.All[row]);
            else if (!InShop)
            {
                if (_shown[row] != _flow.Equipped.Piece(OpenSlot)) _flow.Equipped.Wear(_shown[row], 0);
            }
            else if (_shown[row] == Trying) Want(BuyButton);
            else
            {
                (Trying, Asking) = (_shown[row], false);
                Show();
                LookChanged?.Invoke();
                Want(RowButton(row));
            }
        }

        internal void ChooseColours(int colours)
        {
            if (InMenu && IsClothes) _flow.Equipped.Wear(_flow.Equipped.Piece(OpenSlot), colours);
        }

        /// <summary>The first press asks, the second buys the piece and puts it on.</summary>
        internal void PressBuy()
        {
            if (!InMenu || Trying == null || Missing > 0) return;
            if (!Asking)
            {
                (Asking, _askedAt) = (true, Clock());
                ShowBuy();
                return;
            }
            if (Clock() - _askedAt < AskSeconds) return;
            var piece = Trying;
            Asking = false;
            if (!_flow.Locker.TryBuy(piece)) return;
            _flow.Equipped.Wear(piece, 0);
            Open(Line);
            if (_stage != null) _stage.ShowTrick(_flow.Equipped.Tricks.FirstOrDefault());
        }

        /// <summary>The player moved away from the question.</summary>
        internal void StopAsking()
        {
            if (!Asking) return;
            Asking = false;
            ShowBuy();
        }

        void Want(Button button)
        {
            _wanted = button;
            Changed?.Invoke();
        }

        static int Chosen<T>(IReadOnlyList<T> all, T one) where T : class
        {
            for (var i = 0; i < all.Count; i++)
                if (all[i] == one) return i;
            return 0;
        }

        Piece[] OwnPieces() => _flow.Equipped.Pieces.All
            .Where(piece => piece.Slot == OpenSlot && (_flow.Locker.Owns(piece) || piece == _flow.Equipped.Piece(OpenSlot))).ToArray();

        Piece[] ShopPieces() => _flow.Equipped.Pieces.All.Where(piece => piece.Slot == OpenSlot).Except(OwnPieces()).ToArray();

        static string Gives(Piece piece) => $"{piece.Stat} +{piece.Points}";

        void MakeTrick(int index)
        {
            var trick = _flow.Tricks[index];
            var button = _tricks[index] = ScreenParts.Button(_trickList, "", () =>
            {
                if (InMenu) _flow.Equipped.ToggleTrick(index);
            }, "line");
            ScreenParts.Text(button, trick.Name, "line-name");
            ScreenParts.Text(button, FormattableString.Invariant($"{trick.SmallSeconds:0.00} or {trick.BigSeconds:0.00} s"), "quiet-text");
            _keys[index] = ScreenParts.Text(button, "", "trick-key");
            button.RegisterCallback<FocusEvent>(_ =>
            {
                if (_stage != null) _stage.ShowTrick(index);
            });
        }

        static void ShowIf(VisualElement part, bool shown) => part.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        void Show()
        {
            ShowLines();
            var tricks = Line == RiderLine.Tricks;
            _title.text = IsClothes ? SlotNames[(int)OpenSlot].ToUpperInvariant() : Line.ToString().ToUpperInvariant();
            ShowIf(_ownOrShop, IsClothes);
            ShowIf(_trickList, tricks);
            ShowIf(_count, tricks);
            List.ShowIf(!tricks);
            if (tricks) ShowTricks();
            else if (Line == RiderLine.Head) ShowHeads();
            else if (Line == RiderLine.Board) ShowBoards();
            else ShowPieces();
            ShowIf(_soldOut, InShop && _shown.Count == 0);
            ShowColours();

            var equipped = _flow.Equipped;
            Bars.Show(Trying == null ? "HOW YOU RIDE" : "IF YOU WEAR IT", equipped.Stats, equipped.StatsOf(Look), equipped.Board);
            ShowIf(TryingNote, Trying != null);
            ShowBuy();
        }

        void ShowLines()
        {
            var equipped = _flow.Equipped;
            void Fill(RiderLine line, Texture2D picture, string name, string under) =>
                _lines[(int)line].Show(new RowList.Row { Picture = picture, Name = name, Under = under, Picked = line == Line });
            Fill(RiderLine.Head, _art.Picture(PartPictures.Head(equipped.Head)), _art.StreetOutfits[equipped.HeadIndex].DisplayName, "Head, looks only");
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
            {
                var piece = equipped.Piece(slot);
                Fill(RiderLine.Top + (int)slot, PartPictures.Show(_art, piece, equipped.Colours(slot)), piece.Name, $"{SlotNames[(int)slot]}, {Gives(piece)}");
            }
            Fill(RiderLine.Board, _art.Picture(PartPictures.Board(equipped.Board.Id)), equipped.Board.Name, "Board");
            var tricks = equipped.Tricks;
            Fill(RiderLine.Tricks, null, tricks.Count == 0 ? "None" : string.Join(", ", tricks.Select(trick => _flow.Tricks[trick].Name)),
                equipped.Ready ? "Tricks" : $"Tricks, {tricks.Count} of {ControlNames.Tricks.Length} picked");
            LineButton(RiderLine.Tricks).AddToClassList("small");
        }

        void ShowHeads() => List.Show(_art.StreetOutfits.Select((outfit, i) => new RowList.Row
        {
            Picture = _art.Picture(PartPictures.Head(outfit.Id)), Name = outfit.DisplayName, Under = "Looks only", Picked = i == _flow.Equipped.HeadIndex,
        }).ToArray());

        void ShowBoards() => List.Show(Boards.All.Select(board => new RowList.Row
        {
            Picture = _art.Picture(PartPictures.Board(board.Id)), Name = board.Name, Under = Strength(board), Picked = board == _flow.Equipped.Board,
        }).ToArray());

        /// <summary>What a board is best at, from the same numbers as the bars.</summary>
        static string Strength(BoardDefinition board)
        {
            var best = ((Stat[])Enum.GetValues(typeof(Stat))).OrderByDescending(stat => StatBars.Points(stat, default, board)).First();
            var points = StatBars.Points(best, default, board);
            return points < 1f ? "Even in everything" : $"{best} {StatBars.Number(points)}";
        }

        void ShowPieces()
        {
            var (own, shop) = (OwnPieces(), ShopPieces());
            YoursButton.text = $"Yours, {own.Length}";
            ShopButton.text = $"Shop, {shop.Length}";
            YoursButton.EnableInClassList("picked", !InShop);
            ShopButton.EnableInClassList("picked", InShop);
            _shown = InShop ? shop : own;
            var worn = _flow.Equipped.Piece(OpenSlot);
            List.Show(_shown.Select(piece => new RowList.Row
            {
                Picture = PartPictures.Show(_art, piece, piece == worn ? _flow.Equipped.Colours(OpenSlot) : 0),
                Name = piece.Name,
                Under = Gives(piece),
                Note = InShop ? piece.Price.ToString() : piece == worn ? "Worn" : null,
                InCoins = InShop,
                Picked = piece == (InShop ? Trying : worn),
                Colours = PartPictures.Colours(_art, piece) == 1 ? null : ColoursOf(piece).Select(way => way.MainColor).ToArray(),
            }).ToArray());
        }

        ColourArt[] ColoursOf(Piece piece) => _art.StreetOutfits.First(outfit => outfit.Id == piece.Set.Outfit).Colours;

        void ShowColours()
        {
            var choice = IsClothes && !InShop && PartPictures.Colours(_art, _flow.Equipped.Piece(OpenSlot)) > 1;
            ShowIf(_colourPart, choice);
            if (!choice) return;
            var ways = ColoursOf(_flow.Equipped.Piece(OpenSlot));
            for (var i = 0; i < _colours.Length; i++)
            {
                _colours[i].EnableInClassList("picked", i == _flow.Equipped.Colours(OpenSlot));
                _swatches[i].style.backgroundColor = ways[i].MainColor;
                _colourNames[i].text = ways[i].DisplayName;
            }
        }

        void ShowBuy()
        {
            ShowIf(_buyPart, Trying != null);
            if (Trying == null) return;
            BuyButton.EnableInClassList("short", Missing > 0);
            var leaves = $"Leaves you {Coins(_flow.Locker.Coins - Trying.Price)}";
            BuyButton.text = Missing > 0 ? $"{Missing} more {(Missing == 1 ? "coin" : "coins")} needed" : Asking ? "YES, BUY IT" : $"BUY FOR {Trying.Price}";
            _buyNote.text = Missing > 0 ? $"A race pays {Equipment.Coins.Least} to {Equipment.Coins.Most}"
                : Asking ? $"Buy for {Trying.Price}? {leaves}" : leaves;
        }

        static string Coins(int count) => count == 1 ? "1 coin" : $"{count} coins";

        void ShowTricks()
        {
            var picks = _flow.Equipped.Tricks.ToArray();
            _count.text = $"{picks.Length} of {ControlNames.Tricks.Length} picked";
            for (var i = 0; i < _tricks.Length; i++)
            {
                var key = Array.IndexOf(picks, i);
                _tricks[i].EnableInClassList("picked", key >= 0);
                _keys[i].text = key >= 0 ? ControlNames.Tricks[key] : "";
                _keys[i].style.visibility = key >= 0 ? Visibility.Visible : Visibility.Hidden;
            }
        }

        /// <summary>
        /// Up and down go along a panel, left and right cross the rider. Only up from the
        /// highest is left to the menu, which goes to the tabs.
        /// </summary>
        void Move(NavigationMoveEvent move)
        {
            if (!(move.target is Button from)) return;
            var step = move.direction switch
            {
                NavigationMoveEvent.Direction.Down => 1,
                NavigationMoveEvent.Direction.Up => -1,
                _ => 0,
            };
            var line = Array.FindIndex(_lines, one => one.Button == from);
            if (line >= 0)
            {
                if (move.direction == NavigationMoveEvent.Direction.Right)
                {
                    if (AllLines[line] == Line && _right.Contains(_wanted)) Select(move, _wanted);
                    else Open(AllLines[line]);
                    Keep(move);
                }
                else if (step != 0 && line + step >= 0) Select(move, _lines[Math.Min(line + step, _lines.Length - 1)].Button);
                else if (step == 0) Keep(move);
                return;
            }

            // The rows of the right panel, from top to bottom; the arrow ends at the picked one of a row.
            var rows = RightRows();
            var at = rows.FindIndex(row => row.Contains(from));
            if (at < 0) return;
            if (step != 0)
            {
                if (at + step < 0) return;
                var next = rows[Math.Min(at + step, rows.Count - 1)];
                Select(move, next.Contains(from) ? from : next.FirstOrDefault(button => button.ClassListContains("picked")) ?? next[0]);
                return;
            }
            var beside = Array.IndexOf(rows[at], from) + (move.direction == NavigationMoveEvent.Direction.Right ? 1 : -1);
            if (beside < 0) Select(move, LineButton(Line));
            else Select(move, rows[at][Math.Min(beside, rows[at].Length - 1)]);
        }

        static void Keep(NavigationMoveEvent move)
        {
            (move.target as VisualElement)?.focusController?.IgnoreEvent(move);
            move.StopPropagation();
        }

        List<Button[]> RightRows()
        {
            var rows = new List<Button[]>();
            if (IsClothes) rows.Add(new[] { YoursButton, ShopButton });
            if (Line == RiderLine.Tricks) rows.AddRange(_tricks.Select(trick => new[] { trick }));
            else rows.AddRange(Enumerable.Range(0, List.Count).Select(row => new[] { RowButton(row) }));
            if (_colourPart.style.display == DisplayStyle.Flex) rows.Add(_colours);
            if (Trying != null) rows.Add(new[] { BuyButton });
            return rows;
        }
    }
}
