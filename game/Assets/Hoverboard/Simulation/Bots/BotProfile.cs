using System;

namespace Hoverboard.Simulation
{
    /// <summary>How a computer rider of one difficulty rides.</summary>
    public readonly struct BotProfile
    {
        /// <summary>
        /// The fraction of the rider's top speed the bot cruises at when no corner is too fast.
        /// It isn't sent as the throttle input, which only scales acceleration: the brain gives
        /// full throttle below Throttle × MaxSpeed and coasts at or above it. That cap is raised
        /// by BoostSpeedMultiplier while boosting and lowered by WobbleSpeedFactor while
        /// wobbling, so boosts still help. 1 rides at the motor's own top speed.
        /// </summary>
        public readonly float Throttle;
        /// <summary>Metres the racing line wanders either way.</summary>
        public readonly float LineNoise;
        /// <summary>Seconds between re-evaluations of throttle, brake and the line.</summary>
        public readonly float DecisionInterval;
        /// <summary>The fraction of the grip limit the rider dares to corner at.</summary>
        public readonly float CornerSafety;
        /// <summary>The chance of picking a trick one step too long.</summary>
        public readonly float TrickErrorChance;
        /// <summary>The chance of ever using an item picked up.</summary>
        public readonly float ItemUseChance;
        /// <summary>The longest wait, in seconds, before using an item.</summary>
        public readonly float ItemMaxDelay;
        /// <summary>The chance, drawn each lap, of taking the shortcut on that lap.</summary>
        public readonly float ShortcutChance;

        public BotProfile(float throttle, float lineNoise, float decisionInterval, float cornerSafety,
            float trickErrorChance, float itemUseChance, float itemMaxDelay, float shortcutChance)
        {
            Throttle = throttle;
            LineNoise = lineNoise;
            DecisionInterval = decisionInterval;
            CornerSafety = cornerSafety;
            TrickErrorChance = trickErrorChance;
            ItemUseChance = itemUseChance;
            ItemMaxDelay = itemMaxDelay;
            ShortcutChance = shortcutChance;
        }

        public static BotProfile For(BotDifficulty d)
        {
            switch (d)
            {
                // Alone on either track, these ride at the reference driver's time × about
                // 1.08, 1.03 and 0.98: Hard a little faster than a gold-medal run (BotLevelTests).
                case BotDifficulty.Easy: return new BotProfile(0.90f, 2.0f, 0.30f, 0.85f, 0.30f, 0.5f, 3.0f, 0.4f);
                case BotDifficulty.Normal: return new BotProfile(0.95f, 1.5f, 0.20f, 0.95f, 0.10f, 0.8f, 1.5f, 0.7f);
                case BotDifficulty.Hard: return new BotProfile(1.0f, 0.6f, 0.10f, 1.0f, 0.03f, 1.0f, 0.5f, 1.0f);
                default: throw new ArgumentOutOfRangeException(nameof(d));
            }
        }
    }
}
