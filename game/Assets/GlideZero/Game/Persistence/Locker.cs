using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Equipment;
using GlideZero.Simulation;

namespace GlideZero.Game.Persistence
{
    /// <summary>
    /// The player's coins and clothes. Every change is saved at once and whole, so a crash
    /// never takes coins without giving the piece. It is only for playing alone: anybody can
    /// change a file on their own computer, so nothing in it may ever count online.
    /// </summary>
    public sealed class Locker
    {
        public const int MostCoins = 999999;
        const string SetForTools = "kickstart";

        [Serializable]
        class Paid
        {
            public string track = "";
            public int medal;
        }

        [Serializable]
        class Data
        {
            public int coins;
            public string freeSet = "";
            /// <summary>Ids, also those of pieces this version doesn't know.</summary>
            public List<string> owned = new List<string>();
            public List<Paid> medals = new List<Paid>();
            // Nothing reads these two yet. Levels, when they come, can credit what was played before.
            public int racesFinished;
            public long coinsEver;
        }

        readonly SafeFile _file;
        readonly PieceCatalog _pieces;
        readonly Data _data;

        /// <param name="path">Where it is kept; null, for tests and tools, keeps it nowhere and starts it.</param>
        public Locker(string path, PieceCatalog pieces)
        {
            _pieces = pieces ?? throw new ArgumentNullException(nameof(pieces));
            _file = path == null ? null : new SafeFile(path, "file of coins and clothes");
            _data = _file == null ? new Data { freeSet = SetForTools }
                : _file.Load<Data>(data => data.owned != null && data.medals != null);
            _data.coins = Math.Max(0, Math.Min(_data.coins, MostCoins));
            FreeSet = pieces.Set(_data.freeSet);
            if (Started) Give(FreeSet);
        }

        /// <summary>Raised after every change, once it is saved.</summary>
        public event Action Changed;

        /// <summary>What went wrong when the file was loaded.</summary>
        public FileTrouble Trouble => _file?.Trouble ?? FileTrouble.None;
        public int Coins => _data.coins;
        public int RacesFinished => _data.racesFinished;
        /// <summary>All coins ever earned, spent or not.</summary>
        public long CoinsEver => _data.coinsEver;
        /// <summary>The set that was free; null until one is chosen.</summary>
        public PieceSet FreeSet { get; private set; }
        public bool Started => FreeSet != null;

        public bool Owns(Piece piece) => piece != null && _data.owned.Contains(piece.Id);

        /// <summary>Gives the free set, once.</summary>
        public void Start(string set)
        {
            if (Started) throw new InvalidOperationException("The free set is already chosen.");
            FreeSet = _pieces.Set(set) ?? throw new ArgumentException($"No set {set}.", nameof(set));
            _data.freeSet = FreeSet.Id;
            Give(FreeSet);
            Keep();
        }

        /// <summary>The coins of one finished race.</summary>
        public void EarnRace(int coins)
        {
            if (coins < 0) throw new ArgumentOutOfRangeException(nameof(coins));
            _data.racesFinished++;
            Add(coins);
            Keep();
        }

        /// <summary>Pays what a track's medals haven't paid yet, and says how much that was.</summary>
        public int PayMedals(string trackId, Medal medal)
        {
            var paid = _data.medals.FirstOrDefault(entry => entry.track == trackId);
            var coins = Equipment.Coins.ForMedals(paid == null ? Medal.None : (Medal)paid.medal, medal);
            if (coins == 0) return 0;
            if (paid == null) _data.medals.Add(paid = new Paid { track = trackId });
            paid.medal = Math.Min((int)medal, (int)Medal.Gold);
            Add(coins);
            Keep();
            return coins;
        }

        /// <summary>False, and nothing is paid, if it is owned already or too dear.</summary>
        public bool TryBuy(Piece piece)
        {
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            if (!Started || Owns(piece) || piece.Price > Coins) return false;
            _data.coins -= piece.Price;
            _data.owned.Add(piece.Id);
            Keep();
            return true;
        }

        void Add(int coins)
        {
            _data.coins = (int)Math.Min((long)_data.coins + coins, MostCoins);
            _data.coinsEver += coins;
        }

        void Give(PieceSet set)
        {
            foreach (var piece in set.Pieces)
                if (!Owns(piece)) _data.owned.Add(piece.Id);
        }

        void Keep()
        {
            _file?.Save(_data);
            Changed?.Invoke();
        }
    }
}
