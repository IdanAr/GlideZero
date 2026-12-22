using System;
using UnityEngine;

namespace Hoverboard.Game.UI
{
    /// <summary>Over the frozen race.</summary>
    public sealed class PauseScreen
    {
        public event Action ResumePressed;
        public event Action RestartPressed;
        public event Action MenuPressed;

        public void Draw(UiKit ui)
        {
            var centre = ui.Width / 2f;
            var middle = ui.Height / 2f;
            ui.Panel(new Rect(centre - 280f, middle - 280f, 560f, 560f));
            ui.Label(new Rect(centre - 260f, middle - 250f, 520f, 80f), "Paused", 60, TextAnchor.MiddleCenter);
            if (ui.Button(new Rect(centre - 200f, middle - 130f, 400f, 90f), "Resume  (Enter)", size: 36))
                ResumePressed?.Invoke();
            if (ui.Button(new Rect(centre - 200f, middle, 400f, 90f), "Restart", size: 36))
                RestartPressed?.Invoke();
            if (ui.Button(new Rect(centre - 200f, middle + 130f, 400f, 90f), "Menu", size: 36))
                MenuPressed?.Invoke();
        }
    }
}
