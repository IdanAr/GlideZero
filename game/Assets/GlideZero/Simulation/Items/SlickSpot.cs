using System;

namespace GlideZero.Simulation
{
    /// <summary>
    /// Where a slick ends up, so that there is always a way past it: right behind its user, or
    /// as near to there as the road stays open. Where riders land or come off a boost, and on a
    /// shortcut, it lies at the edge.
    /// </summary>
    public static class SlickSpot
    {
        /// <summary>The road that must stay free beside it, measured where the middle of a rider can go.</summary>
        const float OpenRoad = 3f;
        const float EdgeRoom = 1f;
        const float LandingRoom = 60f;
        const float SearchStep = 0.25f;
        /// <summary>Two edges this close are one. Each step across the road is longer, so rounding can never hold it up.</summary>
        const float SameEdge = 0.001f;

        public static float Lateral(TrackDefinition track, TuningSet t, int pathId, float s, float lateral)
        {
            var half = track.SampleRider(pathId, s).HalfWidth;
            var most = half - EdgeRoom;
            var from = pathId != 0 || RidersLandAt(track, s)
                ? (lateral < 0f ? -most : most)
                : Math.Clamp(lateral, -most, most);

            // The nearest place that leaves the road open, else the best there is.
            var best = from;
            var bestOpen = -1f;
            for (var off = 0f; off <= 2f * most; off += SearchStep)
            {
                for (var side = -1; side <= 1; side += 2)
                {
                    var at = Math.Clamp(from + side * off, -most, most);
                    var open = OpenPast(track, t, pathId, s, at, half - t.RiderHalfWidth);
                    if (open >= OpenRoad) return at;
                    if (open <= bestOpen) continue;
                    best = at;
                    bestOpen = open;
                }
            }
            return best;
        }

        static bool RidersLandAt(TrackDefinition track, float s)
        {
            for (var i = 0; i < track.Ramps.Count; i++)
                if (track.Main.Wrap(s - track.Ramps[i].SLip) <= LandingRoom) return true;
            for (var i = 0; i < track.BoostPads.Count; i++)
                if (track.Main.Wrap(s - track.BoostPads[i].S - track.BoostPads[i].Length) <= LandingRoom) return true;
            return false;
        }

        /// <summary>
        /// The widest way past a slick here, at the worst moment of the gate or the barrier beside
        /// it. No two of those stand at the same place, but for a gate's beams, which take turns.
        /// </summary>
        static float OpenPast(TrackDefinition track, TuningSet t, int pathId, float s, float slick, float limit)
        {
            var least = WidestGap(track, t, pathId, s, slick, limit, -1, 0f);
            if (pathId != 0) return least;
            for (var i = 0; i < track.Obstacles.Count; i++)
            {
                var o = track.Obstacles[i];
                if (!o.IsTimed || !IsBeside(track, t, s, in o)) continue;
                for (var way = -1; way <= 1; way++)
                    least = MathF.Min(least, WidestGap(track, t, pathId, s, slick, limit, i, way * o.Travel));
            }
            return least;
        }

        static bool IsBeside(TrackDefinition track, TuningSet t, float s, in TrackObstacle o) =>
            !o.IsFlat && MathF.Abs(track.AlongFrom(s, o.S)) <= o.HalfLength + t.PickupRadius;

        /// <summary>Of the timed obstacles only the one given counts, moved aside by so much.</summary>
        static float WidestGap(TrackDefinition track, TuningSet t, int pathId, float s, float slick, float limit,
            int timed, float moved)
        {
            var widest = 0f;
            var x = -limit;
            while (x < limit)
            {
                // Past everything that covers this place, then on to the next thing.
                var covered = x;
                var end = limit;
                Pass(slick, t.PickupRadius, x, ref covered, ref end);
                for (var i = 0; pathId == 0 && i < track.Obstacles.Count; i++)
                {
                    var o = track.Obstacles[i];
                    if ((o.IsTimed && i != timed) || !IsBeside(track, t, s, in o)) continue;
                    Pass(o.Lateral + (i == timed ? moved : 0f), o.HalfWidth + t.RiderHalfWidth, x, ref covered, ref end);
                }
                if (covered > x)
                {
                    x = covered;
                    continue;
                }
                widest = MathF.Max(widest, end - x);
                x = end;
            }
            return widest;
        }

        static void Pass(float middle, float reach, float x, ref float covered, ref float end)
        {
            if (middle + reach <= x + SameEdge) return;
            if (middle - reach <= x + SameEdge) covered = MathF.Max(covered, middle + reach);
            else end = MathF.Min(end, middle - reach);
        }
    }
}
