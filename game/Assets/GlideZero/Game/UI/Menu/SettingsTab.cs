using System;
using GlideZero.Game.Audio;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>Volumes, the controls, and the way out of the game.</summary>
    public sealed class SettingsTab : HubPage
    {
        readonly VisualElement _asking;

        internal event Action QuitPressed;
        /// <summary>The question came up or went away.</summary>
        internal event Action Changed;

        internal VolumeControls Volume { get; }
        internal Button QuitButton { get; }
        internal Button StayButton { get; }
        internal bool Asking { get; private set; }

        internal override Button Default => Asking ? StayButton : _left ? QuitButton : Volume.EffectsDown;
        // Said no: back to where the question was asked.
        bool _left;

        internal SettingsTab(SoundSettings sound) : base("Settings")
        {
            var volume = ScreenParts.Box(Root, "panel", "settings-sound");
            ScreenParts.Text(volume, "SOUND", "heading");
            Volume = new VolumeControls(volume, sound);

            var game = ScreenParts.Box(Root, "panel", "settings-game");
            ScreenParts.Text(game, "GAME", "heading");
            QuitButton = ScreenParts.Button(game, "Quit the game", AskToQuit, "chip");
            _asking = ScreenParts.Box(game);
            ScreenParts.Text(_asking, "QUIT THE GAME?", "accent", "settings-ask");
            var answers = ScreenParts.Box(_asking, "row");
            StayButton = ScreenParts.Button(answers, "Stay", () => Ask(false), "chip", "share");
            ScreenParts.Button(answers, "Quit", () => QuitPressed?.Invoke(), "chip", "share");

            var controls = ScreenParts.Box(Root, "panel", "settings-controls");
            ScreenParts.Text(controls, "CONTROLS", "heading");
            var names = ScreenParts.Box(controls, "control-line");
            foreach (var (name, place) in new[] { ("", "control-action"), ("Keyboard", "control-key"), ("Controller", "control-key") })
                ScreenParts.Text(names, name, "quiet-text", place);
            foreach (var (action, key, pad) in ControlNames.All)
            {
                var line = ScreenParts.Box(controls, "control-line");
                ScreenParts.Text(line, action, "control-action");
                ScreenParts.Text(line, key, "control-key");
                ScreenParts.Text(line, pad, "control-key");
            }
            Refresh();
        }

        internal override void Refresh()
        {
            Show(false);
            _left = false;
        }

        internal void AskToQuit() => Ask(true);

        internal override bool GoBack()
        {
            if (!Asking) return false;
            Show(false);
            return true;
        }

        void Ask(bool asking)
        {
            Show(asking);
            Changed?.Invoke();
        }

        void Show(bool asking)
        {
            Asking = asking;
            _left = true;
            QuitButton.style.display = asking ? DisplayStyle.None : DisplayStyle.Flex;
            _asking.style.display = asking ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
