using System;
using Hoverboard.Game.Audio;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hoverboard.Game.UI
{
    /// <summary>Quieter and louder, for the effects and the music. Buttons, as a controller works them best.</summary>
    sealed class VolumeControls
    {
        const float Step = 0.1f;

        readonly SoundSettings _settings;
        readonly Label _effects;
        readonly Label _music;

        internal Button EffectsDown { get; }
        internal Button EffectsUp { get; }
        internal Button MusicDown { get; }
        internal Button MusicUp { get; }
        internal string EffectsText => _effects.text;
        internal string MusicText => _music.text;

        public VolumeControls(VisualElement parent, SoundSettings settings)
        {
            _settings = settings;
            (EffectsDown, _effects, EffectsUp) = Row(parent, "Effects", by => settings.Effects = Moved(settings.Effects, by));
            (MusicDown, _music, MusicUp) = Row(parent, "Music", by => settings.Music = Moved(settings.Music, by));
            // The screens last as long as the settings do.
            settings.Changed += Show;
            Show();
        }

        static float Moved(float from, float by) => Mathf.Round((from + by) / Step) * Step;

        static (Button down, Label value, Button up) Row(VisualElement parent, string name, Action<float> move)
        {
            var row = ScreenParts.Box(parent, "volume");
            ScreenParts.Text(row, name, "volume-name");
            var down = ScreenParts.Button(row, "-", () => move(-Step), "volume-step");
            var value = ScreenParts.Text(row, "", "volume-value");
            var up = ScreenParts.Button(row, "+", () => move(Step), "volume-step");
            return (down, value, up);
        }

        void Show()
        {
            _effects.text = $"{Mathf.RoundToInt(_settings.Effects * 100f)}%";
            _music.text = $"{Mathf.RoundToInt(_settings.Music * 100f)}%";
        }
    }
}
