using Hoverboard.Game.Race;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Cameras
{
    /// <summary>
    /// The high chase camera. It follows the runner's local rider, or the leader when
    /// there is none, after the runner has placed the riders for the frame.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ChaseCamera : MonoBehaviour
    {
        Camera _camera;
        float _headingDeg;
        float _boostBlend;
        RaceSimulation _following;
        BoostStreaks _streaks;

        public RaceRunner Runner { get; set; }
        public ChaseSettings Settings { get; set; } = ChaseSettings.Default;
        public BoostLook Boost { get; set; } = BoostLook.Default;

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
            // A new race, so start behind the rider rather than swinging round.
            if (_following != Runner.Sim)
            {
                _following = Runner.Sim;
                _headingDeg = ChaseCameraMath.HeadingOf(view.TrackForward);
                ClearBoost();
            }

            var boost = Boost;
            var boosting = Runner.Sim.Rider(target).BoostActiveTimer > 0f;
            _boostBlend = ChaseCameraMath.BoostBlend(_boostBlend, boosting, Time.deltaTime, in boost);
            var settings = ChaseCameraMath.WithBoost(Settings, _boostBlend, in boost);

            var (position, rotation) = ChaseCameraMath.Compute(view.transform.position, view.TrackForward,
                ref _headingDeg, Time.deltaTime, in settings);
            transform.SetPositionAndRotation(position, rotation);
            if (_camera == null) _camera = GetComponent<Camera>();
            _camera.fieldOfView = settings.FovDeg;

            // Speed streaks are the player's own: none while watching a bot.
            if (_streaks == null) _streaks = BoostStreaks.Attach(transform);
            var local = Runner.LocalRider >= 0 && target == Runner.LocalRider;
            _streaks.Show(local ? ChaseCameraMath.Ease(_boostBlend) : 0f, Time.deltaTime);
        }
    }
}
