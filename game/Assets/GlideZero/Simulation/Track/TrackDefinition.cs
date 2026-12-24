using System;
using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>How hard a track is to ride, whatever the rivals.</summary>
    public enum TrackLevel
    {
        Easy,
        Medium,
        Hard,
    }

    /// <summary>The kind of place a track is in.</summary>
    public enum TrackWorld
    {
        Sky,
        Street,
        Neon,
    }

    /// <summary>
    /// Everything about one race track. Path id 0 is the main path and id k is
    /// Shortcuts[k-1].
    /// </summary>
    public sealed class TrackDefinition
    {
        const float GridColumnOffset = 2.5f;
        const float GridFirstRow = 6f;
        const float GridRowSpacing = 5f;

        public string Id { get; }
        /// <summary>What best times are kept under: a new one when the lap changes, so that old times don't count.</summary>
        public string RecordId { get; }
        public string DisplayName { get; }
        public bool IsNight { get; }
        // For the menus only: neither changes a race.
        public TrackLevel Level { get; }
        public TrackWorld World { get; }
        public TrackPath Main { get; }
        public int Laps { get; }
        public float LapLength => Main.Length;

        public IReadOnlyList<Ramp> Ramps { get; }
        public IReadOnlyList<BoostPad> BoostPads { get; }
        public IReadOnlyList<ItemBoxSlot> ItemBoxes { get; }
        public IReadOnlyList<Shortcut> Shortcuts { get; }
        /// <summary>On the main path. Empty when there are none.</summary>
        public IReadOnlyList<TrackObstacle> Obstacles { get; }

        public RidingRules Rules { get; }

        /// <summary>How big riders and boards are drawn. TuningSet.Street has the room they take up.</summary>
        public float RiderScale => Rules == RidingRules.Street ? 2f : 1f;

        /// <summary>Gold, silver and bronze times, in that order.</summary>
        public float[] MedalSeconds { get; }

        public TrackDefinition(string id, string displayName, bool isNight, TrackPath main, int laps,
            IReadOnlyList<Ramp> ramps, IReadOnlyList<BoostPad> boostPads,
            IReadOnlyList<ItemBoxSlot> itemBoxes, IReadOnlyList<Shortcut> shortcuts,
            float[] medalSeconds, IReadOnlyList<TrackObstacle> obstacles = null,
            RidingRules rules = RidingRules.Classic, string recordId = null, TrackLevel level = TrackLevel.Easy,
            TrackWorld world = TrackWorld.Sky)
        {
            Id = id;
            RecordId = recordId ?? id;
            DisplayName = displayName;
            IsNight = isNight;
            Main = main;
            Laps = laps;
            Ramps = ramps;
            BoostPads = boostPads;
            ItemBoxes = itemBoxes;
            Shortcuts = shortcuts;
            MedalSeconds = medalSeconds;
            Obstacles = obstacles ?? Array.Empty<TrackObstacle>();
            Rules = rules;
            Level = level;
            World = world;
        }

        public TrackFrame SampleRider(int pathId, float s)
        {
            return pathId == 0 ? Main.Sample(s) : Shortcuts[pathId - 1].Path.Sample(s);
        }

        /// <summary>Height of the ramp wedge under a rider. Shortcuts have no ramps.</summary>
        public float GroundHeight(int pathId, float s)
        {
            if (pathId != 0) return 0f;

            s = Main.Wrap(s);
            for (var i = 0; i < Ramps.Count; i++)
            {
                var ramp = Ramps[i];
                if (s < ramp.SStart || s > ramp.SLip) continue;
                return ramp.LipHeight * ((s - ramp.SStart) / (ramp.SLip - ramp.SStart));
            }
            return 0f;
        }

        /// <summary>Metres along the main path from one distance to another, the short way round the lap.</summary>
        public float AlongFrom(float from, float to)
        {
            var along = to - from;
            if (!Main.Closed) return along;
            along = Main.Wrap(along);
            return along > LapLength / 2f ? along - LapLength : along;
        }

        /// <summary>The index of the puddle or ice a board here is on, or -1.</summary>
        public int FlatAt(int pathId, float s, float lateral)
        {
            if (pathId != 0) return -1;
            for (var i = 0; i < Obstacles.Count; i++)
            {
                var o = Obstacles[i];
                if (!o.IsFlat) continue;
                var along = AlongFrom(o.S, s) / o.HalfLength;
                var across = (lateral - o.Lateral) / o.HalfWidth;
                if (along * along + across * across <= 1f) return i;
            }
            return -1;
        }

        /// <summary>The main-path distance, within one lap, that matches s on the given path.</summary>
        public float MainEquivalentS(int pathId, float s)
        {
            if (pathId == 0) return Main.Wrap(s);

            var shortcut = Shortcuts[pathId - 1];
            var span = Main.Wrap(shortcut.ExitS - shortcut.EntryS);
            return Main.Wrap(shortcut.EntryS + s / shortcut.Path.Length * span);
        }

        /// <summary>Starting slot for a rider: two columns, filling rows back from the line.</summary>
        public (float s, float lateral, float distanceBehindLine) GridSlot(int index)
        {
            var lateral = index % 2 == 0 ? -GridColumnOffset : GridColumnOffset;
            var behind = GridFirstRow + GridRowSpacing * (index / 2);
            return (LapLength - behind, lateral, behind);
        }

        /// <summary>The same track with no perks on it.</summary>
        public TrackDefinition WithoutItemBoxes()
        {
            return new TrackDefinition(Id, DisplayName, IsNight, Main, Laps,
                Ramps, BoostPads, new ItemBoxSlot[0], Shortcuts, MedalSeconds, Obstacles, Rules, RecordId, Level, World);
        }

        public TrackDefinition WithLaps(int laps)
        {
            return new TrackDefinition(Id, DisplayName, IsNight, Main, laps,
                Ramps, BoostPads, ItemBoxes, Shortcuts, MedalSeconds, Obstacles, Rules, RecordId, Level, World);
        }
    }
}
