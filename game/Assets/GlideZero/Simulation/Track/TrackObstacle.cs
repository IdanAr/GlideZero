using System;

namespace GlideZero.Simulation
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
        /// <summary>A beam of light that comes on and goes off, and throws a rider off balance.</summary>
        Laser,
        /// <summary>A block that goes from side to side.</summary>
        SlidingBarrier,
    }

    /// <summary>
    /// Something on the main path's road. Barrels and tyre stacks are round, with HalfWidth as
    /// their radius; a block is a box along the road; puddles and ice are flat ovals.
    /// Lasers and sliding barriers follow the race clock: where they are and whether they are on
    /// is worked out from it, so the rules, the rivals and the picture always agree.
    /// </summary>
    public readonly struct TrackObstacle
    {
        public ObstacleKind Kind { get; }
        public float S { get; }
        public float Lateral { get; }
        public float HalfLength { get; }
        public float HalfWidth { get; }
        public float Height { get; }

        /// <summary>Seconds for one round of a timed obstacle, and how far into it the race begins.</summary>
        public float Period { get; }
        public float Phase { get; }
        /// <summary>Seconds of each round that a laser is on.</summary>
        public float OnSeconds { get; }
        /// <summary>How far a sliding barrier goes to each side of its middle.</summary>
        public float Travel { get; }

        /// <summary>Ridden over, not into.</summary>
        public bool IsFlat => Kind == ObstacleKind.Puddle || Kind == ObstacleKind.Ice;

        /// <summary>m; over a rider's head, so a gate is seen past the riders in front.</summary>
        const float BeamHeight = 2.6f;

        /// <summary>Follows the race clock.</summary>
        public bool IsTimed => Period > 0f;

        public TrackObstacle(ObstacleKind kind, float s, float lateral, float halfLength, float halfWidth,
            float height) : this(kind, s, lateral, halfLength, halfWidth, height, 0f, 0f, 0f, 0f) { }

        TrackObstacle(ObstacleKind kind, float s, float lateral, float halfLength, float halfWidth, float height,
            float period, float phase, float onSeconds, float travel)
        {
            Kind = kind;
            S = s;
            Lateral = lateral;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            Height = height;
            Period = period;
            Phase = phase;
            OnSeconds = onSeconds;
            Travel = travel;
        }

        /// <summary>A beam across the road between two laterals, on for the first seconds of each period.</summary>
        public static TrackObstacle LaserBeam(float s, float from, float to, float period, float on, float phase) =>
            new TrackObstacle(ObstacleKind.Laser, s, (from + to) / 2f, 0.2f, (to - from) / 2f, BeamHeight,
                period, phase, on, 0f);

        /// <summary>A barrier that goes as far as travel to each side of a lateral, and back, in each period.</summary>
        public static TrackObstacle Slider(float s, float lateral, float travel, float period, float phase) =>
            new TrackObstacle(ObstacleKind.SlidingBarrier, s, lateral, 0.8f, 2f, 1.6f, period, phase, 0f, travel);

        /// <summary>Whether it is there to be hit: always, but for a laser that is off.</summary>
        public bool IsOn(float raceSeconds) => Kind != ObstacleKind.Laser || Round(raceSeconds) < OnSeconds;

        /// <summary>0 while it is on.</summary>
        public float SecondsUntilOn(float raceSeconds) => IsOn(raceSeconds) ? 0f : Period - Round(raceSeconds);

        /// <summary>The same obstacle, standing where it is at that time.</summary>
        public TrackObstacle At(float raceSeconds) => Travel == 0f
            ? this
            : new TrackObstacle(Kind, S, Lateral + Travel * MathF.Sin(Turn(raceSeconds)), HalfLength, HalfWidth, Height);

        /// <summary>m/s to the right that a sliding barrier is moving at.</summary>
        public float SidewaysSpeed(float raceSeconds) => Travel == 0f
            ? 0f
            : Travel * MathF.Cos(Turn(raceSeconds)) * 2f * MathF.PI / Period;

        float Round(float raceSeconds) => (raceSeconds + Phase) % Period;

        float Turn(float raceSeconds) => 2f * MathF.PI * (raceSeconds + Phase) / Period;
    }
}
