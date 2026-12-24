using System;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;

namespace GlideZero.Game.UI
{
    /// <summary>What the menus say about a track and the times on it.</summary>
    static class TrackWords
    {
        public static string Title(TrackDefinition track) => track.DisplayName.ToUpperInvariant();

        /// <summary>Its rider and rules are still the first ones, not the street riders'.</summary>
        public static bool IsOld(TrackDefinition track) => track.Rules == RidingRules.Classic;

        public static string LevelOf(TrackDefinition track) => IsOld(track) ? $"{track.Level}, old version" : track.Level.ToString();

        public static string Facts(TrackDefinition track)
        {
            var jumps = track.Ramps.Count;
            return FormattableString.Invariant($"{track.Laps} laps of {Math.Round(track.LapLength)} m, {jumps} jump{(jumps == 1 ? "" : "s")}");
        }

        public static string Best(TrackDefinition track, MedalStore medals)
        {
            var best = medals.BestTime(track.RecordId);
            if (best == null) return "No time yet";
            var medal = NextGoal.Held(track, medals);
            var time = $"Your best {HudMath.FormatTime(best.Value)}";
            return medal == Medal.None ? time : $"{time}, {medal.ToString().ToLowerInvariant()} medal";
        }
    }
}
