using System;
using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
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
        const float LeastScale = 0.9f;
        const float MostScale = 1.15f;
        // How far out the water has to be deep enough for what floats.
        const float Afloat = 0.8f;

        public static IReadOnlyList<PropPlacement> Plan(TrackDefinition track, SceneryTheme theme,
            Func<string, (float radius, float height)> sizeOf, uint seed)
        {
            var map = RoadMap.Of(track);
            var water = GroundBuilder.WaterLevel(track);
            var random = new SimRandom(seed);
            var plan = new List<PropPlacement>();
            var taken = new List<(Vector2 at, float radius)>(TrackSigns.Footprints(track));

            foreach (var mark in theme.Landmarks)
            {
                var at = Beside(track, mark.S, mark.Lateral);
                at.y = GroundBuilder.HeightAt(track, at.x, at.z);
                plan.Add(new PropPlacement(mark.PropId, at, FacingRoad(track, mark.S, mark.Lateral), 1f));
                taken.Add((new Vector2(at.x, at.z), sizeOf(mark.PropId).radius));
            }

            foreach (var band in theme.Bands)
            {
                var count = Mathf.RoundToInt(band.Per100Metres * track.LapLength / 100f);
                var last = "";
                for (var i = 0; i < count; i++)
                    for (var attempt = 0; attempt < Tries; attempt++)
                    {
                        var id = band.Props[random.Range(0, band.Props.Length)];
                        var scale = random.Range(LeastScale, MostScale);
                        // Spread evenly along the road, by turns left and right, never quite in step.
                        var s = track.LapLength * (i + random.Range(-0.5f, 1.5f)) / count;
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
                        if (floats ? ground > water - Afloat : ground < water + 0.3f) continue;
                        at.y = floats ? water : ground;
                        if (SightLine.Blocks(track, at, radius, height)) continue;

                        plan.Add(new PropPlacement(id, at, FacingRoad(track, s, lateral) + random.Range(-20f, 20f), scale));
                        taken.Add((new Vector2(at.x, at.z), radius));
                        last = id;
                        break;
                    }
            }
            return plan;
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
        static float FacingRoad(TrackDefinition track, float s, float lateral)
        {
            var frame = track.Main.Sample(s);
            var way = SimToUnity.ToUnity(frame.Right) * -Mathf.Sign(lateral) - SimToUnity.ToUnity(frame.Forward);
            return Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }
    }
}
