using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Simulation;

namespace GlideZero.Game.Equipment
{
    public enum Slot
    {
        Top,
        Legs,
        Shoes,
    }

    public enum Stat
    {
        Speed,
        Acceleration,
        Cornering,
        Balance,
    }

    /// <summary>One piece of clothing: what it looks like, what it does and what it costs.</summary>
    public sealed class Piece
    {
        internal Piece(PieceSet set, Slot slot, string kind, int points, int price)
        {
            Set = set;
            Slot = slot;
            Id = $"{set.Id}-{slot.ToString().ToLowerInvariant()}";
            Name = $"{set.Name} {kind}";
            Points = points;
            Price = price;
        }

        /// <summary>What files know it by; it never changes.</summary>
        public string Id { get; }
        public string Name { get; }
        public PieceSet Set { get; }
        public Slot Slot { get; }
        public Stat Stat => Set.Stat;
        /// <summary>How much of its stat it gives; PieceCatalog.FullStat is all of it.</summary>
        public int Points { get; }
        /// <summary>In coins.</summary>
        public int Price { get; }

        public override string ToString() => Id;
    }

    /// <summary>A top, trousers and shoes that were made together and improve the same stat.</summary>
    public sealed class PieceSet
    {
        internal PieceSet(string name, Stat stat, string outfit, string top, int points, int topPrice, int price)
        {
            Id = name.ToLowerInvariant();
            Name = name;
            Stat = stat;
            Outfit = outfit;
            Pieces = Array.AsReadOnly(new[]
            {
                new Piece(this, Slot.Top, top, points, topPrice),
                new Piece(this, Slot.Legs, "trousers", points, price),
                new Piece(this, Slot.Shoes, "shoes", points, price),
            });
        }

        public string Id { get; }
        public string Name { get; }
        public Stat Stat { get; }
        /// <summary>The rider in the art whose clothes they are.</summary>
        public string Outfit { get; }
        /// <summary>One for each slot, in the order of Slot.</summary>
        public IReadOnlyList<Piece> Pieces { get; }
    }

    /// <summary>
    /// Every piece of clothing there is. The menus, the rivals and the prices all read it, so a
    /// new set is one line here and its outfit in the art.
    /// </summary>
    public sealed class PieceCatalog
    {
        /// <summary>The points that fill a stat. The first sets give 15, which leaves room for stronger ones.</summary>
        public const int FullStat = 45;
        const int FirstPoints = 5;
        const int TopPrice = 400;
        const int OtherPrice = 300;

        public static PieceCatalog Default { get; } = new PieceCatalog(
            First("Slipstream", Stat.Speed, "outfit-street-blue", "jacket"),
            First("Kickstart", Stat.Acceleration, "outfit-street-orange", "jacket"),
            First("Switchback", Stat.Cornering, "outfit-street-green", "vest"),
            First("Counterweight", Stat.Balance, "outfit-street-white", "coat"));

        PieceCatalog(params PieceSet[] sets)
        {
            Sets = Array.AsReadOnly(sets);
            All = Array.AsReadOnly(sets.SelectMany(set => set.Pieces).ToArray());
        }

        static PieceSet First(string name, Stat stat, string outfit, string top) =>
            new PieceSet(name, stat, outfit, top, FirstPoints, TopPrice, OtherPrice);

        public IReadOnlyList<PieceSet> Sets { get; }
        public IReadOnlyList<Piece> All { get; }

        /// <summary>Null for one that is not known.</summary>
        public Piece Find(string id) => All.FirstOrDefault(piece => piece.Id == id);

        /// <summary>Null for one that is not known.</summary>
        public PieceSet Set(string id) => Sets.FirstOrDefault(set => set.Id == id);

        public RiderStats StatsOf(IEnumerable<Piece> worn)
        {
            var points = new int[4];
            foreach (var piece in worn) points[(int)piece.Stat] += piece.Points;
            float Of(Stat stat) => Math.Min(1f, points[(int)stat] / (float)FullStat);
            return new RiderStats
            {
                TopSpeed = Of(Stat.Speed),
                Acceleration = Of(Stat.Acceleration),
                Cornering = Of(Stat.Cornering),
                Balance = Of(Stat.Balance),
            };
        }
    }
}
