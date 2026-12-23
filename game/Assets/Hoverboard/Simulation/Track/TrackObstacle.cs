namespace Hoverboard.Simulation
{
    public enum ObstacleKind
    {
        /// <summary>Tips over, and is out of the way until it stands up again.</summary>
        Barrel,
        /// <summary>Throws the rider back.</summary>
        TyreStack,
        /// <summary>Hard as a wall on all four sides.</summary>
        ConcreteBlock,
        /// <summary>Ground a board slides on.</summary>
        Puddle,
        Ice,
    }

    /// <summary>
    /// Something on the main path's road. Barrels and tyre stacks are round, with HalfWidth as
    /// their radius; a block is a box along the road; puddles and ice are flat ovals.
    /// </summary>
    public readonly struct TrackObstacle
    {
        public ObstacleKind Kind { get; }
        public float S { get; }
        public float Lateral { get; }
        public float HalfLength { get; }
        public float HalfWidth { get; }
        public float Height { get; }

        /// <summary>Ridden over, not into.</summary>
        public bool IsFlat => Kind == ObstacleKind.Puddle || Kind == ObstacleKind.Ice;

        public TrackObstacle(ObstacleKind kind, float s, float lateral, float halfLength, float halfWidth,
            float height)
        {
            Kind = kind;
            S = s;
            Lateral = lateral;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            Height = height;
        }
    }
}
