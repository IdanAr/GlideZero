using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// A ring on the road under the player's own rider, with an arrow ahead. Six riders share
    /// three outfits, so without it players lose themselves in the pack.
    /// </summary>
    sealed class OwnRiderRing
    {
        const float Inside = 1.12f;
        const float Outside = 1.32f;
        const float Arrow = 0.34f;
        const float Lift = 0.07f;
        const float NightGlow = 1.15f;

        readonly RiderView _rider;

        public Transform Root { get; }

        public OwnRiderRing(Transform parent, GeneratedAssets assets, RiderView rider, bool night)
        {
            _rider = rider;
            var paint = ViewMaterials.Hex("#FFF35C");
            Root = EffectShapes.Show("OwnRiderRing", parent,
                assets.Own(EffectShapes.Ring("OwnRiderRing", 40, Inside, Outside, Arrow)),
                assets.Own(ViewMaterials.Unlit("OwnRiderRing", night ? ViewMaterials.Brighten(paint, NightGlow) : paint)));
            Root.localScale = Vector3.one * rider.Scale;
        }

        public void Follow()
        {
            Root.SetPositionAndRotation(_rider.RoadPoint + _rider.RoadFacing * Vector3.up * Lift, _rider.RoadFacing);
        }
    }
}
