using System;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The street rules of two riders touching: they lean on each other, and one who pushes
    /// clearly harder sideways throws the other aside.
    /// </summary>
    public static class RiderContact
    {
        /// <summary>m/s two riders part at after an equal push, and a loser moves at on top of the difference.</summary>
        const float PartSpeed = 2f;

        /// <summary>
        /// Settles who gives way. side is +1 when b is right of a, else -1. loser is 0 for a, 1
        /// for b or -1 for neither. Keeping the two apart is the caller's business.
        /// </summary>
        public static void Resolve(ref RiderState a, ref RiderState b, float side, TuningSet t, out int loser)
        {
            loser = -1;
            var pushA = Push(in a, side, t);
            var pushB = Push(in b, -side, t);
            var difference = pushA - pushB;

            if (difference >= t.ShoveLeastSpeed && b.ShovedTimer <= 0f)
            {
                loser = 1;
                Throw(ref b, side * (difference + PartSpeed), t);
            }
            else if (-difference >= t.ShoveLeastSpeed && a.ShovedTimer <= 0f)
            {
                loser = 0;
                Throw(ref a, -side * (-difference + PartSpeed), t);
            }
            else if (pushA >= t.ShoveLeastSpeed && pushB >= t.ShoveLeastSpeed)
            {
                RiderMotor.SetSideways(ref a, -side * PartSpeed, t);
                RiderMotor.SetSideways(ref b, side * PartSpeed, t);
            }
            else
            {
                // Leaning: neither gets any further into the other.
                if (pushA > 0f && a.ShovedTimer <= 0f) RiderMotor.SetSideways(ref a, 0f, t);
                if (pushB > 0f && b.ShovedTimer <= 0f) RiderMotor.SetSideways(ref b, 0f, t);
            }
        }

        /// <summary>m/s a rider moves toward the other, more when drifting into them; never below 0.</summary>
        static float Push(in RiderState r, float toward, TuningSet t)
        {
            var push = r.Speed * MathF.Sin(r.Heading) * toward;
            if (push <= 0f) return 0f;
            return r.DriftSide != 0 && MathF.Sign(toward) == r.DriftSide ? push * t.ShoveDriftFactor : push;
        }

        /// <summary>Thrown aside and off balance: hitting something hard now is a fall.</summary>
        internal static void Throw(ref RiderState r, float sideways, TuningSet t)
        {
            r.Speed *= t.ShovedSpeedFactor;
            HitRules.Stumble(ref r, t);
            RiderMotor.SetSideways(ref r, sideways * (1f - t.ShoveCutAtFullStat * r.Balance), t);
            r.ShovedTimer = t.ShovedSeconds;
        }
    }
}
