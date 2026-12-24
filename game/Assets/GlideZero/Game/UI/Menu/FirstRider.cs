using System;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// The first start: a head and the set that is free, chosen once. It lies over the menu
    /// until then. Who played before there were clothes to buy finds their rider picked.
    /// </summary>
    public sealed class FirstRider : HubPage
    {
        const float RowHeight = 93f;

        readonly GameFlow _flow;
        readonly RowList _heads;
        readonly RowList _sets;
        readonly ArtLibrary _art;
        readonly Label _paid;
        readonly Label _trouble;
        int _head;
        int _set;

        /// <summary>Another head or set is shown.</summary>
        internal event Action LookChanged;
        internal event Action Done;

        internal StatBars Bars { get; }
        internal Button ConfirmButton { get; }
        internal Button HeadButton(int head) => _heads.Button(head);
        internal Button SetButton(int set) => _sets.Button(set);
        internal override Button Default => HeadButton(_head);
        internal override bool ShowsRider => true;

        PieceSet Set => _flow.Equipped.Pieces.Sets[_set];

        /// <summary>The chosen rider. A set that is worn already keeps its colours.</summary>
        internal RiderLook Look
        {
            get
            {
                var outfit = _art.StreetOutfits.ToList().FindIndex(one => one.Id == Set.Outfit);
                Worn On(Slot slot) => new Worn(outfit, ColoursOn(slot));
                return new RiderLook(_head, On(Slot.Top), On(Slot.Legs), On(Slot.Shoes));
            }
        }

        int ColoursOn(Slot slot) => _flow.Equipped.Piece(slot).Set == Set ? _flow.Equipped.Colours(slot) : 0;

        internal FirstRider(GameFlow flow, ArtLibrary art) : base("FirstRider")
        {
            _flow = flow;
            _art = art;
            var left = ScreenParts.Box(Root, "panel", "rider-who");
            ScreenParts.Text(left, "WHO RIDES?", "heading");
            _heads = new RowList(left, RowHeight, 4);
            _heads.Pressed += ChooseHead;
            ScreenParts.Text(left, "Heads only change your looks. You can swap everything later in the Rider tab.", "quiet-text", "rider-note");
            _paid = ScreenParts.Text(left, "", "rider-note", "medals-paid");
            _trouble = ScreenParts.Text(left, "", "rider-note", "medals-paid");

            var right = ScreenParts.Box(Root, "panel", "rider-gear");
            ScreenParts.Text(right, "YOUR FIRST SET IS FREE", "heading");
            _sets = new RowList(right, RowHeight, 4);
            _sets.Pressed += ChooseSet;
            ScreenParts.Text(right, "Races pay coins for the other pieces, and all of them mix.", "quiet-text", "rider-note");
            ScreenParts.Box(right, "filler");
            Bars = new StatBars(right);
            ConfirmButton = ScreenParts.Button(right, "THAT'S ME", Confirm, "go", "buy");

            Root.RegisterCallback<NavigationMoveEvent>(Move);
            Refresh();
        }

        internal override void Refresh()
        {
            _head = _flow.Equipped.HeadIndex;
            _set = Math.Max(0, _flow.Equipped.Pieces.Sets.ToList().IndexOf(_flow.Equipped.Piece(Slot.Top).Set));
            Show();
        }

        internal void ChooseHead(int head)
        {
            _head = head;
            Show();
            LookChanged?.Invoke();
        }

        internal void ChooseSet(int set)
        {
            _set = set;
            Show();
            LookChanged?.Invoke();
        }

        internal void Confirm()
        {
            if (_flow.Locker.Started) return;
            var (set, head) = (Set, _flow.Equipped.Heads[_head]);
            var colours = set.Pieces.Select(piece => ColoursOn(piece.Slot)).ToArray();
            // The set first: until one is chosen, another head brings its own clothes.
            _flow.Locker.Start(set.Id);
            _flow.Equipped.WearHead(head);
            for (var i = 0; i < colours.Length; i++) _flow.Equipped.Wear(set.Pieces[i], colours[i]);
            Done?.Invoke();
        }

        void Show()
        {
            _heads.Show(_art.StreetOutfits.Select((outfit, i) => new RowList.Row
            {
                Picture = _art.Picture(PartPictures.Head(outfit.Id)), Name = outfit.DisplayName, Under = "Looks only", Picked = i == _head,
            }).ToArray());
            _sets.Show(_flow.Equipped.Pieces.Sets.Select((set, i) => new RowList.Row
            {
                Picture = PartPictures.Show(_art, set.Pieces[0], i == _set ? ColoursOn(Slot.Top) : 0), Name = set.Name,
                Under = $"{set.Stat} +{set.Pieces.Sum(piece => piece.Points)}", Picked = i == _set,
            }).ToArray());
            var stats = _flow.Equipped.Pieces.StatsOf(Set.Pieces);
            Bars.Show("HOW YOU RIDE", stats, stats, _flow.Equipped.Board);
            _paid.text = $"The medals you already have paid {_flow.Locker.Coins} coins.";
            _trouble.text = _flow.Locker.Trouble switch
            {
                FileTrouble.Damaged => "Your coins and clothes could not be loaded: their file is damaged. It is kept beside the new one.",
                FileTrouble.Unreadable => "Your coins and clothes could not be loaded. Close the game and start it again: until then nothing you earn or buy is saved.",
                _ => "",
            };
            _trouble.style.display = _trouble.text == "" ? DisplayStyle.None : DisplayStyle.Flex;
            _paid.style.display = _flow.Locker.Coins > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The arrows stay on this page: there is nowhere else to go yet.</summary>
        void Move(NavigationMoveEvent move)
        {
            if (!(move.target is Button from)) return;
            var (head, set) = (_heads.IndexOf(from), _sets.IndexOf(from));
            var last = _sets.Count - 1;
            var to = move.direction switch
            {
                NavigationMoveEvent.Direction.Up => head > 0 ? HeadButton(head - 1) : set > 0 ? SetButton(set - 1) : head < 0 && set < 0 ? SetButton(last) : from,
                NavigationMoveEvent.Direction.Down => head >= 0 ? head < _heads.Count - 1 ? HeadButton(head + 1) : ConfirmButton
                    : set >= 0 && set < last ? SetButton(set + 1) : ConfirmButton,
                NavigationMoveEvent.Direction.Right => head >= 0 ? SetButton(_set) : from,
                NavigationMoveEvent.Direction.Left => head >= 0 ? from : HeadButton(_head),
                _ => from,
            };
            Select(move, to);
        }
    }
}
