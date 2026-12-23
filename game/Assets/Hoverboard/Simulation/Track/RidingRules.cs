namespace Hoverboard.Simulation
{
    /// <summary>How the boards ride on a track.</summary>
    public enum RidingRules
    {
        /// <summary>The board goes where it points, and hits only slow it.</summary>
        Classic,
        /// <summary>Boards slide and drift, hits throw riders, and riders are twice as big.</summary>
        Street,
    }
}
