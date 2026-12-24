using System;
using System.Collections.Generic;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Views
{
    readonly struct PropPlacement : IEquatable<PropPlacement>
    {
        public readonly string PropId;
        public readonly Vector3 Position;
        public readonly float YawDeg;
        public readonly float Scale;

        public PropPlacement(string propId, Vector3 position, float yawDeg, float scale)
        {
            PropId = propId;
            Position = position;
            YawDeg = yawDeg;
            Scale = scale;
        }

        public bool Equals(PropPlacement other) => PropId == other.PropId && Position == other.Position
            && YawDeg == other.YawDeg && Scale == other.Scale;

        public override bool Equals(object other) => other is PropPlacement placement && Equals(placement);

        public override int GetHashCode() => HashCode.Combine(PropId, Position, YawDeg, Scale);
    }

    /// <summary>
    /// Decides what stands where: clear of every road, out of the race camera's sight lines and
    /// out of each other. The same seed gives the same plan.
    /// </summary>
    static class SceneryPlanner
    {
        public const float WallThickness = 0.8f;
        const float RoadClearance = 1.5f;
        const float Gap = 0.3f;
        const int Tries = 24;
        // At most this many alike in any stretch this long, counting what stands this close to the road.
        const int MostAlike = 3;
        const float VarietyStretch = 52f;
        const float VarietyReach = 26f;
        const float LeastScale = 0.9f;
        const float MostScale = 1.15f;
        // How far out the water has to be deep enough for what floats.
        const float Afloat = 0.8f;
        // What stands on land keeps this far from the shore, and this far above the water.
        const float ShoreGap = 1f;
        const float ShoreHeight = 0.3f;

        public static IReadOnlyList<PropPlacement> Plan(TrackDefinition track, SceneryTheme theme,
            Func<string, (float radius, float height)> sizeOf, uint seed)
        {
            var map = RoadMap.Of(track);
            var water = GroundBuilder.WaterLevel(track);
            var random = new SimRandom(seed);
            var plan = new List<PropPlacement>();
            var taken = new List<(Vector2 at, float radius)>(TrackSigns.Footprints(track));
            taken.AddRange(ObstacleView.Landings(track));
            if (theme == SceneryThemes.Alley) taken.AddRange(AlleyWalls.Footprints(track));
            if (theme == SceneryThemes.City) taken.AddRange(CityWalls.Footprints(track));

            foreach (var mark in theme.Landmarks)
            {
                var at = Beside(track, mark.S, mark.Lateral);
                at.y = GroundBuilder.HeightAt(track, at.x, at.z);
                plan.Add(new PropPlacement(mark.PropId, at, FacingRoad(track, mark.S, mark.Lateral), 1f));
                taken.Add((new Vector2(at.x, at.z), sizeOf(mark.PropId).radius));
            }

            var along = new Dictionary<string, List<float>>();
            for (var b = 0; b < SceneryTheme.Bands.Count; b++)
            {
                var band = SceneryTheme.Bands[b];
                var count = Mathf.RoundToInt(band.Per100Metres * track.LapLength / 100f);
                var last = "";
                for (var i = 0; i < count; i++)
                    for (var attempt = 0; attempt < Tries; attempt++)
                    {
                        // Spread evenly along the road, by turns left and right, never quite in step.
                        var s = Mathf.Repeat(track.LapLength * (i + random.Range(-0.5f, 1.5f)) / count, track.LapLength);
                        var choice = theme.ZoneAt(s, track.LapLength).Props[b];
                        var id = choice[random.Range(0, choice.Length)];
                        var scale = random.Range(LeastScale, MostScale);
                        var side = i % 2 == 0 ? -1f : 1f;
                        var (radius, height) = sizeOf(id);
                        radius *= scale;
                        height *= scale;
                        var lateral = side * (track.Main.Sample(s).HalfWidth + WallThickness + random.Range(band.From, band.To));
                        if (id == last && attempt < Tries / 2) continue;

                        var at = Beside(track, s, lateral);
                        if (map.Beyond(at.x, at.z) < radius + RoadClearance) continue;
                        if (Overlaps(taken, at, radius)) continue;
                        var ground = GroundBuilder.HeightAt(track, at.x, at.z);
                        var floats = theme.Prop(id).Floats;
                        if (floats ? ground > water - Afloat : !Dry(track, at, radius + ShoreGap, water)) continue;
                        at.y = floats ? water : ground;
                        if (SightLine.Blocks(track, at, radius, height)) continue;
                        if (theme.KeepsRoadAheadInView && at.y + height > SightLine.HighestTop(track, at, radius)) continue;

                        // On the inside of a bend it can stand beside another part of the road.
                        var place = map.Main.Nearest(at.x, at.z);
                        if (!along.TryGetValue(id, out var same)) along.Add(id, same = new List<float>());
                        if (place.Beyond <= VarietyReach)
                        {
                            if (TooMany(same, place.S, track.LapLength)) continue;
                            same.Add(place.S);
                        }

                        plan.Add(new PropPlacement(id, at, FacingRoad(track, s, lateral) + random.Range(-20f, 20f), scale));
                        taken.Add((new Vector2(at.x, at.z), radius));
                        last = id;
                        break;
                    }
            }
            // Taken out at the end, so that everything else stands where it did.
            var hiddenPerMetreUp = SightLine.HiddenFromQuarterPerMetreUp(track);
            plan.RemoveAll(prop => SightLine.HidesRoadFromQuarter(map, hiddenPerMetreUp, prop.Position, sizeOf(prop.PropId).height * prop.Scale));
            return plan;
        }

        internal static bool Dry(TrackDefinition track, Vector3 at, float reach, float water)
        {
            for (var x = -1; x <= 1; x++)
                for (var z = -1; z <= 1; z++)
                    if (GroundBuilder.HeightAt(track, at.x + x * reach, at.z + z * reach) < water + ShoreHeight) return false;
            return true;
        }

        /// <summary>Whether one more here would make four of the same within any one stretch.</summary>
        static bool TooMany(List<float> same, float s, float lapLength)
        {
            var near = new List<float> { 0f };
            foreach (var other in same)
            {
                var away = Mathf.Repeat(other - s + lapLength * 0.5f, lapLength) - lapLength * 0.5f;
                if (Mathf.Abs(away) < VarietyStretch) near.Add(away);
            }
            near.Sort();
            for (var i = MostAlike; i < near.Count; i++)
                if (near[i] - near[i - MostAlike] < VarietyStretch) return true;
            return false;
        }

        static bool Overlaps(List<(Vector2 at, float radius)> taken, Vector3 at, float radius)
        {
            foreach (var (other, otherRadius) in taken)
            {
                var room = radius + otherRadius + Gap;
                if ((other - new Vector2(at.x, at.z)).sqrMagnitude < room * room) return true;
            }
            return false;
        }

        static Vector3 Beside(TrackDefinition track, float s, float lateral) => TrackShapes.Point(track.Main, s, lateral);

        /// <summary>The way a prop's front looks: at the road, and a little at the riders coming.</summary>
        internal static float FacingRoad(TrackDefinition track, float s, float lateral)
        {
            var frame = track.Main.Sample(s);
            var way = SimToUnity.ToUnity(frame.Right) * -Mathf.Sign(lateral) - SimToUnity.ToUnity(frame.Forward);
            return Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }
    }
}
