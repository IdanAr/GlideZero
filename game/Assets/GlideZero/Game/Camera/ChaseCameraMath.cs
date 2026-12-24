using UnityEngine;

namespace GlideZero.Game.Cameras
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
        /// <summary>Degrees added to a 60° field of view at full boost.</summary>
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
        /// <summary>The view of cameras B and C, which the boost look, the streaks and the rain are made for.</summary>
        const float UsualFovDeg = 60f;

        /// <summary>
        /// Turns headingDeg (a yaw, 0 along +Z) toward the track's forward, then places the
        /// camera behind and above the rider along it, looking a little ahead of them.
        /// </summary>
        /// <param name="lookBack">Placed the same distance in front of the rider instead, looking back past them.</param>
        public static (Vector3 position, Quaternion rotation) Compute(Vector3 riderPos, Vector3 trackForward,
            ref float headingDeg, float dt, in ChaseSettings s, bool lookBack = false)
        {
            FollowHeading(ref headingDeg, trackForward, dt, s.HeadingLerpPer60Hz);
            return Behind(riderPos, lookBack ? headingDeg + 180f : headingDeg, in s);
        }

        /// <summary>Turns headingDeg toward the track's forward by the share that takes in dt.</summary>
        public static void FollowHeading(ref float headingDeg, Vector3 trackForward, float dt, float lerpPer60Hz)
        {
            if (dt <= 0f || (trackForward.x == 0f && trackForward.z == 0f)) return;
            var targetDeg = Mathf.Atan2(trackForward.x, trackForward.z) * Mathf.Rad2Deg;
            var alpha = Share(lerpPer60Hz, dt);
            headingDeg = Mathf.Repeat(headingDeg + Mathf.DeltaAngle(headingDeg, targetDeg) * alpha + 180f, 360f)
                - 180f;
        }

        /// <summary>
        /// The quarter view: a camera at a fixed world yaw, Back behind and Up above a point
        /// that follows the rider smoothly, looking at it. The yaw never changes, however the
        /// rider turns, so the screen keeps one orientation for the whole race.
        /// </summary>
        public static (Vector3 position, Quaternion rotation) QuarterView(Vector3 riderPos, ref Vector3 follow,
            float yawDeg, float dt, in ChaseSettings s, float followLerpPer60Hz)
        {
            if (dt > 0f) follow = Vector3.Lerp(follow, riderPos, Share(followLerpPer60Hz, dt));
            return Behind(follow, yawDeg, in s);
        }

        /// <summary>The camera s.Back behind and s.Up above the point along yawDeg, looking s.LookAhead past it.</summary>
        static (Vector3 position, Quaternion rotation) Behind(Vector3 point, float yawDeg, in ChaseSettings s)
        {
            var rad = yawDeg * Mathf.Deg2Rad;
            var heading = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            var position = point - heading * s.Back + Vector3.up * s.Up;
            var lookAt = point + heading * s.LookAhead;
            return (position, Quaternion.LookRotation(lookAt - position, Vector3.up));
        }

        /// <summary>The share of the way a lerp of perSixtieth every 1/60 s goes in dt, whatever the frame rate.</summary>
        static float Share(float perSixtieth, float dt) => 1f - Mathf.Pow(1f - Mathf.Clamp01(perSixtieth), dt * 60f);

        /// <summary>
        /// How far behind the point the camera looks at, along the ground, the bottom edge of the
        /// screen reaches: the road visible behind the rider. Flat ground at the point's height.
        /// </summary>
        public static float GroundVisibleBehind(in ChaseSettings s)
        {
            var pitch = Mathf.Atan2(s.Up, s.Back + s.LookAhead) * Mathf.Rad2Deg;
            var bottom = pitch + s.FovDeg / 2f;
            // Past straight down, the bottom edge sees the ground behind the camera itself.
            return bottom >= 90f
                ? s.Back + s.Up * Mathf.Tan((bottom - 90f) * Mathf.Deg2Rad)
                : s.Back - s.Up / Mathf.Tan(bottom * Mathf.Deg2Rad);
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

        /// <summary>
        /// The settings with the boost's wider view and pulled-back camera, by the blend. A narrow
        /// view widens by as large a share of itself, or a boost would throw the camera far out.
        /// </summary>
        public static ChaseSettings WithBoost(in ChaseSettings s, float blend, in BoostLook b)
        {
            var e = Ease(blend);
            return new ChaseSettings(s.Back + b.PullBack * e, s.Up + b.Rise * e, s.LookAhead,
                s.FovDeg + b.WidenDeg * e * s.FovDeg / UsualFovDeg, s.HeadingLerpPer60Hz);
        }

        /// <summary>How many times further off a camera with this view sees a thing as big as a 60° one does.</summary>
        public static float Reach(float fovDeg) =>
            Mathf.Tan(UsualFovDeg / 2f * Mathf.Deg2Rad) / Mathf.Tan(fovDeg / 2f * Mathf.Deg2Rad);

        /// <summary>
        /// Where a 60° camera would see as much of what the camera looks at, distance metres off:
        /// for what falls or flies between the camera and the road.
        /// </summary>
        public static Vector3 NearEye(Vector3 position, Quaternion rotation, float distance, float fovDeg) =>
            position + rotation * Vector3.forward * (distance * Mathf.Max(0f, 1f - 1f / Reach(fovDeg)));

        /// <summary>The yaw, in degrees, of a direction.</summary>
        public static float HeadingOf(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }
}
