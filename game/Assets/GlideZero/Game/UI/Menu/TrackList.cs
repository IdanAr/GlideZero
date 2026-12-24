using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Simulation;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// The row of tracks to choose from, for three or for fifty: which are shown, which one is
    /// chosen, and how far the row is scrolled. The chosen one is always shown, and wholly in
    /// view when it was chosen.
    /// </summary>
    public sealed class TrackList
    {
        public const float CardWidth = 240f;
        const float Gap = 16f;
        /// <summary>More tracks than this get filters.</summary>
        const int MostWithoutFilters = 6;

        readonly float _room;

        /// <param name="room">Layout units the row has across.</param>
        public TrackList(IReadOnlyList<TrackDefinition> all, float room)
        {
            All = Shown = all;
            _room = room;
            Choose(all[0]);
        }

        public IReadOnlyList<TrackDefinition> All { get; }
        public IReadOnlyList<TrackDefinition> Shown { get; private set; }
        public TrackDefinition Chosen { get; private set; }
        public TrackWorld? World { get; private set; }
        public TrackLevel? Level { get; private set; }
        public float Offset { get; private set; }

        public bool HasFilters => All.Count > MostWithoutFilters;
        public float ShareInView => Math.Min(1f, _room / Width);
        /// <summary>How far along the row the view is: 0 at its start and 1 at its end.</summary>
        public float ShareScrolled => Most <= 0f ? 0f : Offset / Most;

        float Width => Place(Shown.Count) - Gap;
        float Most => Math.Max(0f, Width - _room);

        /// <summary>Where a card begins, before scrolling.</summary>
        public float Place(int index) => index * (CardWidth + Gap);

        public void Choose(TrackDefinition track)
        {
            var index = IndexOf(track);
            if (index < 0) throw new ArgumentException($"{track.Id} is not in the row.", nameof(track));
            Chosen = track;
            // As little as it takes to have it wholly in view.
            Offset = Math.Max(Place(index) + CardWidth - _room, Math.Min(Offset, Place(index)));
            Scroll(0f);
        }

        /// <summary>The next one along, stopping at the ends.</summary>
        public void Step(int by) => Choose(Shown[Math.Max(0, Math.Min(IndexOf(Chosen) + by, Shown.Count - 1))]);

        public void Scroll(float by) => Offset = Math.Max(0f, Math.Min(Offset + by, Most));

        /// <summary>Only that world; null for all. A level that has no track there is let go.</summary>
        public void Filter(TrackWorld? world)
        {
            World = world;
            if (!All.Any(Fits)) Level = null;
            Refill();
        }

        /// <summary>Only that level; null for all. A world that has no track of it is let go.</summary>
        public void Filter(TrackLevel? level)
        {
            Level = level;
            if (!All.Any(Fits)) World = null;
            Refill();
        }

        bool Fits(TrackDefinition track) => (World == null || track.World == World) && (Level == null || track.Level == Level);

        void Refill()
        {
            var fitting = All.Where(Fits).ToArray();
            // Not one track of that kind: as if it hadn't been asked for.
            if (fitting.Length == 0)
            {
                (World, Level) = (null, null);
                fitting = All.ToArray();
            }
            Shown = fitting;
            Offset = 0f;
            Choose(IndexOf(Chosen) >= 0 ? Chosen : Shown[0]);
        }

        int IndexOf(TrackDefinition track)
        {
            for (var i = 0; i < Shown.Count; i++)
                if (Shown[i] == track) return i;
            return -1;
        }
    }
}
