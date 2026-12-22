using System.Globalization;
using Hoverboard.Game.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hoverboard.Game.UI
{
    /// <summary>F3: frame time, frame rate and 1% low over the last five seconds.</summary>
    public sealed class PerfOverlay : MonoBehaviour
    {
        const float WindowSeconds = 5f;
        // Five seconds at 3000 frames a second.
        const int Capacity = 15000;
        // Slow enough to read, and the sort isn't paid for every frame.
        const float RefreshSeconds = 0.25f;

        readonly FrameTimeWindow _window = new FrameTimeWindow(Capacity, WindowSeconds);
        readonly UiKit _ui = new UiKit();
        string _text;
        float _refreshAt;

        public bool IsOpen { get; private set; }

        void Update()
        {
            // Recorded while closed too, so that opening shows a full window.
            _window.Add(Time.unscaledDeltaTime);

            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
            {
                IsOpen = !IsOpen;
                _refreshAt = 0f;
            }

            if (!IsOpen || Time.unscaledTime < _refreshAt) return;
            _refreshAt = Time.unscaledTime + RefreshSeconds;
            var stats = _window.Compute();
            _text = string.Format(CultureInfo.InvariantCulture,
                "{0:0.0} ms   {1:0} fps   1% low {2:0} fps", stats.AverageMs, stats.Fps, stats.OnePercentLowFps);
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            GUI.depth = -20;
            _ui.Begin();
            var area = new Rect(_ui.Width - 540f, _ui.Height - 70f, 520f, 50f);
            _ui.Panel(area);
            _ui.Label(area, _text, 28, TextAnchor.MiddleCenter);
        }

        void OnDestroy() => _ui.Destroy();
    }
}
