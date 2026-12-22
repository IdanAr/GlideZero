namespace Hoverboard.Simulation
{
    public enum TrickKind
    {
        Grab,
        Spin,
        Flip,
    }

    /// <summary>A trick: how long its small and big versions take to perform.</summary>
    public sealed class TrickDefinition
    {
        public string Id { get; }
        public string Name { get; }
        public TrickKind Kind { get; }
        public float SmallSeconds { get; }
        public float BigSeconds { get; }

        public TrickDefinition(string id, string name, TrickKind kind, float smallSeconds,
            float bigSeconds)
        {
            Id = id;
            Name = name;
            Kind = kind;
            SmallSeconds = smallSeconds;
            BigSeconds = bigSeconds;
        }
    }
}
