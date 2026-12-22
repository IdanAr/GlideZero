using System;
using System.Collections.Generic;
using System.IO;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Persistence
{
    /// <summary>
    /// The best Time Attack time and medal of each track, kept in a JSON file. Saves go
    /// through a temporary file, so a crash can't leave half a file behind.
    /// </summary>
    public sealed class MedalStore
    {
        [Serializable]
        class Entry
        {
            public string trackId;
            public float bestSeconds;
            public int medal;
        }

        [Serializable]
        class Data
        {
            public List<Entry> entries = new List<Entry>();
        }

        readonly string _path;
        Data _data;

        public MedalStore(string filePath)
        {
            if (string.IsNullOrEmpty(filePath)) throw new ArgumentException("No file path.", nameof(filePath));
            _path = filePath;
            _data = Load();
        }

        public Medal BestMedal(string trackId)
        {
            var entry = Find(trackId);
            return entry == null ? Medal.None : (Medal)entry.medal;
        }

        public float? BestTime(string trackId) => Find(trackId)?.bestSeconds;

        /// <summary>
        /// Keeps the faster time and the better medal, and saves if either changed.
        /// True when the time is a new best.
        /// </summary>
        public bool Record(string trackId, float seconds, Medal medal)
        {
            var entry = Find(trackId);
            var newBest = entry == null || seconds < entry.bestSeconds;
            if (entry == null)
            {
                entry = new Entry { trackId = trackId };
                _data.entries.Add(entry);
            }
            else if (!newBest && (int)medal <= entry.medal)
            {
                return false;
            }

            if (newBest) entry.bestSeconds = seconds;
            entry.medal = Math.Max(entry.medal, (int)medal);
            Save();
            return newBest;
        }

        Entry Find(string trackId)
        {
            foreach (var entry in _data.entries)
                if (entry.trackId == trackId) return entry;
            return null;
        }

        Data Load()
        {
            if (!File.Exists(_path)) return new Data();
            try
            {
                var data = JsonUtility.FromJson<Data>(File.ReadAllText(_path));
                if (data?.entries == null) throw new ArgumentException("No entries.");
                return data;
            }
            catch (ArgumentException e)
            {
                var backup = _path + ".corrupt";
                Debug.LogWarning($"The medal file is corrupt ({e.Message}). It is kept as {backup}.");
                Attempt(() =>
                {
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(_path, backup);
                });
                return new Data();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The medal file could not be read: {e.Message}");
                return new Data();
            }
        }

        void Save() => Attempt(() =>
        {
            var temporary = _path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
            File.WriteAllText(temporary, JsonUtility.ToJson(_data, true));
            if (File.Exists(_path)) File.Replace(temporary, _path, null);
            else File.Move(temporary, _path);
        });

        // A disk that can't be written loses a record, not the game.
        static void Attempt(Action write)
        {
            try
            {
                write();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"The medal file could not be written: {e.Message}");
            }
        }
    }
}
