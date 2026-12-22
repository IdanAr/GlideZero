using System;

namespace Hoverboard.Simulation
{
    public static class RampMath
    {
        /// <summary>Seconds from leaving the lip until back at ground level.</summary>
        public static float Airtime(float speed, Ramp ramp, float gravity)
        {
            var vz = speed * MathF.Sin(ramp.LaunchAngleDeg * MathF.PI / 180f);
            return (vz + MathF.Sqrt(vz * vz + 2f * gravity * ramp.LipHeight)) / gravity;
        }
    }
}
