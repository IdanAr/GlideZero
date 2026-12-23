namespace Hoverboard.Simulation
{
    /// <summary>One computer rider: called once per tick, it reads the race and never changes it.</summary>
    public interface IBrain
    {
        RiderInput Think(RaceSimulation sim);
    }
}
