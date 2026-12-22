using Hoverboard.Game.UI;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Cameras
{
    /// <summary>
    /// What the camera adds to the screen: the name of a camera just switched to, and with
    /// cameras B and C, a marker low on the screen for each of the two nearest riders close
    /// behind that is out of view, an arrow in their colour over their distance. IMGUI over the
    /// race, drawn without allocating.
    /// </summary>
    [RequireComponent(typeof(ChaseCamera))]
    public sealed class CameraOverlay : MonoBehaviour
    {
        const float ArrowWidth = 40f;
        const float ArrowHeight = 24f;
        const int ArrowRows = 6;
        /// <summary>Layout units up from the bottom edge: above the boost bar and the item line.</summary>
        const float MarkerRise = 200f;
        const float ScreenMargin = 60f;
        /// <summary>Markers closer than this across stack upward, a row each.</summary>
        const float MarkerSpacing = 110f;
        const float RowHeight = 62f;

        /// <summary>"0 m" to RearMarkerMath.Range, made once.</summary>
        static readonly string[] Metres = MakeMetres();

        static readonly Color Shadow = new Color(0f, 0f, 0f, 0.75f);

        readonly UiKit _ui = new UiKit();
        ChaseCamera _chase;
        Camera _camera;
        // The nearest riders behind this frame.
        readonly int[] _nearest = new int[RearMarkerMath.MaxMarkers];
        readonly float[] _gaps = new float[RearMarkerMath.MaxMarkers];
        // This frame's markers so far, to stack those that would overlap.
        readonly float[] _placedX = new float[RearMarkerMath.MaxMarkers];
        readonly int[] _placedRow = new int[RearMarkerMath.MaxMarkers];

        /// <summary>Whether the race screen is up. Unset, the overlay always draws (a smoke run).</summary>
        public System.Func<bool> Visible { get; set; }

        static string[] MakeMetres()
        {
            var metres = new string[(int)RearMarkerMath.Range + 1];
            for (var m = 0; m < metres.Length; m++) metres[m] = m + " m";
            return metres;
        }

        void OnDestroy() => _ui.Destroy();

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_chase == null) _chase = GetComponent<ChaseCamera>();
            if (_camera == null) _camera = GetComponent<Camera>();
            var target = _chase.Target;
            if (target < 0) return;
            // Menus, pause and results draw their own buttons here: stay off them.
            if (Visible != null && !Visible()) return;

            // Over the race screen, under the tuning panel.
            GUI.depth = -5;
            _ui.Begin();
            if (RearMarkerMath.Shown(_chase.Mode, _chase.LookingBack)) DrawMarkers(target);

            var name = _chase.ShownName;
            if (name == null) return;
            var area = new Rect(_ui.Width / 2f - 380f, _ui.Height * 0.36f, 760f, 80f);
            _ui.Panel(area);
            _ui.Label(area, name, 44, TextAnchor.MiddleCenter, UiKit.Accent);
        }

        void DrawMarkers(int target)
        {
            var runner = _chase.Runner;
            var sim = runner.Sim;
            var mine = sim.Rider(target).Progress;
            var count = 0;
            for (var i = 0; i < sim.RiderCount; i++)
            {
                if (i == target) continue;
                ref readonly var other = ref sim.Rider(i);
                if (other.FinishTick >= 0) continue;
                if (RearMarkerMath.Behind(mine, other.Progress, out var gap))
                    RearMarkerMath.Keep(i, gap, _nearest, _gaps, ref count);
            }

            var placed = 0;
            for (var n = 0; n < count; n++)
            {
                var i = _nearest[n];
                var metres = _gaps[n];
                var view = runner.View(i);
                // A rider the player can already see needs no marker on top of them.
                if (RearMarkerMath.OnScreen(_camera.WorldToViewportPoint(view.transform.position))) continue;
                var local = transform.InverseTransformPoint(view.transform.position);
                var x = Mathf.Lerp(ScreenMargin, _ui.Width - ScreenMargin, RearMarkerMath.ScreenX(local));
                var row = RearMarkerMath.Row(x, _placedX, _placedRow, placed, MarkerSpacing);
                _placedX[placed] = x;
                _placedRow[placed] = row;
                placed++;
                var y = _ui.Height - MarkerRise - row * RowHeight;
                Arrow(x, y, ArrowWidth + 8f, ArrowHeight + 6f, Shadow);
                Arrow(x, y + 2f, ArrowWidth, ArrowHeight, view.BodyColor);
                var text = Metres[Mathf.Clamp(Mathf.RoundToInt(metres), 0, Metres.Length - 1)];
                var label = new Rect(x - 60f, y + ArrowHeight + 4f, 120f, 30f);
                _ui.Label(new Rect(label.x + 2f, label.y + 2f, label.width, label.height), text, 24,
                    TextAnchor.UpperCenter, Shadow);
                _ui.Label(label, text, 24, TextAnchor.UpperCenter);
            }
        }

        /// <summary>A triangle pointing down, its top edge centred on x at y, in strips.</summary>
        void Arrow(float x, float y, float width, float height, Color color)
        {
            var row = height / ArrowRows;
            for (var k = 0; k < ArrowRows; k++)
            {
                var w = width * (1f - (k + 0.5f) / ArrowRows);
                _ui.Fill(new Rect(x - w / 2f, y + k * row, w, row + 0.5f), color);
            }
        }
    }
}
