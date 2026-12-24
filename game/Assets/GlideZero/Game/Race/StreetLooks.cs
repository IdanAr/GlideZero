using System.Collections.Generic;

namespace GlideZero.Game.Race
{
    /// <summary>Who rides against the player on a street track, and in which of their colours.</summary>
    public static class StreetLooks
    {
        public const int Characters = 4;
        public const int ColoursEach = 2;

        /// <summary>
        /// The other characters in their own colours, then in their second ones, then the
        /// player's character in the colours not worn, and round again. Never the player's look.
        /// </summary>
        public static (int outfit, int colours)[] Rivals(int outfit, int colours, int characters, int count)
        {
            var looks = new List<(int, int)>();
            for (var c = 0; c < ColoursEach; c++)
                for (var next = 1; next < characters; next++)
                    looks.Add(((outfit + next) % characters, c));
            looks.Add((outfit, 1 - colours));

            var rivals = new (int, int)[count];
            for (var i = 0; i < count; i++) rivals[i] = looks[i % looks.Count];
            return rivals;
        }
    }
}
