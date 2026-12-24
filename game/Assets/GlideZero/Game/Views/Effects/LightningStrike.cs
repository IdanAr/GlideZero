using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>Bolts that jump about over a rider who has just been struck.</summary>
    sealed class LightningStrike
    {
        const float Seconds = 0.6f;
        const float Metres = 1.35f;
        const float MiddleUp = 0.35f;
        const float JumpsPerSecond = 20f;

        readonly RiderView _rider;
        float _left;

        public GameObject Root { get; }

        public LightningStrike(Transform parent, LightningBallView.Look look, RiderView rider)
        {
            _rider = rider;
            Root = EffectShapes.Show("LightningStrike", parent, look.Bolts, look.BoltPaint).gameObject;
            Root.SetActive(false);
        }

        public void Play() => _left = Seconds;

        /// <summary>Call after the rider has been drawn for the frame.</summary>
        public void Step(float deltaTime)
        {
            var shown = _left > 0f;
            if (Root.activeSelf != shown) Root.SetActive(shown);
            if (!shown) return;
            _left -= deltaTime;
            var jump = Mathf.Floor(_left * JumpsPerSecond);
            var size = Metres * _rider.Scale * (0.85f + 0.15f * Mathf.Sin(jump * 2.4f));
            Root.transform.SetPositionAndRotation(_rider.transform.position + _rider.transform.up * (MiddleUp * _rider.Scale),
                Quaternion.Euler(jump * 97f, jump * 151f, jump * 43f));
            Root.transform.localScale = Vector3.one * size;
        }
    }
}
