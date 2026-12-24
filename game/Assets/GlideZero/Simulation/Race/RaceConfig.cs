using System;
using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>One rider on the grid.</summary>
    public sealed class RiderEntry
    {
        public string Name { get; set; }
        public RiderStats Stats { get; set; }
        public BoardDefinition Board { get; set; }
        /// <summary>Four trick catalog indices, one per trick key.</summary>
        public int[] Loadout { get; set; }
        public bool IsBot { get; set; }
        public BotDifficulty Difficulty { get; set; }
        /// <summary>Which of the track's riders. Only the presentation uses it.</summary>
        public int Outfit { get; set; }
        /// <summary>0 for the outfit's own colours, 1 for its second ones. Only the presentation uses it.</summary>
        public int Colours { get; set; }
    }

    /// <summary>Everything a race is built from. The same config and inputs replay the same race.</summary>
    public sealed class RaceConfig
    {
        const int MinSoloRiders = 2;
        const int MaxSoloRiders = 6;

        public TrackDefinition Track { get; set; }
        public RaceMode Mode { get; set; }
        /// <summary>In grid order: the first rider takes the first slot.</summary>
        public IReadOnlyList<RiderEntry> Riders { get; set; }
        public uint Seed { get; set; }
        public TuningSet Tuning { get; set; }
        public TrickCatalog Tricks { get; set; }

        /// <summary>Throws an ArgumentException that names the first problem found.</summary>
        public void Validate()
        {
            if (Track == null) throw new ArgumentException("The race has no track.", nameof(Track));
            if (Tuning == null) throw new ArgumentException("The race has no tuning set.", nameof(Tuning));
            if (Tricks == null) throw new ArgumentException("The race has no trick catalog.", nameof(Tricks));
            if (Riders == null) throw new ArgumentException("The race has no riders.", nameof(Riders));

            switch (Mode)
            {
                case RaceMode.Solo:
                    if (Riders.Count < MinSoloRiders || Riders.Count > MaxSoloRiders)
                        throw new ArgumentException(
                            $"Solo takes {MinSoloRiders} to {MaxSoloRiders} riders, not {Riders.Count}.",
                            nameof(Riders));
                    break;
                case RaceMode.TimeAttack:
                    if (Riders.Count != 1)
                        throw new ArgumentException(
                            $"Time Attack takes exactly 1 rider, not {Riders.Count}.", nameof(Riders));
                    break;
                default:
                    throw new ArgumentException($"Unknown race mode {Mode}.", nameof(Mode));
            }

            for (var i = 0; i < Riders.Count; i++)
            {
                var rider = Riders[i];
                if (rider == null) throw new ArgumentException($"Rider {i} is null.", nameof(Riders));
                if (rider.Board == null)
                    throw new ArgumentException($"Rider {i} has no board.", nameof(Riders));
                if (!Tricks.ValidateLoadout(rider.Loadout))
                    throw new ArgumentException(
                        $"Rider {i}'s loadout must be four different tricks from the catalog.",
                        nameof(Riders));
                if (Mode == RaceMode.TimeAttack && rider.IsBot)
                    throw new ArgumentException("Time Attack's rider can't be a bot.", nameof(Riders));
            }
        }
    }
}
