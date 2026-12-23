using System;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// The street rules of ice and water on the road. A patch is crossed in half a second, so
    /// what it does lasts a while longer than the crossing: ice swings the board out and lets it
    /// skate on, water drags at it and leaves it with little grip.
    /// </summary>
    public static class SlickRules
    {
        const float Radians = MathF.PI / 180f;
        /// <summary>Less steer than this doesn't choose the way the board swings.</summary>
        const float LeastSteer = 0.1f;

        /// <summary>Call once a tick before the board turns. Says when a rider comes onto ice or into water.</summary>
        public static MotorEvents Touch(ref RiderState r, float steer, TrackDefinition track, TuningSet t, float dt)
        {
            var was = r.IceTimer;
            r.IceTimer = SimConstants.CountDown(r.IceTimer, dt);
            r.WetTimer = SimConstants.CountDown(r.WetTimer, dt);
            // The nose comes back to the travel; the board doesn't shoot off where it points.
            if (was > 0f && r.IceTimer <= 0f) r.Straightening = r.Slip != 0f;

            var events = MotorEvents.None;
            var flat = r.Airborne ? -1 : track.FlatAt(r.PathId, r.S, r.Lateral);
            if (flat >= 0 && track.Obstacles[flat].Kind == ObstacleKind.Ice)
            {
                if (r.IceTimer <= 0f)
                {
                    events = MotorEvents.SlidOnIce;
                    var side = MathF.Abs(steer) >= LeastSteer ? steer : r.Lateral - track.Obstacles[flat].Lateral;
                    r.IceSide = (sbyte)(side < 0f ? -1 : 1);
                }
                r.IceTimer = t.IceSeconds;
            }
            else if (flat >= 0)
            {
                if (r.WetTimer <= 0f) events = MotorEvents.HitWater;
                r.WetTimer = t.WetSeconds;
                if (r.Speed > t.WaterLeastSpeed) r.Speed = MathF.Max(r.Speed - t.WaterDecel * dt, t.WaterLeastSpeed);
            }

            // Steering against the swing takes it away.
            var rate = t.IceSwingRate * MathF.Min(1f, 1f + steer * r.IceSide);
            var swings = r.IceTimer > t.IceSeconds - t.IceSwingSeconds && r.DriftSide == 0 && !r.Airborne;
            if (swings && r.Slip * r.IceSide < t.IceSwingDegrees * Radians)
                r.Slip = r.IceSide * MathF.Min(r.Slip * r.IceSide + rate * Radians * dt, t.IceSwingDegrees * Radians);
            return events;
        }

        public static bool HasLittleGrip(in RiderState r) => !r.Airborne && (r.IceTimer > 0f || r.WetTimer > 0f);
    }
}
