using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>The row of tracks, for as many as there will ever be, and the map of each.</summary>
    public class TrackListTests
    {
        const float Room = 1776f;
        static readonly TrackWorld?[] Worlds = { null, TrackWorld.Sky, TrackWorld.Street, TrackWorld.Neon };
        static readonly TrackLevel?[] Levels = { null, TrackLevel.Easy, TrackLevel.Medium, TrackLevel.Hard };

        /// <summary>Every world and level in turn, but no easy one in Neon.</summary>
        internal static TrackDefinition[] MadeUp(int count)
        {
            var like = TrackLibrary.BackAlleys();
            return Enumerable.Range(0, count).Select(i =>
            {
                var world = (TrackWorld)(i % 3);
                var level = (TrackLevel)(i / 3 % 3);
                if (world == TrackWorld.Neon && level == TrackLevel.Easy) level = TrackLevel.Hard;
                return new TrackDefinition($"made-up-{i}", $"Track {i}", false, like.Main, 3, like.Ramps, like.BoostPads,
                    like.ItemBoxes, like.Shortcuts, like.MedalSeconds, like.Obstacles, like.Rules, null, level, world);
            }).ToArray();
        }

        static void AssertInView(TrackList list)
        {
            var left = list.Place(list.Shown.ToList().IndexOf(list.Chosen)) - list.Offset;
            Assert.GreaterOrEqual(left, 0f, list.Chosen.Id);
            Assert.LessOrEqual(left + TrackList.CardWidth, Room, list.Chosen.Id);
        }

        [Test]
        public void TheChosenOne_IsAlwaysWhollyInView([Values(3, 7, 50)] int count)
        {
            var list = new TrackList(MadeUp(count), Room);
            var random = new System.Random(1);
            for (var i = 0; i < count; i++)
            {
                AssertInView(list);
                list.Step(1);
            }
            Assert.AreSame(list.Shown[count - 1], list.Chosen, "it stops at the last");
            for (var i = 0; i < 200; i++)
            {
                list.Choose(list.Shown[random.Next(list.Shown.Count)]);
                AssertInView(list);
                if (i % 5 == 0) list.Filter(Worlds[random.Next(Worlds.Length)]);
                if (i % 7 == 0) list.Filter(Levels[random.Next(Levels.Length)]);
                AssertInView(list);
            }
        }

        [Test]
        public void ItNeverScrollsPastItsEnds()
        {
            var few = new TrackList(MadeUp(3), Room);
            few.Scroll(500f);
            Assert.AreEqual(0f, few.Offset);
            Assert.AreEqual(1f, few.ShareInView);

            var many = new TrackList(MadeUp(50), Room);
            many.Scroll(-500f);
            Assert.AreEqual(0f, many.Offset);
            many.Scroll(1e6f);
            Assert.AreEqual(Room, many.Place(49) + TrackList.CardWidth - many.Offset, 0.01f);
            Assert.That(many.ShareInView, Is.InRange(0.1f, 0.2f));
        }

        [Test]
        public void Filters_AreThereOnlyAboveSix()
        {
            Assert.IsFalse(new TrackList(MadeUp(3), Room).HasFilters);
            Assert.IsFalse(new TrackList(MadeUp(6), Room).HasFilters);
            Assert.IsTrue(new TrackList(MadeUp(7), Room).HasFilters);
        }

        [Test]
        public void AFilter_NeverLeavesNothingChosen([Values(7, 50)] int count)
        {
            var list = new TrackList(MadeUp(count), Room);
            foreach (var world in Worlds)
            foreach (var level in Levels)
            foreach (var worldLast in new[] { false, true })
            {
                if (worldLast) list.Filter(level);
                list.Filter(world);
                if (!worldLast) list.Filter(level);
                CollectionAssert.IsNotEmpty(list.Shown);
                CollectionAssert.Contains(list.Shown, list.Chosen);
                // The one asked for last is kept, even if the other had to go.
                if (worldLast && world != null) Assert.IsTrue(list.Shown.All(track => track.World == world));
                if (!worldLast && level != null && list.All.Any(track => track.Level == level))
                    Assert.IsTrue(list.Shown.All(track => track.Level == level));
            }
        }

        [Test]
        public void AFilter_KeepsTheChosenOne_WhenItFits()
        {
            var list = new TrackList(MadeUp(12), Room);
            var street = list.All.Last(track => track.World == TrackWorld.Street);
            list.Choose(street);
            list.Filter(TrackWorld.Street);
            Assert.AreSame(street, list.Chosen);
            list.Filter((TrackWorld?)null);
            Assert.AreEqual(12, list.Shown.Count);
            Assert.AreSame(street, list.Chosen);
        }

        static IEnumerable<TrackDefinition> RealTracks => TrackLibrary.All.Append(TrackLibrary.NeonDistrict());

        [Test]
        public void TheMap_KeepsItsShape_InsideItsBox()
        {
            var size = new Vector2(346f, 312f);
            foreach (var track in RealTracks)
            {
                var map = new TrackPlan(track, size);
                var length = 0f;
                for (var i = 0; i < map.Road.Count; i++)
                    length += Vector2.Distance(map.Road[i], map.Road[(i + 1) % map.Road.Count]);
                // Its length on the map is the lap's, by one scale both ways; hills take a little.
                Assert.AreEqual(track.LapLength * map.Scale, length, 0.02f * length, track.Id);
                foreach (var point in map.Road.Concat(map.Shortcuts.SelectMany(way => way)))
                {
                    Assert.That(point.x, Is.InRange(map.RoadWidth / 2f, size.x - map.RoadWidth / 2f), track.Id);
                    Assert.That(point.y, Is.InRange(map.RoadWidth / 2f, size.y - map.RoadWidth / 2f), track.Id);
                }
                // It fills the box one way or the other.
                var wide = map.Road.Max(p => p.x) - map.Road.Min(p => p.x);
                var high = map.Road.Max(p => p.y) - map.Road.Min(p => p.y);
                Assert.IsTrue(wide > 0.75f * size.x || high > 0.75f * size.y, track.Id);
            }
        }

        [Test]
        public void TheMap_ShowsEveryJumpShortcutAndHazard()
        {
            foreach (var track in RealTracks)
            {
                var map = new TrackPlan(track, new Vector2(346f, 312f));
                Assert.AreEqual(track.Ramps.Count, map.Jumps.Count, track.Id);
                Assert.AreEqual(track.Shortcuts.Count, map.Shortcuts.Count, track.Id);
                Assert.AreEqual(track.Obstacles.Count, map.Hazards.Count, track.Id);
                Assert.Less(Vector2.Distance((map.Start.from + map.Start.to) / 2f, map.Road[0]), 0.5f, track.Id);
                foreach (var hazard in map.Hazards)
                    Assert.Less(map.Road.Min(point => Vector2.Distance(point, hazard.at)), map.RoadWidth, track.Id);
            }
        }
    }
}
