namespace Hoverboard.Simulation
{
    public enum Medal
    {
        None,
        Bronze,
        Silver,
        Gold,
    }

    public static class MedalRules
    {
        /// <summary>medalSeconds holds the gold, silver and bronze times; matching a time earns it.</summary>
        public static Medal Evaluate(float seconds, float[] medalSeconds)
        {
            if (seconds <= medalSeconds[0]) return Medal.Gold;
            if (seconds <= medalSeconds[1]) return Medal.Silver;
            return seconds <= medalSeconds[2] ? Medal.Bronze : Medal.None;
        }
    }
}
