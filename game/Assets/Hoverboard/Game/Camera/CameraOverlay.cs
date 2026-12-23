using Hoverboard.Game.UI;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Cameras
{
    /// <summary>The name of a camera just switched to, in IMGUI over the race.</summary>
    [RequireComponent(typeof(ChaseCamera))]
    public sealed class CameraOverlay : MonoBehaviour
    {
        readonly UiKit _ui = new UiKit();
        ChaseCamera _chase;

        /// <summary>Whether the race screen is up. Unset, the overlay always draws (a smoke run).</summary>
        public System.Func<bool> Visible { get; set; }

        void OnDestroy() => _ui.Destroy();

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_chase == null) _chase = GetComponent<ChaseCamera>();
            if (_chase.Target < 0) return;
            // Menus, pause and results draw their own buttons here: stay off them.
            if (Visible != null && !Visible()) return;

            // Over the race screen, under the tuning panel.
            GUI.depth = -5;
            _ui.Begin();

            var name = _chase.ShownName;
            if (name == null) return;
            var area = new Rect(_ui.Width / 2f - 380f, _ui.Height * 0.36f, 760f, 80f);
            _ui.Panel(area);
            _ui.Label(area, name, 44, TextAnchor.MiddleCenter, UiKit.Accent);
        }
    }
}
