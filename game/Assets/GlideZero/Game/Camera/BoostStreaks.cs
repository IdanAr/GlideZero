using GlideZero.Game.Views;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Cameras
{
    /// <summary>
    /// Speed streaks that rush past the camera while the player boosts. They are particles
    /// in the camera's own space, emitted by hand so that a frame allocates nothing.
    /// </summary>
    public sealed class BoostStreaks : MonoBehaviour
    {
        const int MaxParticles = 300;
        /// <summary>Streaks a second at full boost.</summary>
        const float Rate = 240f;
        /// <summary>Metres ahead of the camera they start, and how fast they come at it.</summary>
        const float Distance = 30f;
        const float Speed = 75f;
        /// <summary>Metres off the line of sight, between these, so they pass round the edges of the view.</summary>
        const float InnerRadius = 6f;
        const float OuterRadius = 13f;
        const float Squash = 0.65f;
        const float Size = 0.07f;
        const float StretchPerSpeed = 0.05f;
        const float GoldenAngle = 2.3999632f;
        static readonly Color StreakColor = new Color(1f, 1f, 1f, 0.5f);

        ParticleSystem _particles;
        ParticleSystem.EmitParams _emit;
        float _owed;
        float _angle;
        float _spread;

        /// <summary>0 to 1, as last shown.</summary>
        public float Intensity { get; private set; }

        internal ParticleSystem Particles => _particles;

        /// <summary>Makes the streaks as a child of the camera.</summary>
        public static BoostStreaks Attach(Transform camera)
        {
            var go = new GameObject("BoostStreaks");
            go.transform.SetParent(camera, false);
            var streaks = go.AddComponent<BoostStreaks>();
            streaks.Build();
            return streaks;
        }

        void Build()
        {
            var assets = gameObject.AddComponent<GeneratedAssets>();
            _particles = gameObject.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = StretchPerSpeed;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = assets.Own(ViewMaterials.Translucent("Streaks", StreakColor));

            _emit = new ParticleSystem.EmitParams
            {
                startLifetime = Distance / Speed,
                startSize = Size,
                startColor = StreakColor,
            };
            _particles.Play();
        }

        /// <summary>Removes every streak on screen and any owed, as when the race being followed ends.</summary>
        public void Clear()
        {
            Intensity = 0f;
            _owed = 0f;
            if (_particles != null) _particles.Clear(true);
        }

        /// <summary>Emits this frame's share of streaks, none at intensity 0.</summary>
        /// <param name="reach">How much further off the view's edges are than a 60° camera's (ChaseCameraMath.Reach).</param>
        public void Show(float intensity, float dt, float reach = 1f)
        {
            Intensity = Mathf.Clamp01(intensity);
            if (Intensity <= 0f || dt <= 0f)
            {
                _owed = 0f;
                return;
            }

            _owed += Rate * Intensity * dt;
            while (_owed >= 1f)
            {
                _owed -= 1f;
                // Spread evenly round the ring and across its width, frame after frame.
                _angle = Mathf.Repeat(_angle + GoldenAngle, 2f * Mathf.PI);
                _spread = Mathf.Repeat(_spread + 0.618034f, 1f);
                var radius = Mathf.Lerp(InnerRadius, OuterRadius, _spread);
                _emit.position = new Vector3(Mathf.Cos(_angle) * radius, Mathf.Sin(_angle) * radius * Squash, Distance * reach);
                _emit.velocity = new Vector3(0f, 0f, -Speed * reach);
                _particles.Emit(_emit, 1);
            }
        }
    }
}
