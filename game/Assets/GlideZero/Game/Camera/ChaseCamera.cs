using System.Collections.Generic;
using GlideZero.Game.Race;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Cameras
{
    /// <summary>
    /// The race camera. It follows the runner's local rider, or the leader when there is
    /// none, after the runner has placed the riders for the frame, in one of three modes
    /// (CameraModes). The mode is kept for as long as the game runs, never saved.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ChaseCamera : MonoBehaviour
    {
        /// <summary>Seconds the new camera's name stays on screen after a switch.</summary>
        public const float NameSeconds = 2f;

        /// <summary>From the rider to the furthest corner of camera A's picture, and a little over.</summary>
        const float ShadowsBeyondMetres = 65f;

        /// <summary>How near another rider's fall has to be to be felt.</summary>
        const float BesideMetres = 7f;
        const float FallShake = 1f;
        const float NearFallShake = 0.4f;
        const float StumbleShake = 0.55f;
        const float ObstacleShake = 0.45f;
        const float ScrapeShake = 0.22f;
        const float WaterShake = 0.4f;
        const float IceShake = 0.25f;

        Camera _camera;
        RaceRunner _runner;
        ImpactFlash _flash;
        float _headingDeg;
        float _startYawDeg;
        Vector3 _follow;
        float _boostBlend;
        RaceSimulation _following;
        BoostStreaks _streaks;
        float _switchedAt = float.NegativeInfinity;

        public RaceRunner Runner
        {
            get => _runner;
            set
            {
                if (_runner != null) _runner.Ticked -= OnEvents;
                _runner = value;
                if (_runner != null) _runner.Ticked += OnEvents;
            }
        }

        internal CameraShake Shake { get; } = new CameraShake();

        internal ImpactFlash Flash
        {
            get
            {
                if (_flash == null) _flash = ImpactFlash.Attach(GetComponent<Camera>());
                return _flash;
            }
        }

        public ChaseSettings Settings { get; set; } = ChaseSettings.Default;
        public BoostLook Boost { get; set; } = BoostLook.Default;
        public CameraMode Mode { get; private set; } = CameraModes.Default;

        /// <summary>Held: cameras B and C face backwards. A ignores it.</summary>
        public bool LookBack { get; set; }

        /// <summary>True while the camera is looking back.</summary>
        public bool LookingBack => Mode != CameraMode.QuarterView && LookBack;

        /// <summary>Where the rain falls round: here, or nearer the road when the camera is far off.</summary>
        internal Vector3 NearEye { get; private set; }

        /// <summary>0 to 1: how far into the boost look the camera is.</summary>
        public float BoostBlend => _boostBlend;

        /// <summary>The rider followed, or -1 with no race.</summary>
        public int Target
        {
            get
            {
                if (Runner == null || Runner.Sim == null) return -1;
                return Runner.LocalRider >= 0 ? Runner.LocalRider : Runner.Sim.Standings[0];
            }
        }

        /// <summary>The name of the camera just switched to, for NameSeconds; otherwise null.</summary>
        public string ShownName =>
            Time.unscaledTime - _switchedAt < NameSeconds ? CameraModes.Name(Mode) : null;

        /// <summary>On to the next camera, its name shown for a moment.</summary>
        public void NextMode() => SetMode(CameraModes.Next(Mode));

        public void SetMode(CameraMode mode)
        {
            Mode = mode;
            _switchedAt = Time.unscaledTime;
            // The quarter view starts over the rider rather than gliding in from elsewhere.
            var target = Target;
            if (target >= 0) _follow = Runner.View(target).transform.position;
        }

        /// <summary>
        /// Drops the boost look and takes the streaks, the flash and the shake off the screen,
        /// as when the race being followed ends: with no race the camera isn't updated, and
        /// they would stay frozen.
        /// </summary>
        public void ClearEffects()
        {
            Shake.Clear();
            if (_flash != null) _flash.Clear();
            _boostBlend = 0f;
            if (_streaks != null) _streaks.Clear();
            ShadowReach.Restore();
        }

        /// <summary>One tick's hits, by the street rules: the player's own, and falls right beside them.</summary>
        internal void OnEvents(IReadOnlyList<SimEvent> events)
        {
            var target = Target;
            if (target < 0 || Runner.Sim.Config.Track.Rules != RidingRules.Street) return;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Rider < 0) continue;
                var own = e.Rider == target;
                switch (e.Type)
                {
                    // A trick that ends on the ground is a fall as well.
                    case SimEventType.Fell:
                    case SimEventType.Crashed:
                        if (!own && Metres(target, e.Rider) > BesideMetres) break;
                        Shake.Add(own ? FallShake : NearFallShake);
                        Flash.TryShow(Time.unscaledTime);
                        break;
                    case SimEventType.Stumbled:
                        if (own) Shake.Add(StumbleShake);
                        break;
                    case SimEventType.ObstacleHit:
                        if (own) Shake.Add(ObstacleShake);
                        break;
                    case SimEventType.HitWater:
                        if (own) Shake.Add(WaterShake);
                        break;
                    case SimEventType.SlidOnIce:
                        if (own) Shake.Add(IceShake);
                        break;
                    case SimEventType.WallHit:
                        if (own && HitEvents.IsScrape(events, i)) Shake.Add(ScrapeShake);
                        break;
                }
            }
        }

        float Metres(int a, int b) => Vector3.Distance(Runner.View(a).transform.position, Runner.View(b).transform.position);

        void OnDisable() => ShadowReach.Restore();

        void OnDestroy() => Runner = null;

        void LateUpdate()
        {
            var target = Target;
            if (target < 0) return;

            var view = Runner.View(target);
            var riderPos = view.transform.position;
            // A new race, so start behind the rider rather than swinging round.
            if (_following != Runner.Sim)
            {
                _following = Runner.Sim;
                _headingDeg = ChaseCameraMath.HeadingOf(view.TrackForward);
                var start = Runner.Sim.Config.Track.Main.Sample(0f).Forward;
                _startYawDeg = ChaseCameraMath.HeadingOf(SimToUnity.ToUnity(start));
                _follow = riderPos;
                // Made now and not at the first fall, where making it could be felt.
                if (Runner.Sim.Config.Track.Rules == RidingRules.Street) Flash.Clear();
                ClearEffects();
            }

            var dt = Time.deltaTime;
            var boost = Boost;
            var boosting = Runner.Sim.Rider(target).BoostActiveTimer > 0f;
            _boostBlend = ChaseCameraMath.BoostBlend(_boostBlend, boosting, dt, in boost);
            var settings = ChaseCameraMath.WithBoost(Mode == CameraMode.Chase ? Settings : CameraModes.Settings(Mode),
                _boostBlend, in boost);

            (Vector3 position, Quaternion rotation) pose;
            if (Mode == CameraMode.QuarterView)
            {
                // Still turned with the track, so that switching back to a chase doesn't swing round.
                ChaseCameraMath.FollowHeading(ref _headingDeg, view.TrackForward, dt, settings.HeadingLerpPer60Hz);
                pose = ChaseCameraMath.QuarterView(riderPos, ref _follow, _startYawDeg, dt, in settings,
                    CameraModes.QuarterFollowPer60Hz);
            }
            else
            {
                pose = ChaseCameraMath.Compute(riderPos, view.TrackForward, ref _headingDeg, dt, in settings,
                    LookingBack);
                _follow = riderPos;
            }
            // By the real clock, so that both also end while the race is paused.
            var now = Time.unscaledTime;
            transform.SetPositionAndRotation(pose.position + pose.rotation * Shake.Offset(now), pose.rotation);
            if (_camera == null) _camera = GetComponent<Camera>();
            _camera.fieldOfView = settings.FovDeg;
            var distance = new Vector2(settings.Back + settings.LookAhead, settings.Up).magnitude;
            NearEye = ChaseCameraMath.NearEye(transform.position, pose.rotation, distance, settings.FovDeg);
            if (Mode == CameraMode.QuarterView) ShadowReach.AtLeast(distance + ShadowsBeyondMetres);
            else ShadowReach.Restore();
            if (_flash != null) _flash.Draw(now);

            // Speed streaks are the player's own: none while watching a bot.
            if (_streaks == null) _streaks = BoostStreaks.Attach(transform);
            var local = Runner.LocalRider >= 0 && target == Runner.LocalRider;
            _streaks.Show(local ? ChaseCameraMath.Ease(_boostBlend) : 0f, dt,
                ChaseCameraMath.Reach(CameraModes.Settings(Mode).FovDeg));
        }
    }
}
