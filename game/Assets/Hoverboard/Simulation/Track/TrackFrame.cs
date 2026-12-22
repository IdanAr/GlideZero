using System.Numerics;

namespace Hoverboard.Simulation
{
    /// <summary>The local coordinate frame of a track centreline at one distance along it.</summary>
    public readonly struct TrackFrame
    {
        public Vector3 Position { get; }
        public Vector3 Forward { get; }
        public Vector3 Right { get; }
        public Vector3 Up { get; }

        /// <summary>Inverse turn radius; positive when the track turns right.</summary>
        public float Curvature { get; }

        public float HalfWidth { get; }

        public TrackFrame(Vector3 position, Vector3 forward, Vector3 right, Vector3 up,
            float curvature, float halfWidth)
        {
            Position = position;
            Forward = forward;
            Right = right;
            Up = up;
            Curvature = curvature;
            HalfWidth = halfWidth;
        }
    }
}
