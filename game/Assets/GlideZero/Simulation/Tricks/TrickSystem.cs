using System;

namespace GlideZero.Simulation
{
    public enum TrickOutcome
    {
        None,
        Landed,
        Crashed,
    }

    /// <summary>
    /// The trick mechanic: keys pressed around a ramp's lip pick a trick, and it has to
    /// finish by touchdown. It runs for every rider on every tick, so it allocates nothing.
    /// </summary>
    public static class TrickSystem
    {
        const byte BigTaps = 2;

        /// <summary>Call before the motor's step.</summary>
        public static void PreMotor(ref RiderState r, in RiderInput input, int[] loadout,
            TrickCatalog catalog, TrackDefinition track, TuningSet t, float dt)
        {
            if (!r.Airborne) UpdateTakeoffWindow(ref r, track, t);

            if (r.Trick.WindowOpen && !r.IsIncapacitated)
                RegisterTaps(ref r, input.Sanitized(), loadout, catalog);

            if (!r.Airborne) return;

            // The motor doesn't move a rider vertically on the launch tick, so this first runs
            // on the first tick of flight. Each tick of flight then adds one dt, the landing
            // tick included: at touchdown, Elapsed equals the airtime for a trick pressed
            // before the lip.
            if (r.Trick.Slot >= 0 && !r.Trick.Performing)
            {
                r.Trick.Performing = true;
                r.Trick.Elapsed = 0f;
            }
            if (r.Trick.Performing) r.Trick.Elapsed += dt;

            // After the taps, so that the tick on which the window runs out still counts.
            if (r.Trick.WindowOpen)
            {
                r.Trick.WindowAfterLaunchLeft -= dt;
                if (r.Trick.WindowAfterLaunchLeft <= SimConstants.TimerEpsilon)
                {
                    r.Trick.WindowAfterLaunchLeft = 0f;
                    r.Trick.WindowOpen = false;
                }
            }
        }

        /// <summary>Call when the motor's step raised Landed.</summary>
        public static TrickOutcome OnLanded(ref RiderState r, in RiderTuning tune, TuningSet t)
        {
            var attempt = r.Trick;
            r.Trick = TrickAttempt.None;
            if (attempt.Slot < 0) return TrickOutcome.None;

            if (attempt.Duration - attempt.Elapsed <= tune.LandingTolerance)
            {
                BoostSystem.AddReward(ref r, attempt.Duration * t.BoostSecondsPerTrickSecond, t);
                return TrickOutcome.Landed;
            }

            r.CrashTimer = HitRules.FallSeconds(in r, t);
            r.Speed *= t.CrashSpeedFactor;
            r.BoostActiveTimer = 0f;
            return TrickOutcome.Crashed;
        }

        /// <summary>
        /// Open while a grounded rider is about to take off. Leaving that stretch without
        /// launching, by braking for one, drops the attempt.
        /// </summary>
        static void UpdateTakeoffWindow(ref RiderState r, TrackDefinition track, TuningSet t)
        {
            if (r.PathId != 0 || r.CrashTimer > 0f || !NearLip(track, r.S, r.Speed * t.TakeoffWindowBefore))
            {
                r.Trick = TrickAttempt.None;
                return;
            }

            if (!r.Trick.WindowOpen)
            {
                r.Trick = TrickAttempt.None;
                r.Trick.WindowOpen = true;
            }
            r.Trick.WindowAfterLaunchLeft = t.TakeoffWindowAfter;
        }

        static bool NearLip(TrackDefinition track, float s, float reach)
        {
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ahead = track.Ramps[i].SLip - s;
                if (track.Main.Closed) ahead = track.Main.Wrap(ahead);
                if (ahead > 0f && ahead <= reach) return true;
            }
            return false;
        }

        /// <summary>The first press picks the slot; more presses of it make the trick big.</summary>
        static void RegisterTaps(ref RiderState r, in RiderInput input, int[] loadout,
            TrickCatalog catalog)
        {
            if (input.TrickSlot < 0 || input.TrickTaps == 0) return;

            if (r.Trick.Slot < 0)
            {
                r.Trick.Slot = input.TrickSlot;
                r.Trick.TrickIndex = loadout[input.TrickSlot];
                r.Trick.Duration = catalog[r.Trick.TrickIndex].SmallSeconds;
            }
            else if (r.Trick.Slot != input.TrickSlot)
            {
                return;
            }

            r.Trick.Taps = (byte)Math.Min(byte.MaxValue, r.Trick.Taps + input.TrickTaps);
            if (r.Trick.Taps >= BigTaps)
            {
                r.Trick.IsBig = true;
                r.Trick.Duration = catalog[r.Trick.TrickIndex].BigSeconds;
            }
        }
    }
}
