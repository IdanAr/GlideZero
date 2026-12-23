using System;
using Hoverboard.Game.Audio;
using UnityEngine.UIElements;

namespace Hoverboard.Game.UI
{
    /// <summary>Over the frozen race.</summary>
    public sealed class Pause
    {
        public event Action ResumePressed;
        public event Action RestartPressed;
        public event Action MenuPressed;

        internal VisualElement Root { get; }
        internal Button ResumeButton { get; }
        internal Button MenuButton { get; }

        internal VolumeControls Volume { get; }

        public Pause(SoundSettings sound)
        {
            Root = new VisualElement { name = "Pause" };
            Root.AddToClassList("screen");
            Root.AddToClassList("pause");
            var panel = ScreenParts.Box(Root, "panel", "pause-panel");
            ScreenParts.Text(panel, "Paused", "heading", "pause-title");
            ResumeButton = ScreenParts.Button(panel, "Resume", () => ResumePressed?.Invoke(), "choice", "pause-go");
            ScreenParts.Button(panel, "Restart", () => RestartPressed?.Invoke(), "choice");
            MenuButton = ScreenParts.Button(panel, "Main menu", () => MenuPressed?.Invoke(), "choice");
            Volume = new VolumeControls(panel, sound);
        }

        internal void GoBack() => ResumePressed?.Invoke();
    }
}
