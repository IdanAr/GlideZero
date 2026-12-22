namespace Hoverboard.Simulation
{
    public static class SimConstants
    {
        public const int TickRate = 60;
        public const float Dt = 1f / 60f;

        /// <summary>A timer this close to 0 has run out: float steps of Dt don't add up exactly.</summary>
        public const float TimerEpsilon = 1e-4f;

        /// <summary>A timer after one step, snapped to 0 when it has run out.</summary>
        public static float CountDown(float timer, float dt)
        {
            var left = timer - dt;
            return left > TimerEpsilon ? left : 0f;
        }
    }
}
