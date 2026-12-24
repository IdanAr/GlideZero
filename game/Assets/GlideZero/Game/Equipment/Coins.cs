using System;
using GlideZero.Simulation;

namespace GlideZero.Game.Equipment
{
    /// <summary>What races and medals pay. EconomyTests plays whole player lives with these numbers.</summary>
    public static class Coins
    {
        static readonly int[] Places = { 100, 80, 65, 50, 40, 30 };
        static readonly double[] Levels = { 1.0, 1.25, 1.5 };
        static readonly int[] Medals = { 0, 50, 100, 200 };

        /// <param name="place">1 for the winner.</param>
        public static int ForPlace(int place, BotDifficulty level)
        {
            if (place < 1 || place > Places.Length) throw new ArgumentOutOfRangeException(nameof(place));
            return (int)Math.Floor(Places[place - 1] * Levels[(int)level] / 5.0 + 0.5) * 5;
        }

        /// <summary>How many times more than Easy a level pays.</summary>
        public static double LevelPays(BotDifficulty level) => Levels[(int)level];

        /// <summary>What a better medal adds: its own coins and those of every one passed on the way.</summary>
        public static int ForMedals(Medal before, Medal now)
        {
            var coins = 0;
            for (var medal = (int)before + 1; medal <= (int)now; medal++) coins += Medals[medal];
            return coins;
        }
    }
}
