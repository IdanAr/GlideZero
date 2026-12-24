using System;

namespace GlideZero.Simulation
{
    /// <summary>What a hit did to a rider.</summary>
    public enum HitResult
    {
        Scrape,
        Stumble,
        Fall,
    }

    /// <summary>
    /// The street rules of hitting something hard: a graze costs a little speed, a real hit
    /// throws the rider off balance and a steep one off the board.
    /// </summary>
    public static class HitRules
    {
        const float Radians = MathF.PI / 180f;
        /// <summary>A hit at a wall leaves the board pointing this far away from it.</summary>
        public const float AwayRadians = 6f * Radians;

        /// <summary>The rider hits a surface at an angle, in radians, between it and their travel.</summary>
        public static HitResult Hit(ref RiderState r, float angle, TuningSet t)
        {
            var degrees = MathF.Abs(angle) / Radians;
            var result = Judge(in r, degrees, t);
            switch (result)
            {
                case HitResult.Fall:
                    r.Speed *= t.FallSpeedFactor;
                    Fall(ref r, t);
                    break;
                case HitResult.Stumble:
                    r.Speed *= 1f - (1f - t.StumbleSpeedFactor) * Recovery(in r, t);
                    Stumble(ref r, t);
                    break;
                default:
                    r.Speed *= 1f - RiderMotor.WallHitLoss(MathF.Abs(angle), t);
                    if (r.DriftSide != 0) SlideRules.EndDrift(ref r, t, paid: false);
                    break;
            }
            return result;
        }

        static HitResult Judge(in RiderState r, float degrees, TuningSet t)
        {
            // Down already, or too slow to be hurt.
            if (r.CrashTimer > 0f || MathF.Abs(r.Speed) < t.HitLeastSpeed) return HitResult.Scrape;

            var falls = degrees >= t.FallDegrees || FallsFromAShove(in r, t);
            if (falls && r.FallProtection <= 0f) return HitResult.Fall;
            if (r.StumbleTimer > 0f) return HitResult.Scrape;
            return falls || degrees >= t.ScrapeDegrees ? HitResult.Stumble : HitResult.Scrape;
        }

        /// <summary>Whether a rider was shoved so lately, and is so fast, that hitting anything is a fall.</summary>
        internal static bool FallsFromAShove(in RiderState r, TuningSet t) =>
            r.ShovedTimer > 0f && r.Speed >= t.ShoveFallSpeed;

        /// <summary>Off balance: the steering hardly answers for a moment.</summary>
        public static void Stumble(ref RiderState r, TuningSet t)
        {
            LoseTheLine(ref r, t);
            if (r.StumbleTimer <= 0f) r.StumbleTimer = StumbleSeconds(in r, t);
        }

        static void Fall(ref RiderState r, TuningSet t)
        {
            LoseTheLine(ref r, t);
            r.StumbleTimer = 0f;
            r.ShovedTimer = 0f;
            r.CrashTimer = FallSeconds(in r, t);
            // It starts counting once the rider is up again.
            r.FallProtection = t.FallProtectionSeconds;
        }

        /// <summary>How long a stumble and a fall take this rider.</summary>
        public static float StumbleSeconds(in RiderState r, TuningSet t) => t.StumbleSeconds * Recovery(in r, t);
        public static float FallSeconds(in RiderState r, TuningSet t) => t.CrashSeconds * Recovery(in r, t);

        /// <summary>The share of a hit's cost that is left for this rider: all of it without balance.</summary>
        static float Recovery(in RiderState r, TuningSet t) => 1f - t.RecoveryCutAtFullStat * r.Balance;

        /// <summary>Ends whatever the board was in the middle of.</summary>
        internal static void LoseTheLine(ref RiderState r, TuningSet t)
        {
            if (r.DriftSide != 0) SlideRules.EndDrift(ref r, t, paid: false);
            r.Slip = 0f;
            r.YawRate = 0f;
            r.Straightening = false;
            r.KickWindow = 0f;
        }

        /// <summary>Counts the timers of past hits down.</summary>
        public static void CountDown(ref RiderState r, float dt)
        {
            r.StumbleTimer = SimConstants.CountDown(r.StumbleTimer, dt);
            r.ShovedTimer = SimConstants.CountDown(r.ShovedTimer, dt);
            if (r.CrashTimer <= 0f) r.FallProtection = SimConstants.CountDown(r.FallProtection, dt);
        }
    }
}
