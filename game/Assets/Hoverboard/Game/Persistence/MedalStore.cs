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
        // The file is there but couldn't be read: saving would replace it with what little
        // is known now, so nothing is saved until the game starts again.
        bool _readFailed;
        bool _warnedNotSaved;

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
                KeepCorrupt(e.Message);
                return new Data();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _readFailed = true;
                Debug.LogWarning($"The medal file could not be read: {e.Message}. No records are saved until the game restarts.");
                return new Data();
            }
        }

        /// <summary>Moves a corrupt file aside, so that a new one can start.</summary>
        void KeepCorrupt(string reason)
        {
            var backup = _path + ".corrupt";
            try
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Move(_path, backup);
                Debug.LogWarning($"The medal file is corrupt ({reason}). It is kept as {backup}.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Left where it is, so a save must not overwrite it either.
                _readFailed = true;
                Debug.LogWarning($"The medal file is corrupt ({reason}) and could not be moved aside: {e.Message}. "
                    + "No records are saved until the game restarts.");
            }
        }

        void Save()
        {
            if (_readFailed)
            {
                if (!_warnedNotSaved)
                    Debug.LogWarning("The record is not saved: the medal file could not be read, so it is left alone.");
                _warnedNotSaved = true;
                return;
            }
            Attempt(Write);
        }

        void Write()
        {
            var temporary = _path + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path)));
            File.WriteAllText(temporary, JsonUtility.ToJson(_data, true));
            if (File.Exists(_path)) File.Replace(temporary, _path, null);
            else File.Move(temporary, _path);
        }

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
