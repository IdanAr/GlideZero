using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Hoverboard.Game.Audio
{
    /// <summary>
    /// How loud the effects and the music are, 0 to 1, kept in a JSON file. A file that can't
    /// be read or written costs the player their settings, never the game.
    /// </summary>
    public sealed class SoundSettings
    {
        const float DefaultEffects = 0.8f;
        const float DefaultMusic = 0.5f;

        [Serializable]
        class Data
        {
            // As text: Unity reads anything that isn't a number as 0, which would be silence.
            public string effects;
            public string music;
        }

        readonly string _path;
        float _effects = DefaultEffects;
        float _music = DefaultMusic;

        /// <summary>Raised after either has changed.</summary>
        public event Action Changed;

        public SoundSettings(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentException("No file path.", nameof(filePath));
            _path = filePath;
            Load();
        }

        public float Effects
        {
            get => _effects;
            set => Set(ref _effects, value);
        }

        public float Music
        {
            get => _music;
            set => Set(ref _music, value);
        }

        void Set(ref float setting, float value)
        {
            value = Mathf.Clamp01(value);
            if (setting == value) return;
            setting = value;
            Save();
            Changed?.Invoke();
        }

        void Load()
        {
            try
            {
                if (!File.Exists(_path)) return;
                var data = JsonUtility.FromJson<Data>(File.ReadAllText(_path));
                if (data == null) return;
                _effects = Read(data.effects, DefaultEffects);
                _music = Read(data.music, DefaultMusic);
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The sound settings could not be read: {e.Message}. The usual ones are used.");
            }
        }

        static float Read(string text, float usual) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && !float.IsNaN(value)
                ? Mathf.Clamp01(value)
                : usual;

        static string Write(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
                File.WriteAllText(_path, JsonUtility.ToJson(new Data { effects = Write(_effects), music = Write(_music) }));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The sound settings could not be written: {e.Message}");
            }
        }
    }
}
