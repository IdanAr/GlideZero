using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Equipment;
using GlideZero.Game.Race;
using GlideZero.Simulation;

namespace GlideZero.Game.Persistence
{
    /// <summary>
    /// What the player has equipped: head, clothes, board and tricks. The menus show it and the
    /// race is made from it. Every choice is saved at once, by id, so that a list that grows or
    /// changes its order changes nobody's choice. Only clothes the locker has can be worn.
    /// </summary>
    public sealed class EquippedSet
    {
        const int TrickCount = 4;
        static readonly string[] StartingTricks = { "grab", "spin", "kickflip", "backflip" };

        [Serializable]
        class WornData
        {
            /// <summary>Empty in a file from before there were pieces.</summary>
            public string id = "";
            public int colours;
        }

        // What a file doesn't say stays as it is here: the starting set.
        [Serializable]
        class Data
        {
            public string head = "";
            public WornData top = new WornData();
            public WornData legs = new WornData();
            public WornData shoes = new WornData();
            public string board = "";
            public string[] tricks = StartingTricks.ToArray();
        }

        /// <summary>The one rider and the colours that a file had before there were pieces.</summary>
        [Serializable]
        class OldData : Data
        {
            public string character = "";
            public int colours;
        }

        readonly SafeFile _file;
        readonly TrickCatalog _catalog;
        readonly PieceCatalog _pieces;
        readonly Locker _locker;
        readonly Piece[] _worn = new Piece[3];
        readonly int[] _colours = new int[3];
        readonly List<int> _tricks;

        /// <summary>Raised after any choice has changed.</summary>
        public event Action Changed;

        /// <summary>The set of the game's own riders, pieces and tricks.</summary>
        /// <param name="locker">Null for one that is kept nowhere.</param>
        public static EquippedSet Load(string path, Locker locker = null) => new EquippedSet(path,
            ArtLibrary.Load().StreetOutfits.Select(outfit => outfit.Id).ToArray(), PieceCatalog.Default,
            locker ?? new Locker(null, PieceCatalog.Default), TrickCatalog.Default);

        /// <param name="path">Where it is kept; null keeps it nowhere.</param>
        /// <param name="heads">The ids of the riders in the art, in its order; the first is the starting one.</param>
        public EquippedSet(string path, IReadOnlyList<string> heads, PieceCatalog pieces, Locker locker, TrickCatalog tricks)
        {
            if (heads == null || heads.Count == 0) throw new ArgumentException("No riders.", nameof(heads));
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _locker = locker ?? throw new ArgumentNullException(nameof(locker));
            _catalog = tricks ?? throw new ArgumentNullException(nameof(tricks));
            foreach (var set in pieces.Sets)
                if (IndexOf(heads, set.Outfit) < 0) throw new ArgumentException($"No {set.Outfit} for {set.Id}.", nameof(heads));
            Heads = heads;
            _file = path == null ? null : new SafeFile(path, "file of what is equipped");
            var data = _file == null ? new OldData() : _file.Load<OldData>(_ => true);

            // Each on its own, so that one thing that is gone doesn't take the rest with it.
            var head = string.IsNullOrEmpty(data.head) ? data.character : data.head;
            HeadIndex = Math.Max(0, IndexOf(heads, head));
            var old = Head == data.character ? data.colours : 0;
            PutOn(Slot.Top, data.top, old);
            PutOn(Slot.Legs, data.legs, old);
            PutOn(Slot.Shoes, data.shoes, old);
            Settle();
            Board = Boards.All.FirstOrDefault(board => board.Id == data.board) ?? Boards.Allround;
            _tricks = Known(data.tricks ?? StartingTricks);
            locker.Changed += () =>
            {
                if (Settle()) Keep();
            };
        }

        public IReadOnlyList<string> Heads { get; }
        public string Head => Heads[HeadIndex];
        public int HeadIndex { get; private set; }
        public Locker Locker => _locker;
        public PieceCatalog Pieces => _pieces;
        public RiderStats Stats => _pieces.StatsOf(_worn);

        /// <summary>What the clothes of a look do, whoever wears them.</summary>
        public RiderStats StatsOf(RiderLook look)
        {
            Piece Of(Worn worn, Slot slot) => _pieces.Sets.First(set => set.Outfit == Heads[worn.Outfit]).Pieces[(int)slot];
            return _pieces.StatsOf(new[] { Of(look.Top, Slot.Top), Of(look.Legs, Slot.Legs), Of(look.Shoes, Slot.Shoes) });
        }

        public RiderLook Look => LookWith(null, 0);
        public BoardDefinition Board { get; private set; }
        /// <summary>In trick key order.</summary>
        public IReadOnlyList<int> Tricks => _tricks;
        /// <summary>Four different tricks are picked, as a race needs.</summary>
        public bool Ready => _catalog.ValidateLoadout(_tricks.ToArray());

        /// <summary>The piece worn there: there always is one.</summary>
        public Piece Piece(Slot slot) => _worn[(int)slot];
        public int Colours(Slot slot) => _colours[(int)slot];

        /// <summary>What the rider would look like in one other piece, or with null as they are.</summary>
        public RiderLook LookWith(Piece other, int colours)
        {
            Worn On(Slot slot) => other != null && other.Slot == slot
                ? new Worn(IndexOf(Heads, other.Set.Outfit), colours)
                : new Worn(IndexOf(Heads, Piece(slot).Set.Outfit), Colours(slot));
            return new RiderLook(HeadIndex, On(Slot.Top), On(Slot.Legs), On(Slot.Shoes));
        }

        public void WearHead(string id)
        {
            var index = IndexOf(Heads, id);
            if (index < 0) throw new ArgumentException($"No head {id}.", nameof(id));
            if (index == HeadIndex) return;
            HeadIndex = index;
            Settle();
            Keep();
        }

        /// <summary>Puts on a piece the player owns, or the worn one in other colours.</summary>
        public void Wear(Piece piece, int colours)
        {
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            if (colours < 0 || colours >= StreetLooks.ColoursEach) throw new ArgumentOutOfRangeException(nameof(colours));
            var slot = (int)piece.Slot;
            if (piece == _worn[slot] && colours == _colours[slot]) return;
            if (piece != _worn[slot] && !_locker.Owns(piece)) throw new InvalidOperationException($"{piece.Id} is not owned.");
            _worn[slot] = piece;
            _colours[slot] = colours;
            Keep();
        }

        public void Ride(BoardDefinition board)
        {
            if (board == null) throw new ArgumentNullException(nameof(board));
            if (board == Board) return;
            Board = board;
            Keep();
        }

        /// <summary>Drops a picked trick, or picks it for the next free key.</summary>
        public void ToggleTrick(int trick)
        {
            if (trick < 0 || trick >= _catalog.All.Count) throw new ArgumentOutOfRangeException(nameof(trick));
            if (!_tricks.Remove(trick))
            {
                if (_tricks.Count == TrickCount) return;
                _tricks.Add(trick);
            }
            Keep();
        }

        void Keep()
        {
            _file?.Save(new Data
            {
                head = Head,
                top = Kept(Slot.Top),
                legs = Kept(Slot.Legs),
                shoes = Kept(Slot.Shoes),
                board = Board.Id,
                tricks = _tricks.Select(trick => _catalog[trick].Id).ToArray(),
            });
            Changed?.Invoke();
        }

        WornData Kept(Slot slot) => new WornData { id = Piece(slot).Id, colours = Colours(slot) };

        PieceSet HeadsOwn => _pieces.Sets.FirstOrDefault(set => set.Outfit == Head) ?? _pieces.Sets[0];

        void PutOn(Slot slot, WornData kept, int oldColours)
        {
            var old = string.IsNullOrEmpty(kept?.id);
            var piece = old ? HeadsOwn.Pieces[(int)slot] : _pieces.Find(kept.id);
            _worn[(int)slot] = piece?.Slot == slot ? piece : null;
            var colours = old ? oldColours : kept.colours;
            _colours[(int)slot] = colours >= 0 && colours < StreetLooks.ColoursEach ? colours : 0;
        }

        /// <summary>
        /// Swaps what isn't owned for the same piece of the free set, or of the head's own set
        /// while no free one is chosen. True if anything was swapped.
        /// </summary>
        bool Settle()
        {
            var changed = false;
            var instead = _locker.FreeSet ?? HeadsOwn;
            for (var slot = 0; slot < _worn.Length; slot++)
            {
                if (_worn[slot] == instead.Pieces[slot] || _locker.Started && _locker.Owns(_worn[slot])) continue;
                _worn[slot] = instead.Pieces[slot];
                _colours[slot] = 0;
                changed = true;
            }
            return changed;
        }

        /// <summary>The tricks by number. One that is gone becomes a starting trick that isn't there yet.</summary>
        List<int> Known(string[] ids)
        {
            var ordered = ids.Distinct().Take(TrickCount).ToList();
            var spare = StartingTricks.Except(ordered).GetEnumerator();
            var known = new List<int>();
            foreach (var id in ordered)
            {
                var trick = IndexOf(id);
                if (trick < 0 && spare.MoveNext()) trick = IndexOf(spare.Current);
                if (trick >= 0) known.Add(trick);
            }
            return known;
        }

        int IndexOf(string trick) => IndexOf(_catalog.All.Select(known => known.Id).ToArray(), trick);

        static int IndexOf(IReadOnlyList<string> list, string id)
        {
            for (var i = 0; i < list.Count; i++)
                if (list[i] == id) return i;
            return -1;
        }
    }
}
