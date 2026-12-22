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
        RaceSimulation _following;

        public RaceRunner Runner { get; set; }
        public ChaseSettings Settings { get; set; } = ChaseSettings.Default;

        /// <summary>The rider followed, or -1 with no race.</summary>
        public int Target
        {
            get
            {
                if (Runner == null || Runner.Sim == null) return -1;
                return Runner.LocalRider >= 0 ? Runner.LocalRider : Runner.Sim.Standings[0];
            }
        }

        void LateUpdate()
        {
            var target = Target;
            if (target < 0) return;

            var view = Runner.View(target);
            var settings = Settings;
            // A new race, so start behind the rider rather than swinging round.
            if (_following != Runner.Sim)
            {
                _following = Runner.Sim;
                _headingDeg = ChaseCameraMath.HeadingOf(view.TrackForward);
            }

            var (position, rotation) = ChaseCameraMath.Compute(view.transform.position, view.TrackForward,
                ref _headingDeg, Time.deltaTime, in settings);
            transform.SetPositionAndRotation(position, rotation);
            if (_camera == null) _camera = GetComponent<Camera>();
            _camera.fieldOfView = settings.FovDeg;
        }
    }
}
