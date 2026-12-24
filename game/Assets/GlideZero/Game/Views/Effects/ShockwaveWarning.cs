using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// A ring on the road as wide as the shockwave that is coming, round the rider who set it off,
    /// and a thinner one that grows out to it: when they meet, it goes off.
    /// </summary>
    sealed class ShockwaveWarning
    {
        const float Width = 0.4f;
        const float GrowingWidth = 0.18f;
        const float LeastGrown = 0.12f;
        const float Lift = 0.1f;
        const float NightGlow = 1.7f;

        /// <summary>What all the rings of a race are made of.</summary>
        public sealed class Look
        {
            public readonly Mesh Ring, Growing;
            public readonly Material Paint, GrowingPaint;
            public readonly float Radius, Seconds;

            public Look(GeneratedAssets assets, bool night, float radius, float seconds)
            {
                Radius = radius;
                Seconds = seconds;
                Ring = assets.Own(EffectShapes.Band("ShockwaveWarning", 144, radius - Width, radius, 18));
                Growing = assets.Own(EffectShapes.Band("ShockwaveGrowing", 96, 1f - GrowingWidth / radius, 1f));
                Material Of(string name, string html)
                {
                    var paint = ViewMaterials.Hex(html);
                    return assets.Own(ViewMaterials.Unlit(name, night ? ViewMaterials.Brighten(paint, NightGlow) : paint));
                }
                Paint = Of("ShockwaveWarning", "#FF6A2B");
                GrowingPaint = Of("ShockwaveGrowing", "#FFE3B0");
            }
        }

        readonly Look _look;
        readonly RiderView _rider;
        readonly Transform _growing;

        public GameObject Root { get; }

        public ShockwaveWarning(Transform parent, Look look, RiderView rider)
        {
            _look = look;
            _rider = rider;
            Root = new GameObject("ShockwaveWarning");
            Root.transform.SetParent(parent, false);
            EffectShapes.Show("Ring", Root.transform, look.Ring, look.Paint);
            _growing = EffectShapes.Show("Growing", Root.transform, look.Growing, look.GrowingPaint);
            Root.SetActive(false);
        }

        /// <summary>Call after the rider has been drawn for the frame.</summary>
        public void Follow()
        {
            var coming = _rider.ShockwaveLeft > 0f;
            if (Root.activeSelf != coming) Root.SetActive(coming);
            if (!coming) return;
            var up = _rider.RoadFacing * Vector3.up;
            Root.transform.SetPositionAndRotation(_rider.RoadPoint + up * Lift, _rider.RoadFacing);
            var grown = _look.Seconds > 0f ? 1f - _rider.ShockwaveLeft / _look.Seconds : 1f;
            _growing.localScale = new Vector3(1f, 1f, 1f) * (_look.Radius * Mathf.Lerp(LeastGrown, 1f, grown));
        }
    }
}
