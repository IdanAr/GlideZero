using System.Collections.Generic;
using GlideZero.Simulation;

namespace GlideZero.Game.Race
{
    /// <summary>What the player's rivals wear on a street track.</summary>
    public static class StreetLooks
    {
        /// <summary>The sets of colours each outfit comes in.</summary>
        public const int ColoursEach = 2;
        const int MostOfOneHead = 2;
        /// <summary>Keeps these draws apart from the race's own, which start from the same seed.</summary>
        const uint Clothes = 0x434C4F54u;

        /// <summary>
        /// Any head in any clothes. No two of them, nor the player, share a top in the same
        /// colours, so that all can be told apart from behind, and no head is there three times.
        /// </summary>
        /// <param name="outfits">How many there are; each is also a head.</param>
        public static RiderLook[] Rivals(RiderLook player, int outfits, uint seed, int count)
        {
            var random = new SimRandom(unchecked((seed ^ Clothes) * 2654435761u));
            var tops = new List<Worn>();
            var heads = new List<int>();
            for (var outfit = 0; outfit < outfits; outfit++)
            {
                for (var colours = 0; colours < ColoursEach; colours++) tops.Add(new Worn(outfit, colours));
                for (var i = 0; i < MostOfOneHead; i++) heads.Add(outfit);
            }
            tops.Remove(player.Top);
            heads.Remove(player.Head);

            Worn Any(ref SimRandom from) => new Worn(from.Range(0, outfits), from.Range(0, ColoursEach));
            var rivals = new RiderLook[count];
            for (var i = 0; i < count; i++)
                rivals[i] = new RiderLook(Take(heads, ref random), Take(tops, ref random), Any(ref random), Any(ref random));
            return rivals;
        }

        static T Take<T>(List<T> from, ref SimRandom random)
        {
            var at = random.Range(0, from.Count);
            var taken = from[at];
            from.RemoveAt(at);
            return taken;
        }
    }
}
