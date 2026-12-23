using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Sparks off the tail of a drifting board, once the drift has earned a boost: blue for the
    /// first and orange for the second. Emitted by hand, so that a frame allocates nothing.
    /// </summary>
    sealed class DriftSparks
    {
        const int MaxParticles = 160;
        const float Lifetime = 0.32f;
        const float Back = 0.8f;
        const float GoldenAngle = 2.3999632f;
        const float NightGlow = 1.8f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>By level: sparks a second, and their size and speed.</summary>
        static readonly (float rate, float size, float speed)[] Strengths = { (0f, 0f, 0f), (190f, 0.055f, 10f), (320f, 0.07f, 13f) };

        readonly RiderView _rider;
        readonly Material _material;
        readonly Color[] _colors;
        ParticleSystem.EmitParams _emit;
        float _owed;
        int _count;

        /// <summary>The boost earned so far: 0, 1 or 2.</summary>
        public int Level { get; private set; }
        public Color Color => _colors[Level];
        internal ParticleSystem Particles { get; }

        public DriftSparks(Transform parent, GeneratedAssets assets, RiderView rider, bool night)
        {
            _rider = rider;
            _colors = new[] { Color.clear, ViewMaterials.Hex("#3FD0FF"), ViewMaterials.Hex("#FF8A1C") };
            if (night)
                for (var i = 1; i < _colors.Length; i++) _colors[i] = ViewMaterials.Brighten(_colors[i], NightGlow);

            var go = new GameObject("DriftSparks");
            go.transform.SetParent(parent, false);
            Particles = go.AddComponent<ParticleSystem>();
            Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = Particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.gravityModifier = 1.6f;
            var emission = Particles.emission;
            emission.enabled = false;
            var shape = Particles.shape;
            shape.enabled = false;
            // Each thins to nothing, as a spark burns out.
            var thinning = Particles.sizeOverLifetime;
            thinning.enabled = true;
            thinning.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 3f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _material = assets.Own(ViewMaterials.Unlit("DriftSparks", _colors[1]));
            renderer.sharedMaterial = _material;
            _emit = new ParticleSystem.EmitParams { startLifetime = Lifetime, startColor = Color.white };
            Particles.Play();
        }

        public void SetLevel(int level)
        {
            Level = Mathf.Clamp(level, 0, _colors.Length - 1);
            _owed = 0f;
            // The last few keep their colour as they die.
            if (Level > 0) _material.SetColor(BaseColorId, _colors[Level]);
        }

        /// <summary>Call after the rider has been drawn for the frame.</summary>
        public void Step(float deltaTime)
        {
            if (Level == 0 || deltaTime <= 0f) return;
            var (rate, size, speed) = Strengths[Level];
            var scale = _rider.Scale;
            var facing = _rider.transform.rotation;
            var tail = _rider.RoadPoint + facing * new Vector3(0f, 0.12f, -Back) * scale;
            _owed += rate * deltaTime;
            while (_owed >= 1f)
            {
                _owed -= 1f;
                var turn = ++_count * GoldenAngle;
                var chance = _count * 0.618034f % 1f;
                _emit.startSize = size * scale * (0.6f + 0.8f * chance);
                // In a fan behind the board, and up.
                _emit.position = tail + facing * new Vector3(Mathf.Cos(turn) * 0.22f * scale, 0f, 0f);
                _emit.velocity = facing * new Vector3(Mathf.Sin(turn) * 0.8f, 0.35f + 0.6f * chance, -0.5f - 0.5f * chance) * speed;
                Particles.Emit(_emit, 1);
            }
        }
    }
}
