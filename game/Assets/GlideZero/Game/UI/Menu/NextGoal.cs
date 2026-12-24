using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;

namespace GlideZero.Game.UI
{
    /// <summary>The nearest medal the player doesn't have yet.</summary>
    public static class NextGoal
    {
        const int Best = (int)Medal.Gold;

        /// <summary>
        /// The medal whose time is nearest to a best time, in percent; without a time to
        /// better, bronze on the easiest track not ridden yet. Null once all are gold.
        /// </summary>
        public static (TrackDefinition track, Medal medal, float seconds, float? best)? For(
            IReadOnlyList<TrackDefinition> tracks, MedalStore medals)
        {
            (TrackDefinition, Medal, float, float?)? nearest = null;
            var least = float.MaxValue;
            foreach (var track in tracks)
            {
                var best = medals.BestTime(track.RecordId);
                var next = Next(track, medals);
                if (best == null || next == null) continue;
                var away = best.Value / next.Value.seconds;
                if (away >= least) continue;
                least = away;
                nearest = (track, next.Value.medal, next.Value.seconds, best);
            }
            if (nearest != null) return nearest;

            var unridden = tracks.Where(track => medals.BestTime(track.RecordId) == null).OrderBy(track => track.Level).FirstOrDefault();
            if (unridden == null) return null;
            var first = Next(unridden, medals).Value;
            return (unridden, first.medal, first.seconds, null);
        }

        /// <summary>The next better medal on a track and its time; null after gold.</summary>
        public static (Medal medal, float seconds)? Next(TrackDefinition track, MedalStore medals)
        {
            var reached = (int)Held(track, medals);
            return reached >= Best ? ((Medal, float)?)null : ((Medal)(reached + 1), track.MedalSeconds[Best - 1 - reached]);
        }

        /// <summary>Medals reached, counting one for each of bronze, silver and gold, and how many there are.</summary>
        public static (int reached, int of) Count(IReadOnlyList<TrackDefinition> tracks, MedalStore medals) =>
            (tracks.Sum(track => (int)Held(track, medals)), tracks.Count * Best);

        /// <summary>The medal kept, or a better one its time would earn now: a track's medal times can change.</summary>
        public static Medal Held(TrackDefinition track, MedalStore medals)
        {
            var best = medals.BestTime(track.RecordId);
            var worth = best == null ? Medal.None : MedalRules.Evaluate(best.Value, track.MedalSeconds);
            return (Medal)Math.Max((int)medals.BestMedal(track.RecordId), (int)worth);
        }

        /// <summary>
        /// How much of the way to a medal a best time has come: 0 at the time of the medal before
        /// it, or at a time a quarter slower for bronze, and 1 at its own.
        /// </summary>
        public static float Progress(TrackDefinition track, Medal medal, float? best)
        {
            if (best == null) return 0f;
            var target = track.MedalSeconds[Best - (int)medal];
            var from = medal == Medal.Bronze ? target * 1.25f : track.MedalSeconds[Best - (int)medal + 1];
            return Math.Max(0f, Math.Min((from - best.Value) / (from - target), 1f));
        }
    }
}
