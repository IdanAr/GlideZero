using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>The simulation and Unity share one convention, so components copy across.</summary>
    public static class SimToUnity
    {
        public static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
