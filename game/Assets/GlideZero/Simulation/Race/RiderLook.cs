using System;

namespace GlideZero.Simulation
{
    /// <summary>One piece of clothing: whose it is, and in which of their colours, 0 for the first ones.</summary>
    public readonly struct Worn : IEquatable<Worn>
    {
        public Worn(int outfit, int colours)
        {
            Outfit = outfit;
            Colours = colours;
        }

        public int Outfit { get; }
        public int Colours { get; }

        public bool Equals(Worn other) => Outfit == other.Outfit && Colours == other.Colours;
        public override bool Equals(object other) => other is Worn worn && Equals(worn);
        public override int GetHashCode() => Outfit * 397 ^ Colours;
        public override string ToString() => $"{Outfit}/{Colours}";
        public static bool operator ==(Worn a, Worn b) => a.Equals(b);
        public static bool operator !=(Worn a, Worn b) => !a.Equals(b);
    }

    /// <summary>What a rider looks like: a head, and the clothes. A race never asks for it.</summary>
    public readonly struct RiderLook : IEquatable<RiderLook>
    {
        public RiderLook(int head, Worn top, Worn legs, Worn shoes)
        {
            Head = head;
            Top = top;
            Legs = legs;
            Shoes = shoes;
        }

        public int Head { get; }
        public Worn Top { get; }
        public Worn Legs { get; }
        public Worn Shoes { get; }

        /// <summary>One rider as they were made, all in the same set of colours.</summary>
        public static RiderLook Whole(int outfit, int colours = 0)
        {
            var worn = new Worn(outfit, colours);
            return new RiderLook(outfit, worn, worn, worn);
        }

        public bool Equals(RiderLook other) =>
            Head == other.Head && Top == other.Top && Legs == other.Legs && Shoes == other.Shoes;

        public override bool Equals(object other) => other is RiderLook look && Equals(look);

        public override int GetHashCode() =>
            ((Head * 397 ^ Top.GetHashCode()) * 397 ^ Legs.GetHashCode()) * 397 ^ Shoes.GetHashCode();

        public override string ToString() => $"head {Head}, top {Top}, legs {Legs}, shoes {Shoes}";
        public static bool operator ==(RiderLook a, RiderLook b) => a.Equals(b);
        public static bool operator !=(RiderLook a, RiderLook b) => !a.Equals(b);
    }
}
