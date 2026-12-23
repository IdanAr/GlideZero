using System;
using System.Collections.Generic;

namespace Hoverboard.Simulation.Tests
{
    /// <summary>One rider on a bare road by the street rules, a tick at a time.</summary>
    public sealed class StreetRide
    {
        public const float Dt = SimConstants.Dt;
        const float Degrees = 180f / MathF.PI;

        public readonly TuningSet Tuning;
        public readonly RiderTuning Rider;
        public readonly TrackDefinition Track;
        public RiderState State;
        /// <summary>Everything the motor reported so far.</summary>
        public readonly List<MotorEvents> Events = new List<MotorEvents>();

        public StreetRide(TrackDefinition track = null, TuningSet tuning = null, float speed = 24f, float s = 20f,
            float lateral = 0f)
        {
            Tuning = tuning ?? TuningSet.Street();
            Rider = StatModel.Derive(default(RiderStats), Boards.Allround, Tuning);
            Track = track ?? Straight();
            State = new RiderState
            {
                S = s, Lateral = lateral, Speed = speed, Progress = s, FinishTick = -1, Trick = TrickAttempt.None,
            };
        }

        public static TrackDefinition Straight(float length = 2000f, float halfWidth = 400f) =>
            Bare(TrackFixtures.Straight(length, halfWidth));

        public static TrackDefinition Bend(float radius, float halfWidth = 9f) =>
            Bare(TrackFixtures.Arc(radius, true, halfWidth));

        public static TrackDefinition Bare(TrackPath path) => new TrackDefinition("bare", "Bare", false, path, 1,
            new Ramp[0], new BoostPad[0], new ItemBoxSlot[0], new Shortcut[0], new[] { 1f, 2f, 3f });

        public float SlipDegrees => State.Slip * Degrees;
        public float HeadingDegrees => State.Heading * Degrees;

        public MotorEvents Tick(float steer = 0f, float brake = 0f, float throttle = 1f)
        {
            var input = RiderInput.Neutral;
            input.Steer = steer;
            input.Brake = brake;
            input.Throttle = brake > 0f ? 0f : throttle;
            var events = RiderMotor.Step(ref State, in input, in Rider, Tuning, Track, Dt);
            Events.Add(events);
            return events;
        }

        public StreetRide For(float seconds, float steer = 0f, float brake = 0f, Action each = null)
        {
            var ticks = (int)MathF.Round(seconds / Dt);
            for (var i = 0; i < ticks; i++)
            {
                Tick(steer, brake);
                each?.Invoke();
            }
            return this;
        }

        public bool Happened(MotorEvents what) => Events.Exists(e => (e & what) != 0);
        public int Count(MotorEvents what) => Events.FindAll(e => (e & what) != 0).Count;
    }
}
