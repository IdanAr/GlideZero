namespace Hoverboard.Simulation.Tests
{
    /// <summary>What happened to a rider during one full update.</summary>
    public struct StepResult
    {
        public bool BoostStarted;
        public MotorEvents Events;
        public TrickOutcome Outcome;
    }

    /// <summary>One rider's whole update for one tick, in the order a race runs it.</summary>
    public static class RiderStepper
    {
        public static StepResult Step(ref RiderState r, in RiderInput input, int[] loadout,
            TrickCatalog catalog, in RiderTuning tune, TuningSet t, TrackDefinition track, float dt)
        {
            var result = new StepResult();
            result.BoostStarted = BoostSystem.PreMotor(ref r, in input, track, t, dt);
            TrickSystem.PreMotor(ref r, in input, loadout, catalog, track, t, dt);
            result.Events = RiderMotor.Step(ref r, in input, in tune, t, track, dt);
            if ((result.Events & MotorEvents.Landed) != 0)
                result.Outcome = TrickSystem.OnLanded(ref r, in tune, t);
            return result;
        }
    }
}
