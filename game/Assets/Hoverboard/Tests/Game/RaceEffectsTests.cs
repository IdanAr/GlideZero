using System.Collections.Generic;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Hoverboard.Game.Tests
{
    public class RaceEffectsTests
    {
        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        (RaceEffects effects, RiderView[] views, ItemSystem items) Make(int riders)
        {
            var track = TrackLibrary.SkyPark();
            var views = new RiderView[riders];
            for (var i = 0; i < riders; i++)
            {
                views[i] = _made.Add(new GameObject($"Rider {i}")).AddComponent<RiderView>();
                views[i].Init(track, new RiderEntry { Name = "r", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 } },
                    i, false);
            }
            var effects = _made.Add(new GameObject("Effects")).AddComponent<RaceEffects>();
            effects.Init(track, views, false);
            return (effects, views, new ItemSystem(track, new TuningSet(), true));
        }

        static float Scale(RiderView view) => view.transform.Find("Pose").localScale.x;

        [Test]
        public void BoostItemAndHit_PulseThatRiderBriefly()
        {
            var (effects, views, items) = Make(3);
            effects.OnEvents(new List<SimEvent>
            {
                new SimEvent(SimEventType.BoostStarted, 0),
                new SimEvent(SimEventType.ItemPicked, 1),
                new SimEvent(SimEventType.LapCompleted, 2, -1, 2),
            });

            effects.Render(items, 0f);
            Assert.Greater(Scale(views[0]), 1.1f);
            Assert.Greater(Scale(views[1]), 1.05f);
            Assert.AreEqual(1f, Scale(views[2]));

            effects.Render(items, 1f);
            Assert.AreEqual(1f, Scale(views[0]));
            Assert.AreEqual(1f, Scale(views[1]));

            effects.OnEvents(new List<SimEvent> { new SimEvent(SimEventType.SpunOut, 2, 0, (int)ItemType.Slick) });
            effects.Render(items, 0f);
            Assert.Greater(Scale(views[2]), 1.1f);
        }

        [Test]
        public void EventsAndRender_AllocateNothing()
        {
            var (effects, _, items) = Make(2);
            IReadOnlyList<SimEvent> events = new List<SimEvent>
            {
                new SimEvent(SimEventType.BoostStarted, 0),
                new SimEvent(SimEventType.Wobbled, 1, 0),
            }.AsReadOnly();
            effects.OnEvents(events);
            effects.Render(items, 0.01f);

            Assert.That(() =>
            {
                effects.OnEvents(events);
                effects.Render(items, 0.01f);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void NoHazards_NoMarkers()
        {
            var (effects, _, items) = Make(2);
            effects.Render(items, 0.1f);
            Assert.AreEqual(0, effects.VisibleHazardMarkers);
            Assert.AreEqual(0, effects.transform.childCount);
        }
    }
}
