using System;
using System.Collections.Generic;
using GlideZero.Simulation;

namespace GlideZero.Game.Persistence
{
    /// <summary>
    /// The best Time Attack time and medal of each track, kept in a JSON file.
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

        readonly SafeFile _file;
        readonly Data _data;

        public MedalStore(string filePath)
        {
            _file = new SafeFile(filePath, "medal file");
            _data = _file.Load<Data>(data => data.entries != null);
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
            _file.Save(_data);
            return newBest;
        }

        Entry Find(string trackId)
        {
            foreach (var entry in _data.entries)
                if (entry.trackId == trackId) return entry;
            return null;
        }
    }
}
