using System;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// The arcade movement of one rider in track space. It runs for every rider on
    /// every tick, so it allocates nothing.
    /// </summary>
    public static class RiderMotor
    {
        const float FullSteerSpeed = 8f;
        const float WobbleSteerFactor = 0.5f;
        const float HardWallImpact = 10f;
        const float MinArcScale = 0.2f;

        public static MotorEvents Step(ref RiderState r, in RiderInput input, in RiderTuning tune,
            TuningSet t, TrackDefinition track, float dt)
        {
            MotorEvents events;
            if (r.RespawnTimer > 0f)
            {
                events = CountDownRespawn(ref r, t, track, dt);
            }
            else
            {
                var control = r.CrashTimer > 0f || r.SpinTimer > 0f
                    ? RiderInput.Neutral
                    : input.Sanitized();
                var curvature = track.SampleRider(r.PathId, r.S).Curvature;

                UpdateSpeed(ref r, in control, in tune, t, dt);
                UpdateLateral(ref r, in control, in tune, t, curvature, dt);
                events = ApplyEdges(ref r, t, track, curvature, dt);
                if ((events & MotorEvents.FellOff) == 0)
                    events |= Advance(ref r, t, track, curvature, dt);
            }

            r.CrashTimer = SimConstants.CountDown(r.CrashTimer, dt);
            r.WobbleTimer = SimConstants.CountDown(r.WobbleTimer, dt);
            r.SpinTimer = SimConstants.CountDown(r.SpinTimer, dt);
            return events;
        }

        static void UpdateSpeed(ref RiderState r, in RiderInput input, in RiderTuning tune,
            TuningSet t, float dt)
        {
            var maxSpeed = tune.MaxSpeed;
            var accel = tune.Accel;
            if (r.BoostActiveTimer > 0f)
            {
                maxSpeed *= t.BoostSpeedMultiplier;
                accel *= t.BoostAccelMultiplier;
            }
            if (r.WobbleTimer > 0f) maxSpeed *= t.WobbleSpeedFactor;

            if (input.Throttle > 0f && r.Speed < maxSpeed)
                r.Speed = MathF.Min(r.Speed + accel * input.Throttle * dt, maxSpeed);
            if (r.Speed > maxSpeed)
                r.Speed = MathF.Max(r.Speed - t.CoastDecel * dt, maxSpeed);
            if (input.Brake > 0f)
                r.Speed = MathF.Max(r.Speed - t.BrakeDecel * input.Brake * dt, -t.ReverseMaxSpeed);
            if (input.Throttle == 0f && input.Brake == 0f)
                r.Speed = r.Speed > 0f
                    ? MathF.Max(r.Speed - t.CoastDecel * dt, 0f)
                    : MathF.Min(r.Speed + t.CoastDecel * dt, 0f);
        }

        static void UpdateLateral(ref RiderState r, in RiderInput input, in RiderTuning tune,
            TuningSet t, float curvature, float dt)
        {
            // Cornering pushes the rider outward; past the grip limit the excess slides.
            var push = -curvature * r.Speed * r.Speed;
            var slide = MathF.Sign(push) * MathF.Max(0f, MathF.Abs(push) - tune.MaxLateralAccel);

            var target = input.Steer * tune.SteerLateralSpeed
                * Math.Clamp(MathF.Abs(r.Speed) / FullSteerSpeed, 0f, 1f);
            if (r.Airborne) target *= t.AirControl;
            if (r.WobbleTimer > 0f) target *= WobbleSteerFactor;

            r.LateralVelocity +=
                ((target - r.LateralVelocity) * tune.Grip + push * t.DriftFraction + slide) * dt;
            r.Lateral += r.LateralVelocity * dt;
        }

        /// <summary>Walls stop the rider at the edge; a wall-less shortcut lets them fall off it.</summary>
        static MotorEvents ApplyEdges(ref RiderState r, TuningSet t, TrackDefinition track,
            float curvature, float dt)
        {
            var halfWidth = track.SampleRider(r.PathId, r.S).HalfWidth;

            if (r.PathId != 0 && !track.Shortcuts[r.PathId - 1].HasWalls)
            {
                r.WallContact = false;
                if (MathF.Abs(r.Lateral) <= halfWidth) return MotorEvents.None;

                r.RespawnTimer = t.FallRespawnSeconds;
                r.Speed = 0f;
                r.LateralVelocity = 0f;
                // A fall ends any jump, and the trick with it.
                r.Airborne = false;
                r.VerticalVelocity = 0f;
                r.Trick = TrickAttempt.None;
                return MotorEvents.FellOff;
            }

            var limit = halfWidth - t.RiderHalfWidth;
            var events = MotorEvents.None;
            if (MathF.Abs(r.Lateral) > limit)
            {
                // An open gate has no wall: leave a rider who is about to pass through it.
                if (r.PathId == 0
                    && GateCrossed(track, r.S, r.S + Travel(in r, curvature, dt), r.Lateral) > 0)
                {
                    r.WallContact = false;
                    return MotorEvents.None;
                }

                // The hit that starts a contact costs speed; leaning on the wall costs only
                // the scrape below.
                if (!r.WallContact)
                {
                    events = MotorEvents.WallHit;
                    var impact = MathF.Abs(r.LateralVelocity);
                    r.Speed *= 1f - t.WallSpeedLossAtHardHit * MathF.Min(1f, impact / HardWallImpact);
                }
                r.Lateral = MathF.Sign(r.Lateral) * limit;
                r.LateralVelocity = 0f;
            }

            r.WallContact = MathF.Abs(r.Lateral) >= limit;
            if (r.WallContact && t.WallScrapeDecel > 0f && r.Speed > 0f)
                r.Speed = MathF.Max(0f, r.Speed - t.WallScrapeDecel * dt);
            return events;
        }

        /// <summary>Metres of S covered this tick. The inside of a curve is the shorter way round.</summary>
        static float Travel(in RiderState r, float curvature, float dt) =>
            r.Speed * dt / MathF.Max(MinArcScale, 1f - curvature * r.Lateral);

        /// <summary>The path id of the shortcut whose gate this move goes through, or 0 for none.</summary>
        static int GateCrossed(TrackDefinition track, float from, float to, float lateral)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var shortcut = track.Shortcuts[i];
                if (from < shortcut.EntryS && shortcut.EntryS <= to
                    && lateral >= shortcut.GateLateralMin && lateral <= shortcut.GateLateralMax)
                    return i + 1;
            }
            return 0;
        }

        static MotorEvents Advance(ref RiderState r, TuningSet t, TrackDefinition track,
            float curvature, float dt)
        {
            var events = MotorEvents.None;
            var before = track.MainEquivalentS(r.PathId, r.S);
            var from = r.S;
            var to = from + Travel(in r, curvature, dt);
            // Found before the move, which may change path: only a move from the main path counts.
            var ramp = r.PathId == 0 && !r.Airborne ? LipCrossed(track, from, to) : -1;

            if (r.PathId == 0)
            {
                var entered = GateCrossed(track, from, to, r.Lateral);
                if (entered > 0)
                {
                    var shortcut = track.Shortcuts[entered - 1];
                    r.PathId = entered;
                    r.S = to - shortcut.EntryS;
                    r.Lateral -= GateCentre(shortcut);
                    r.WallContact = false;
                    events = MotorEvents.EnteredShortcut;
                }
                else
                {
                    r.S = track.Main.Closed ? track.Main.Wrap(to) : to;
                }
            }
            else
            {
                var shortcut = track.Shortcuts[r.PathId - 1];
                if (to >= shortcut.Path.Length)
                {
                    r.PathId = 0;
                    r.S = track.Main.Wrap(shortcut.ExitS + (to - shortcut.Path.Length));
                    var limit = track.SampleRider(0, r.S).HalfWidth - t.RiderHalfWidth;
                    r.Lateral = Math.Clamp(r.Lateral, -limit, limit);
                    r.WallContact = false;
                    events = MotorEvents.ExitedShortcut;
                }
                else
                {
                    // Reversing stops at the mouth of a shortcut.
                    r.S = MathF.Max(0f, to);
                }
            }

            events |= MoveVertically(ref r, t, track, ramp, dt);
            AddProgress(ref r, track, before);
            return events;
        }

        /// <summary>The index of the ramp whose lip this move passes going forward, or -1.</summary>
        static int LipCrossed(TrackDefinition track, float from, float to)
        {
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var lip = track.Ramps[i].SLip;
                // The move isn't wrapped yet, so a lip just past the line is one lap further on.
                if (track.Main.Closed && lip <= from) lip += track.LapLength;
                if (from < lip && lip <= to) return i;
            }
            return -1;
        }

        /// <summary>Follows the ground, leaves it at a lip, or flies and lands.</summary>
        static MotorEvents MoveVertically(ref RiderState r, TuningSet t, TrackDefinition track,
            int ramp, float dt)
        {
            // A move that also goes through a shortcut's gate leaves the ramp behind.
            if (ramp >= 0 && r.PathId == 0)
            {
                var launch = track.Ramps[ramp];
                r.Airborne = true;
                r.Height = launch.LipHeight;
                r.VerticalVelocity = r.Speed * MathF.Sin(launch.LaunchAngleDeg * MathF.PI / 180f);
                return MotorEvents.Launched;
            }

            var ground = track.GroundHeight(r.PathId, r.S);
            if (!r.Airborne)
            {
                r.Height = ground;
                return MotorEvents.None;
            }

            r.Height += r.VerticalVelocity * dt;
            r.VerticalVelocity -= t.Gravity * dt;
            if (r.Height > ground || r.VerticalVelocity >= 0f) return MotorEvents.None;

            r.Airborne = false;
            r.Height = ground;
            r.VerticalVelocity = 0f;
            return MotorEvents.Landed;
        }

        static MotorEvents CountDownRespawn(ref RiderState r, TuningSet t, TrackDefinition track,
            float dt)
        {
            r.RespawnTimer -= dt;
            if (r.RespawnTimer > SimConstants.TimerEpsilon) return MotorEvents.None;

            var shortcut = track.Shortcuts[r.PathId - 1];
            var before = track.MainEquivalentS(r.PathId, r.S);
            r.RespawnTimer = 0f;
            r.PathId = 0;
            r.S = shortcut.EntryS;
            r.Lateral = GateCentre(shortcut);
            r.LateralVelocity = 0f;
            r.Speed = 0f;
            r.VerticalVelocity = 0f;
            r.WallContact = false;
            r.Height = track.GroundHeight(0, r.S);
            AddProgress(ref r, track, before);
            return MotorEvents.Respawned;
        }

        static float GateCentre(Shortcut shortcut) =>
            (shortcut.GateLateralMin + shortcut.GateLateralMax) * 0.5f;

        /// <summary>
        /// Adds the main-path distance moved, taking the short way across the line. Anything
        /// that changes a rider's S or path calls it, so that Progress stays consistent.
        /// </summary>
        internal static void AddProgress(ref RiderState r, TrackDefinition track, float mainSBefore)
        {
            var moved = track.MainEquivalentS(r.PathId, r.S) - mainSBefore;
            if (moved > track.LapLength / 2f) moved -= track.LapLength;
            else if (moved < -track.LapLength / 2f) moved += track.LapLength;
            r.Progress += moved;
        }
    }
}
