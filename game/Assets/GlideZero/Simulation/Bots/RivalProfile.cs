using System;

namespace GlideZero.Simulation
{
    /// <summary>How the street rival of one difficulty rides. It never gets speed the player hasn't.</summary>
    public readonly struct RivalProfile
    {
        /// <summary>Seconds between its looks at the road: how late it brakes, dodges and lets go of a drift.</summary>
        public readonly float ReactionSeconds;
        /// <summary>Metres its line wanders either way.</summary>
        public readonly float LineNoise;
        /// <summary>The share of what the board can turn that it dares to use.</summary>
        public readonly float CornerShare;
        /// <summary>The chance of drifting round a bend worth it.</summary>
        public readonly float DriftChance;
        /// <summary>The chance of shoving a rider who is next to a wall or an obstacle.</summary>
        public readonly float ShoveChance;
        /// <summary>The chance of taking a shortcut it comes to.</summary>
        public readonly float ShortcutChance;

        public RivalProfile(float reactionSeconds, float lineNoise, float cornerShare, float driftChance,
            float shoveChance, float shortcutChance)
        {
            ReactionSeconds = reactionSeconds;
            LineNoise = lineNoise;
            CornerShare = cornerShare;
            DriftChance = driftChance;
            ShoveChance = shoveChance;
            ShortcutChance = shortcutChance;
        }

        public static RivalProfile For(BotDifficulty d)
        {
            switch (d)
            {
                case BotDifficulty.Easy: return new RivalProfile(0.30f, 1.2f, 0.80f, 0.4f, 0.1f, 0.1f);
                case BotDifficulty.Normal: return new RivalProfile(0.18f, 0.6f, 0.92f, 0.8f, 0.5f, 0.5f);
                case BotDifficulty.Hard: return new RivalProfile(0.08f, 0.2f, 1.0f, 1.0f, 0.9f, 0.9f);
                default: throw new ArgumentOutOfRangeException(nameof(d));
            }
        }
    }
}
