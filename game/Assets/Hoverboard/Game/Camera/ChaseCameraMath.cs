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

    /// <summary>How the camera opens up while its rider boosts, in degrees, metres and seconds.</summary>
    public readonly struct BoostLook
    {
        /// <summary>Degrees added to the field of view at full boost.</summary>
        public float WidenDeg { get; }
        /// <summary>Metres the camera drops back, and rises, at full boost.</summary>
        public float PullBack { get; }
        public float Rise { get; }
        /// <summary>Seconds to ease all the way in when a boost starts, and out when it ends.</summary>
        public float InSeconds { get; }
        public float OutSeconds { get; }

        public BoostLook(float widenDeg, float pullBack, float rise, float inSeconds, float outSeconds)
        {
            WidenDeg = widenDeg;
            PullBack = pullBack;
            Rise = rise;
            InSeconds = inSeconds;
            OutSeconds = outSeconds;
        }

        public static BoostLook Default => new BoostLook(12f, 3f, 1f, 0.15f, 0.4f);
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

        /// <summary>
        /// Moves the boost blend, 0 to 1, toward 1 while boosting and toward 0 after, at a
        /// steady rate that takes InSeconds all the way in and OutSeconds all the way out.
        /// </summary>
        public static float BoostBlend(float blend, bool boosting, float dt, in BoostLook b)
        {
            if (dt <= 0f) return Mathf.Clamp01(blend);
            var step = boosting
                ? (b.InSeconds > 0f ? dt / b.InSeconds : 1f)
                : -(b.OutSeconds > 0f ? dt / b.OutSeconds : 1f);
            return Mathf.Clamp01(blend + step);
        }

        /// <summary>The blend eased at both ends, so the camera starts and settles gently.</summary>
        public static float Ease(float blend)
        {
            var x = Mathf.Clamp01(blend);
            return x * x * (3f - 2f * x);
        }

        /// <summary>The settings with the boost's wider view and pulled-back camera, by the blend.</summary>
        public static ChaseSettings WithBoost(in ChaseSettings s, float blend, in BoostLook b)
        {
            var e = Ease(blend);
            return new ChaseSettings(s.Back + b.PullBack * e, s.Up + b.Rise * e, s.LookAhead,
                s.FovDeg + b.WidenDeg * e, s.HeadingLerpPer60Hz);
        }

        /// <summary>The yaw, in degrees, of a direction.</summary>
        public static float HeadingOf(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }
}
