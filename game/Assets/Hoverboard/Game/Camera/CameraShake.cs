using UnityEngine;

namespace Hoverboard.Game.Cameras
{
    /// <summary>How far a hit throws the camera: at most MaxMetres, and still again after Seconds.</summary>
    public sealed class CameraShake
    {
        internal const float MaxMetres = 0.35f;
        internal const float Seconds = 0.4f;
        const float SidewaysRate = 71f;
        const float UpwardsRate = 93f;

        float _strength;
        float _since;
        float _waiting;

        /// <summary>A knock from 0 to 1. It starts when the camera is next placed.</summary>
        public void Add(float strength) => _waiting = Mathf.Max(_waiting, Mathf.Clamp01(strength));

        /// <summary>Across and up the picture, in metres.</summary>
        public Vector3 Offset(float time)
        {
            if (_waiting > 0f)
            {
                // A small knock doesn't cut a big one short.
                if (_waiting >= Left(time))
                {
                    _strength = _waiting;
                    _since = time;
                }
                _waiting = 0f;
            }
            var size = MaxMetres * Left(time);
            if (size <= 0f) return Vector3.zero;
            var t = time - _since;
            // Full to the side at once, so that a hit is felt in its first frame.
            return new Vector3(Mathf.Cos(t * SidewaysRate) * 0.8f, Mathf.Sin(t * UpwardsRate) * 0.6f, 0f) * size;
        }

        public void Clear() => _strength = _waiting = 0f;

        float Left(float time)
        {
            var through = (time - _since) / Seconds;
            // The last sliver could not be seen anyway.
            return _strength <= 0f || through >= 0.999f ? 0f : _strength * (1f - through) * (1f - through);
        }
    }
}
