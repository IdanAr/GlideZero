namespace Hoverboard.Simulation
{
    /// <summary>Solo is one player against bots with items; Time Attack is one rider alone, without them.</summary>
    public enum RaceMode
    {
        Solo,
        TimeAttack,
    }

    public enum RacePhase
    {
        Countdown,
        Racing,
        Finished,
    }

    public enum BotDifficulty
    {
        Easy,
        Normal,
        Hard,
    }
}
