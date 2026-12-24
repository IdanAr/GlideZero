using System;
using System.Linq;
using GlideZero.Simulation;

namespace GlideZero.Game.Equipment
{
    /// <summary>
    /// What races and medals pay. EconomyTests plays whole player lives with these numbers and
    /// says what they must keep: last place pays the same against everybody, so that nobody is
    /// paid for losing to rivals who are too good, and third place against harder rivals pays
    /// at least what winning against easier ones does, so that nobody is paid for staying behind.
    /// </summary>
    public static class Coins
    {
        /// <summary>For each level, first place to last.</summary>
        static readonly int[][] Places =
        {
            new[] { 75, 70, 65, 60, 55, 50 },
            new[] { 100, 90, 80, 70, 60, 50 },
            new[] { 130, 115, 100, 80, 65, 50 },
        };
        static readonly int[] Medals = { 0, 50, 100, 200 };

        /// <summary>For a finished race against rivals, wherever and however it ended.</summary>
        public static int Least => Places.Min(level => level.Min());
        public static int Most => Places.Max(level => level.Max());

        /// <param name="place">1 for the winner.</param>
        public static int ForPlace(int place, BotDifficulty level)
        {
            var pays = Places[(int)level];
            if (place < 1 || place > pays.Length) throw new ArgumentOutOfRangeException(nameof(place));
            return pays[place - 1];
        }

        /// <summary>What a better medal adds: its own coins and those of every one passed on the way.</summary>
        public static int ForMedals(Medal before, Medal now)
        {
            var coins = 0;
            // A file can say what no medal is.
            for (var medal = Math.Max((int)before, 0) + 1; medal <= Math.Min((int)now, Medals.Length - 1); medal++) coins += Medals[medal];
            return coins;
        }
    }
}
