using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Race;
using GlideZero.Simulation;

namespace GlideZero.Game.Persistence
{
    /// <summary>
    /// What the player has equipped: rider, colours, board and tricks. The menus show it and
    /// the race is made from it. Every choice is saved at once, by id, so that a list that
    /// grows or changes its order changes nobody's choice.
    /// </summary>
    public sealed class EquippedSet
    {
        const int TrickCount = 4;
        static readonly string[] StartingTricks = { "grab", "spin", "kickflip", "backflip" };

        // What a file doesn't say stays as it is here: the starting set.
        [Serializable]
        class Data
        {
            public string character = "";
            public int colours;
            public string board = "";
            public string[] tricks = StartingTricks.ToArray();
        }

        readonly SafeFile _file;
        readonly TrickCatalog _catalog;
        readonly List<int> _tricks;

        /// <summary>Raised after any choice has changed.</summary>
        public event Action Changed;

        /// <summary>The set of the game's own riders and tricks.</summary>
        public static EquippedSet Load(string path) => new EquippedSet(path,
            ArtLibrary.Load().StreetOutfits.Select(outfit => outfit.Id).ToArray(), TrickCatalog.Default);

        /// <param name="path">Where it is kept; null keeps it nowhere.</param>
        /// <param name="characters">The ids of the riders there are; the first is the starting one.</param>
        public EquippedSet(string path, IReadOnlyList<string> characters, TrickCatalog tricks)
        {
            if (characters == null || characters.Count == 0) throw new ArgumentException("No riders.", nameof(characters));
            Characters = characters;
            _catalog = tricks ?? throw new ArgumentNullException(nameof(tricks));
            _file = path == null ? null : new SafeFile(path, "file of what is equipped");
            var data = _file == null ? new Data() : _file.Load<Data>(_ => true);

            // Each on its own, so that one thing that is gone doesn't take the rest with it.
            CharacterIndex = Math.Max(0, IndexOf(characters, data.character));
            var knows = characters[CharacterIndex] == data.character;
            Colours = knows && data.colours >= 0 && data.colours < StreetLooks.ColoursEach ? data.colours : 0;
            Board = Boards.All.FirstOrDefault(board => board.Id == data.board) ?? Boards.Allround;
            _tricks = Known(data.tricks ?? StartingTricks);
        }

        public IReadOnlyList<string> Characters { get; }
        public string Character => Characters[CharacterIndex];
        public int CharacterIndex { get; private set; }
        public int Colours { get; private set; }
        public BoardDefinition Board { get; private set; }
        /// <summary>In trick key order.</summary>
        public IReadOnlyList<int> Tricks => _tricks;
        /// <summary>Four different tricks are picked, as a race needs.</summary>
        public bool Ready => _catalog.ValidateLoadout(_tricks.ToArray());

        public void Wear(string character, int colours)
        {
            var index = IndexOf(Characters, character);
            if (index < 0) throw new ArgumentException($"No rider {character}.", nameof(character));
            if (colours < 0 || colours >= StreetLooks.ColoursEach) throw new ArgumentOutOfRangeException(nameof(colours));
            if (index == CharacterIndex && colours == Colours) return;
            CharacterIndex = index;
            Colours = colours;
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
                character = Character,
                colours = Colours,
                board = Board.Id,
                tricks = _tricks.Select(trick => _catalog[trick].Id).ToArray(),
            });
            Changed?.Invoke();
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
