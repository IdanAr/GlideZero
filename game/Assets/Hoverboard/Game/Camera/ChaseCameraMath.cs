using UnityEngine;

namespace Hoverboard.Game.Cameras
{
    /// <summary>Where the high chase camera sits, in metres and degrees.</summary>
    public readonly struct ChaseSettings
    {
        public float Back { get; }
        public float Up { get; }
        public float LookAhead { get; }
        /// <summary>Vertical field of view.</summary>
        public float FovDeg { get; }
        /// <summary>The share of the way to the track's heading the camera turns in 1/60 s.</summary>
        public float HeadingLerpPer60Hz { get; }

        public ChaseSettings(float back, float up, float lookAhead, float fovDeg, float headingLerpPer60Hz)
        {
            Back = back;
            Up = up;
            LookAhead = lookAhead;
            FovDeg = fovDeg;
            HeadingLerpPer60Hz = headingLerpPer60Hz;
        }

        public static ChaseSettings Default => new ChaseSettings(17f, 15f, 9f, 60f, 0.06f);
    }

    /// <summary>The chase camera's pose, apart from any scene object so that it tests in edit mode.</summary>
    public static class ChaseCameraMath
    {
        /// <summary>
        /// Turns headingDeg (a yaw, 0 along +Z) toward the track's forward, then places the
        /// camera behind and above the rider along it, looking a little ahead of them.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) Compute(Vector3 riderPos, Vector3 trackForward,
            ref float headingDeg, float dt, in ChaseSettings s)
        {
            if (dt > 0f && (trackForward.x != 0f || trackForward.z != 0f))
            {
                var targetDeg = Mathf.Atan2(trackForward.x, trackForward.z) * Mathf.Rad2Deg;
                var alpha = 1f - Mathf.Pow(1f - s.HeadingLerpPer60Hz, dt * 60f);
                headingDeg = Mathf.Repeat(headingDeg + Mathf.DeltaAngle(headingDeg, targetDeg) * alpha + 180f, 360f)
                    - 180f;
            }

            var rad = headingDeg * Mathf.Deg2Rad;
            var heading = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            var position = riderPos - heading * s.Back + Vector3.up * s.Up;
            var lookAt = riderPos + heading * s.LookAhead;
            return (position, Quaternion.LookRotation(lookAt - position, Vector3.up));
        }

        /// <summary>The yaw, in degrees, of a direction.</summary>
        public static float HeadingOf(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }
}
