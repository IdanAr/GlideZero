using System;
using System.Numerics;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The arcade movement of one rider in track space. It runs for every rider on
    /// every tick, so it allocates nothing. The board holds its heading in the world:
    /// with no steering, the track turns away under it.
    /// </summary>
    public static class RiderMotor
    {
        /// <summary>Below this speed steering turns the board proportionally less.</summary>
        public const float FullSteerSpeed = 8f;
        /// <summary>Below this speed, in m/s, a board entering a shortcut is set along it.</summary>
        const float StandingSpeed = 1f;
        const float WobbleSteerFactor = 0.5f;
        const float MinArcScale = 0.2f;
        const float MinTurnSpeed = 0.01f;
        /// <summary>Speed below which a bump turns the board as if it were going this fast.</summary>
        const float MinNudgeSpeed = 4f;
        const int ProjectIterations = 4;
        /// <summary>
        /// Per second, at SteerAssist 1: the share of the heading the assist takes back each
        /// second. At the default 0.33 it is about 3 per second, a third of a second to settle.
        /// </summary>
        public const float AssistRateAtFull = 9f;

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
                var drift = MotorEvents.None;
                if (r.StumbleTimer > 0f) control.Steer *= t.StumbleSteer;
                var drifting = r.DriftSide != 0;
                if (t.KickDrift)
                {
                    drift = SlideRules.Drift(ref r, in control, t, dt);
                    // The tap that kicks doesn't also brake.
                    if (r.DriftSide != 0 && r.BrakeHeld <= t.KickSeconds) control.Brake = 0f;
                }

                UpdateSpeed(ref r, in control, in tune, t, dt);
                if (t.Slides) drift |= SlickRules.Touch(ref r, control.Steer, track, t, dt);
                UpdateHeading(ref r, in control, in tune, t, curvature, SlickRules.HasLittleGrip(in r), dt);
                if (r.DriftSide != 0)
                    drift |= SlideRules.Charge(ref r, curvature, track, t, dt);
                events = ApplyEdges(ref r, t, track, dt) | drift;
                if (r.DriftSide != 0 && (events & (MotorEvents.WallHit | MotorEvents.FellOff)) != 0)
                    SlideRules.EndDrift(ref r, t, paid: false);
                // A hit ends the drift too, without saying so itself.
                if ((drifting || (drift & MotorEvents.DriftStarted) != 0) && r.DriftSide == 0)
                    events |= MotorEvents.DriftEnded;
                if ((events & MotorEvents.FellOff) == 0)
                    events |= Advance(ref r, t, track, curvature, dt);
            }

            r.CrashTimer = SimConstants.CountDown(r.CrashTimer, dt);
            r.WobbleTimer = SimConstants.CountDown(r.WobbleTimer, dt);
            r.SpinTimer = SimConstants.CountDown(r.SpinTimer, dt);
            HitRules.CountDown(ref r, dt);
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
            var slowing = t.CoastDecel;
            if (t.Slides)
            {
                maxSpeed *= SlideRules.SpeedShare(in r, in tune, t);
                slowing = SlideRules.Slowing(in r, t);
            }

            if (input.Throttle > 0f && r.Speed < maxSpeed)
                r.Speed = MathF.Min(r.Speed + accel * input.Throttle * dt, maxSpeed);
            if (r.Speed > maxSpeed)
                r.Speed = MathF.Max(r.Speed - slowing * dt, maxSpeed);
            if (input.Brake > 0f)
                r.Speed = MathF.Max(r.Speed - t.BrakeDecel * input.Brake * dt, -t.ReverseMaxSpeed);
            if (input.Throttle == 0f && input.Brake == 0f)
                r.Speed = r.Speed > 0f
                    ? MathF.Max(r.Speed - t.CoastDecel * dt, 0f)
                    : MathF.Min(r.Speed + t.CoastDecel * dt, 0f);
        }

        /// <summary>
        /// Steering turns the board; grip is how quickly it answers. The track turns under the
        /// rider by its curvature times the distance covered, so with no input the board holds
        /// its world heading and drifts toward the outside of a bend.
        /// </summary>
        static void UpdateHeading(ref RiderState r, in RiderInput input, in RiderTuning tune,
            TuningSet t, float curvature, bool slippery, float dt)
        {
            var command = input.Steer * FullSteerRate(in r, in tune, t);
            r.YawRate += (command - r.YawRate) * MathF.Min(1f, tune.Grip * dt);
            var trackTurn = curvature * Travel(in r, curvature, dt);
            var assist = AssistRate(in r, t);
            if (t.Slides)
            {
                // The assist lets go as the rider steers, or it would fight a held turn.
                assist *= 1f - MathF.Abs(input.Steer);
                if (r.DriftSide != 0) SlideRules.DriftTurn(ref r, MathF.Abs(input.Steer), trackTurn, t, dt);
                else SlideRules.Turn(ref r, trackTurn, assist, slippery, t, dt);
                r.Heading = ClampHeading(r.Heading, t);
            }
            else
            {
                var heading = r.Heading + r.YawRate * dt - trackTurn;
                if (assist > 0f) heading -= heading * MathF.Min(1f, assist * dt);
                r.Heading = ClampHeading(heading, t);
            }
            r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
            r.Lateral += r.LateralVelocity * dt;
        }

        /// <summary>
        /// The rate, in rad/s and + to the right, that full right steer turns the board at now:
        /// SteerTurnRate, but no more than the cornering grip allows at this speed, less below
        /// FullSteerSpeed, scaled in the air and while wobbling. Reversing turns it the other way.
        /// </summary>
        public static float FullSteerRate(in RiderState r, in RiderTuning tune, TuningSet t)
        {
            var speed = MathF.Abs(r.Speed);
            var rate = MathF.Min(t.SteerTurnRate, tune.MaxLateralAccel / MathF.Max(speed, MinTurnSpeed))
                * Math.Clamp(speed / FullSteerSpeed, 0f, 1f);
            if (r.Airborne) rate *= t.AirControl;
            if (r.WobbleTimer > 0f) rate *= WobbleSteerFactor;
            return r.Speed < 0f ? -rate : rate;
        }

        /// <summary>
        /// Per second, the share of the heading the steering assist takes back: as the steering
        /// itself, less below FullSteerSpeed and scaled in the air. 0 with the assist off.
        /// </summary>
        public static float AssistRate(in RiderState r, TuningSet t)
        {
            if (t.SteerAssist <= 0f) return 0f;
            var rate = t.SteerAssist * AssistRateAtFull * Math.Clamp(MathF.Abs(r.Speed) / FullSteerSpeed, 0f, 1f);
            return r.Airborne ? rate * t.AirControl : rate;
        }

        /// <summary>Metres of S per second the rider covers on their path.</summary>
        public static float AlongSpeed(in RiderState r, float curvature) =>
            r.Speed * MathF.Cos(r.Heading) / MathF.Max(MinArcScale, 1f - curvature * r.Lateral);

        /// <summary>Turns the board so that it moves sideways at about the given speed, as a knock does.</summary>
        public static void Nudge(ref RiderState r, float sideways, TuningSet t)
        {
            var speed = MathF.Max(MathF.Abs(r.Speed), MinNudgeSpeed);
            r.Heading = ClampHeading(r.Heading + MathF.Atan2(sideways, speed) * (r.Speed < 0f ? -1f : 1f), t);
            r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
        }

        /// <summary>Turns the board so that it moves sideways at the given speed.</summary>
        public static void SetSideways(ref RiderState r, float sideways, TuningSet t)
        {
            var speed = MathF.Max(MathF.Abs(r.Speed), MinNudgeSpeed);
            r.Heading = ClampHeading(MathF.Asin(Math.Clamp(sideways / speed, -1f, 1f)) * (r.Speed < 0f ? -1f : 1f), t);
            r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
        }

        /// <summary>
        /// How fast the board goes sideways, as a knock judges it: below walking pace, as if
        /// at walking pace, so a board standing still still counts as turned the way it points.
        /// The same as the lateral velocity at and above walking pace.
        /// </summary>
        public static float KnockSideways(in RiderState r) =>
            MathF.Max(MathF.Abs(r.Speed), MinNudgeSpeed) * MathF.Sin(r.Heading) * (r.Speed < 0f ? -1f : 1f);

        internal static void LimitHeading(ref RiderState r, TuningSet t) => r.Heading = ClampHeading(r.Heading, t);

        static float ClampHeading(float heading, TuningSet t)
        {
            var max = t.MaxHeadingDegrees * MathF.PI / 180f;
            return Math.Clamp(heading, -max, max);
        }

        /// <summary>Walls stop the rider at the edge; a wall-less shortcut lets them fall off it.</summary>
        static MotorEvents ApplyEdges(ref RiderState r, TuningSet t, TrackDefinition track, float dt)
        {
            var halfWidth = track.SampleRider(r.PathId, r.S).HalfWidth;

            if (r.PathId != 0 && !track.Shortcuts[r.PathId - 1].HasWalls)
            {
                r.WallContact = false;
                if (MathF.Abs(r.Lateral) <= halfWidth) return MotorEvents.None;
                // Off the side where the main road is underneath, as at the mouth: back onto it.
                switch (BackOntoMain(ref r, t, track))
                {
                    case Overhang.Placed: return MotorEvents.ExitedShortcut;
                    case Overhang.Held: return MotorEvents.None;
                }

                r.RespawnTimer = t.FallRespawnSeconds;
                r.Speed = 0f;
                r.LateralVelocity = 0f;
                r.Heading = 0f;
                r.Slip = 0f;
                r.YawRate = 0f;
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
                // The opening has no wall: leave a rider who is riding through it.
                if (r.PathId == 0 && OpeningEntered(track, r.S, r.Lateral, limit) > 0)
                {
                    r.WallContact = false;
                    return MotorEvents.None;
                }

                // The hit that starts a contact costs speed, the more the steeper it is; then
                // the rider slides along the wall, and leaning on it costs only the scrape below.
                // The wall runs along the track, so the heading is the angle of the hit.
                var into = MathF.Sign(r.Heading) * MathF.Sign(r.Speed) == MathF.Sign(r.Lateral);
                var hit = HitResult.Scrape;
                if (!r.WallContact)
                {
                    events = MotorEvents.WallHit;
                    var angle = into ? MathF.Abs(r.Heading) : 0f;
                    if (t.HeavyHits) hit = HitRules.Hit(ref r, angle, t);
                    else r.Speed *= 1f - WallHitLoss(angle, t);
                }
                r.Lateral = MathF.Sign(r.Lateral) * limit;
                if (hit != HitResult.Scrape)
                {
                    events |= hit == HitResult.Fall ? MotorEvents.Fell : MotorEvents.Stumbled;
                    r.Heading = -MathF.Sign(r.Lateral) * MathF.Sign(r.Speed) * HitRules.AwayRadians;
                }
                else if (into)
                {
                    r.Heading = 0f;
                    r.Slip = 0f;
                    r.YawRate = 0f;
                }
                r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
            }

            r.WallContact = MathF.Abs(r.Lateral) >= limit;
            if (r.WallContact && t.WallScrapeDecel > 0f && r.Speed > 0f)
                r.Speed = MathF.Max(0f, r.Speed - t.WallScrapeDecel * dt);
            return events;
        }

        /// <summary>
        /// The fraction of speed a wall hit takes, for the angle in radians between the
        /// direction of travel and the wall: none for a graze along it, the most head-on. The
        /// board never points further from the track than the max heading, so a hit at that
        /// angle is as steep as hits get and counts as head-on.
        /// </summary>
        public static float WallHitLoss(float angle, TuningSet t)
        {
            var max = t.MaxHeadingDegrees * MathF.PI / 180f;
            var share = max > 0f ? Math.Clamp(angle / max, 0f, 1f) : 1f;
            var steepness = 1f - MathF.Cos(share * MathF.PI / 2f);
            return Math.Clamp(t.WallHitLossHeadOn * MathF.Pow(steepness, t.WallHitLossExponent), 0f, 1f);
        }

        /// <summary>Metres of S covered this tick. The inside of a curve is the shorter way round.</summary>
        static float Travel(in RiderState r, float curvature, float dt) => AlongSpeed(in r, curvature) * dt;

        /// <summary>
        /// The path id of the shortcut whose opening a main-path rider at s and lateral is in,
        /// at or past its inner edge, or 0 for none. limit is where the wall would stop them:
        /// a rider pressed against it is always past the inner edge.
        /// </summary>
        static int OpeningEntered(TrackDefinition track, float s, float lateral, float limit)
        {
            for (var i = 0; i < track.Shortcuts.Count; i++)
            {
                var shortcut = track.Shortcuts[i];
                if (shortcut.InOpening(s)
                    && shortcut.Side * lateral >= MathF.Min(shortcut.InnerEdge(s), limit))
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
                var limit = track.SampleRider(0, from).HalfWidth - t.RiderHalfWidth;
                var entered = OpeningEntered(track, from, r.Lateral, limit);
                if (entered > 0)
                {
                    // Where the move ends in the world, placed on the shortcut's road, heading
                    // the same way in the world.
                    var shortcut = track.Shortcuts[entered - 1];
                    var frame = track.Main.Sample(to);
                    var (s, lateral) = shortcut.Project(frame.Position + frame.Right * r.Lateral);
                    var onto = shortcut.Path.Sample(s);
                    var inside = onto.HalfWidth - t.RiderHalfWidth;
                    r.PathId = entered;
                    r.S = s;
                    r.Lateral = Math.Clamp(lateral, -inside, inside);
                    // A board all but standing, as one just set down at the mouth after a fall
                    // is, has no way to keep: it is put down along the shortcut instead.
                    r.Heading = MathF.Abs(r.Speed) < StandingSpeed
                        ? 0f
                        : ClampHeading(r.Heading - TurnBetween(in frame, in onto), t);
                    if (MathF.Abs(r.Speed) < StandingSpeed) r.YawRate = 0f;
                    r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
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
                    // Past the end, in the world, then on the main path from where it rejoins.
                    var end = shortcut.Path.Sample(shortcut.Path.Length);
                    var world = end.Position + end.Forward * (to - shortcut.Path.Length) + end.Right * r.Lateral;
                    var exit = track.Main.Sample(shortcut.ExitS);
                    var offset = world - exit.Position;
                    PlaceOnMain(ref r, t, track, shortcut.ExitS + Vector3.Dot(offset, exit.Forward),
                        Vector3.Dot(offset, exit.Right), in end);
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

        /// <summary>The angle, + to the right, that the to frame's forward is turned from the from frame's.</summary>
        static float TurnBetween(in TrackFrame from, in TrackFrame to) =>
            MathF.Atan2(Vector3.Dot(to.Forward, from.Right), Vector3.Dot(to.Forward, from.Forward));

        /// <summary>Puts a shortcut rider on the main path at s and lateral, heading the same way in the world.</summary>
        static void PlaceOnMain(ref RiderState r, TuningSet t, TrackDefinition track, float s, float lateral,
            in TrackFrame leaving)
        {
            s = track.Main.Wrap(s);
            var frame = track.Main.Sample(s);
            var limit = frame.HalfWidth - t.RiderHalfWidth;
            r.PathId = 0;
            r.S = s;
            r.Lateral = Math.Clamp(lateral, -limit, limit);
            r.Heading = ClampHeading(r.Heading + TurnBetween(in frame, in leaving), t);
            r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
            r.WallContact = false;
        }

        enum Overhang { Off, Placed, Held }

        /// <summary>
        /// How far past the main road's edge the side of a wall-less shortcut toward it still
        /// holds a rider: near the mouth the two roads all but touch, and the strip between
        /// them is ridden as a kerb, not a drop.
        /// </summary>
        const float MouthSoftGap = 3f;

        /// <summary>
        /// A rider over the edge of a wall-less shortcut, above the main road, is put back on
        /// it. Where the opening would take them straight back in, at its far end, or where the
        /// main road is only just beyond the edge, they are held at the shortcut's edge instead,
        /// still on the ground. Off: there is no road below or close by.
        /// </summary>
        static Overhang BackOntoMain(ref RiderState r, TuningSet t, TrackDefinition track)
        {
            var leaving = track.SampleRider(r.PathId, r.S);
            var world = leaving.Position + leaving.Right * r.Lateral;

            // A few Newton steps along the main path, from where the shortcut maps to.
            var s = track.MainEquivalentS(r.PathId, r.S);
            var frame = track.Main.Sample(s);
            for (var k = 0; k < ProjectIterations; k++)
            {
                s = track.Main.Wrap(s + Vector3.Dot(world - frame.Position, frame.Forward));
                frame = track.Main.Sample(s);
            }
            var offset = world - frame.Position;
            var lateral = Vector3.Dot(offset, frame.Right);
            if (MathF.Abs(Vector3.Dot(offset, frame.Forward)) > 1f) return Overhang.Off;
            var limit = frame.HalfWidth - t.RiderHalfWidth;
            var shortcut = track.Shortcuts[r.PathId - 1];
            // The side toward the main road is a soft edge while that road is close by, as near
            // the mouth: a rider carried over it is held on the shortcut, not dropped in the gap.
            var overRoad = MathF.Abs(lateral) <= frame.HalfWidth;
            var mainSide = MathF.Sign(r.Lateral) == -shortcut.Side;
            var soft = !overRoad && mainSide && MathF.Abs(lateral) <= frame.HalfWidth + MouthSoftGap;
            if (!overRoad && !soft) return Overhang.Off;
            if (soft || OpeningEntered(track, s, Math.Clamp(lateral, -limit, limit), limit) > 0)
            {
                r.Lateral = MathF.Sign(r.Lateral) * leaving.HalfWidth;
                if (MathF.Sign(r.Heading) * MathF.Sign(r.Speed) == MathF.Sign(r.Lateral)) r.Heading = 0f;
                r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
                return Overhang.Held;
            }

            var before = track.MainEquivalentS(r.PathId, r.S);
            PlaceOnMain(ref r, t, track, s, lateral, in leaving);
            AddProgress(ref r, track, before);
            return Overhang.Placed;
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

        /// <summary>
        /// A rider who fell off a shortcut is set back down on it when the timer runs out: on
        /// its centreline, standing, pointing along it, a little short of where they fell.
        /// </summary>
        static MotorEvents CountDownRespawn(ref RiderState r, TuningSet t, TrackDefinition track,
            float dt)
        {
            r.RespawnTimer -= dt;
            if (r.RespawnTimer > SimConstants.TimerEpsilon) return MotorEvents.None;

            var before = track.MainEquivalentS(r.PathId, r.S);
            r.RespawnTimer = 0f;
            r.S = MathF.Max(0f, r.S - FallStepBack(track, track.Shortcuts[r.PathId - 1]));
            r.Lateral = 0f;
            r.LateralVelocity = 0f;
            r.Heading = 0f;
            r.Slip = 0f;
            r.YawRate = 0f;
            r.Speed = 0f;
            r.VerticalVelocity = 0f;
            r.WallContact = false;
            r.Height = track.GroundHeight(r.PathId, r.S);
            AddProgress(ref r, track, before);
            return MotorEvents.Respawned;
        }

        /// <summary>Metres of main-path progress a fall sets a rider back by, at most.</summary>
        public const float FallSetBack = 3f;

        /// <summary>
        /// Metres along the shortcut that set a rider back FallSetBack of progress or less: the
        /// shortcut is shorter than the main road it cuts, so each of its metres counts for more.
        /// </summary>
        static float FallStepBack(TrackDefinition track, Shortcut shortcut)
        {
            var span = track.Main.Wrap(shortcut.ExitS - shortcut.EntryS);
            return span > 0f ? FallSetBack * MathF.Min(1f, shortcut.Path.Length / span) : FallSetBack;
        }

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
