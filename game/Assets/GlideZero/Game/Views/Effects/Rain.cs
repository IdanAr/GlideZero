using GlideZero.Game.Cameras;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Views
{
    /// <summary>Light rain that falls wherever the camera is: thin see-through streaks, few enough to race by.</summary>
    sealed class Rain : MonoBehaviour
    {
        internal const int MostDrops = 420;
        const float DropsPerSecond = 380f;
        const float Seconds = 1.05f;
        const float FallSpeed = 26f;
        const float Width = 0.03f;
        // In the air between the camera and the road ahead of it.
        const float Ahead = 38f;
        const float Above = 4f;
        static readonly Vector3 Area = new Vector3(50f, 1f, 52f);
        // A camera that moves further than this between two pictures has been put somewhere else.
        const float Jump = 15f;

        Transform _cloud;
        Vector3 _last = Vector3.one * float.MaxValue;

        internal ParticleSystem Particles { get; private set; }

        public static Rain Create(Transform parent, GeneratedAssets assets)
        {
            var rain = TrackShapes.Group(parent, "Rain").gameObject.AddComponent<Rain>();
            rain.Fill(assets);
            return rain;
        }

        void Fill(GeneratedAssets assets)
        {
            _cloud = TrackShapes.Group(transform, "Cloud");
            Particles = _cloud.gameObject.AddComponent<ParticleSystem>();
            Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            // The same rain on every visit, and in every picture of it.
            Particles.useAutoRandomSeed = false;
            Particles.randomSeed = 1;
            var main = Particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = MostDrops;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = Seconds;
            main.startSize = new ParticleSystem.MinMaxCurve(Width * 0.6f, Width);
            main.startSpeed = 0f;
            var emission = Particles.emission;
            emission.rateOverTime = DropsPerSecond;
            var shape = Particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = Area;
            var falling = Particles.velocityOverLifetime;
            falling.enabled = true;
            falling.space = ParticleSystemSimulationSpace.World;
            falling.x = 2f;
            falling.y = -FallSpeed;
            falling.z = 0f;

            var renderer = _cloud.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var paint = ViewMaterials.Hex("#A8D4FF");
            paint.a = 0.28f;
            renderer.sharedMaterial = assets.Own(ViewMaterials.Translucent("Rain", paint));
        }

        void LateUpdate()
        {
            var eye = Camera.main;
            if (eye == null) return;
            // Round a race camera that is far off, the rain would fall out of its picture.
            var at = eye.TryGetComponent<ChaseCamera>(out var chase) && chase.isActiveAndEnabled && chase.Target >= 0
                ? chase.NearEye
                : eye.transform.position;
            Follow(at, eye.transform.forward);
        }

        internal void Follow(Vector3 eye, Vector3 forward)
        {
            forward.y = 0f;
            var ahead = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            _cloud.SetPositionAndRotation(eye + ahead * Ahead + Vector3.up * Above, Quaternion.LookRotation(ahead));
            if ((eye - _last).sqrMagnitude > Jump * Jump)
            {
                Particles.Clear();
                // Raining from the first picture, paused or not.
                Particles.Simulate(Seconds, false, true);
                Particles.Play();
            }
            _last = eye;
        }
    }
}
