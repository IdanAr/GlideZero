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

        /// <summary>The chance of steering for a perk box it comes to.</summary>
        public readonly float BoxChance;
        /// <summary>The chance of using a perk at a good moment. Else it holds it a while and just uses it.</summary>
        public readonly float PerkChance;
        /// <summary>Seconds before it uses a new perk.</summary>
        public readonly float PerkDelay;
        /// <summary>The chance of going round a slick in its way.</summary>
        public readonly float SlickSight;

        public RivalProfile(float reactionSeconds, float lineNoise, float cornerShare, float driftChance,
            float shoveChance, float shortcutChance, float boxChance = 0f, float perkChance = 0f, float perkDelay = 0f,
            float slickSight = 0f)
        {
            ReactionSeconds = reactionSeconds;
            LineNoise = lineNoise;
            CornerShare = cornerShare;
            DriftChance = driftChance;
            ShoveChance = shoveChance;
            ShortcutChance = shortcutChance;
            BoxChance = boxChance;
            PerkChance = perkChance;
            PerkDelay = perkDelay;
            SlickSight = slickSight;
        }

        public static RivalProfile For(BotDifficulty d)
        {
            switch (d)
            {
                case BotDifficulty.Easy: return new RivalProfile(0.30f, 1.2f, 0.80f, 0.4f, 0.1f, 0.1f, 0.4f, 0.4f, 2f, 0.5f);
                case BotDifficulty.Normal: return new RivalProfile(0.18f, 0.6f, 0.92f, 0.8f, 0.5f, 0.5f, 0.7f, 0.7f, 1f, 0.8f);
                case BotDifficulty.Hard: return new RivalProfile(0.08f, 0.2f, 1.0f, 1.0f, 0.9f, 0.9f, 0.9f, 0.95f, 0.4f, 0.95f);
                default: throw new ArgumentOutOfRangeException(nameof(d));
            }
        }
    }
}
