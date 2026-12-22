namespace Hoverboard.Game.UI
{
    /// <summary>The names of the controls the screens show: the key, then the gamepad button.</summary>
    public static class ControlNames
    {
        /// <summary>Trick slots 1 to 4: A/S/D/F, and the gamepad's South, East, West and North.</summary>
        public static readonly string[] Tricks = { "A / Pad A", "S / Pad B", "D / Pad X", "F / Pad Y" };

        public const string Boost = "R / RB";
        public const string Item = "Space / LB";
    }
}
