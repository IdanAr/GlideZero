using Hoverboard.Game.Race;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Cameras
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

        Camera _camera;
        float _headingDeg;
        float _startYawDeg;
        Vector3 _follow;
        float _boostBlend;
        RaceSimulation _following;
        BoostStreaks _streaks;
        float _switchedAt = float.NegativeInfinity;

        public RaceRunner Runner { get; set; }
        public ChaseSettings Settings { get; set; } = ChaseSettings.Default;
        public BoostLook Boost { get; set; } = BoostLook.Default;
        public CameraMode Mode { get; private set; } = CameraModes.Default;

        /// <summary>Held: camera C faces backwards. The other cameras ignore it.</summary>
        public bool LookBack { get; set; }

        /// <summary>True while camera C is looking back.</summary>
        public bool LookingBack => Mode == CameraMode.Chase && LookBack;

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
        /// Drops the boost look and takes the streaks off the screen, as when the race being
        /// followed ends: with no race the camera isn't updated, and they would stay frozen.
        /// </summary>
        public void ClearBoost()
        {
            _boostBlend = 0f;
            if (_streaks != null) _streaks.Clear();
        }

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
                ClearBoost();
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
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (_camera == null) _camera = GetComponent<Camera>();
            _camera.fieldOfView = settings.FovDeg;

            // Speed streaks are the player's own: none while watching a bot.
            if (_streaks == null) _streaks = BoostStreaks.Attach(transform);
            var local = Runner.LocalRider >= 0 && target == Runner.LocalRider;
            _streaks.Show(local ? ChaseCameraMath.Ease(_boostBlend) : 0f, dt);
        }
    }
}
