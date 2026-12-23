using System.Collections.Generic;
using System.Linq;
using Hoverboard.Game.Art;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Hoverboard.Game.Tests
{
    public class EffectsTests
    {
        static readonly SimEventType[] Seen =
        {
            SimEventType.BoostStarted, SimEventType.ItemPicked, SimEventType.ItemUsed, SimEventType.ShieldBlocked,
            SimEventType.Wobbled, SimEventType.SpunOut, SimEventType.Crashed, SimEventType.TrickLanded,
            SimEventType.WallHit, SimEventType.FellOff
        };

        readonly ViewTestObjects _made = new ViewTestObjects();
        readonly TrackDefinition _track = TrackLibrary.SkyPark();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        (RaceEffects effects, RiderView[] views, ItemSystem items) Make(int riders, int localRider = -1, bool night = false)
        {
            var views = new RiderView[riders];
            for (var i = 0; i < riders; i++)
            {
                views[i] = _made.Add(new GameObject($"Rider {i}")).AddComponent<RiderView>();
                views[i].Init(_track, new RiderEntry { Name = "r", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 } },
                    i, night);
                var at = On(20f + 5f * i, i - 2f);
                views[i].Render(in at, in at, 1f);
            }
            var effects = _made.Add(new GameObject("Effects")).AddComponent<RaceEffects>();
            effects.Init(_track, views, night, localRider);
            return (effects, views, new ItemSystem(_track, new TuningSet(), true));
        }

        RiderState On(float s, float lateral)
        {
            var r = RiderState.AtGrid(_track, 0);
            r.S = s;
            r.Lateral = lateral;
            r.Height = _track.GroundHeight(0, s);
            return r;
        }

        [Test]
        public void EveryEvent_HasAnEffect([Values(false, true)] bool night)
        {
            foreach (var type in Seen)
            {
                var (effects, views, items) = Make(2, night: night);
                Assert.AreEqual(0, effects.LiveBursts, type.ToString());
                effects.OnEvents(new[] { new SimEvent(type, 1, 0, 1) });
                effects.Render(items, 0.02f);

                Assert.IsTrue(RaceEffects.BurstFor(type).HasValue, type.ToString());
                Assert.AreEqual(1, effects.LiveBursts, type.ToString());
                var shown = effects.GetComponentsInChildren<MeshRenderer>();
                Assert.IsNotEmpty(shown, type.ToString());
                foreach (var part in shown)
                    Assert.Less(Vector3.Distance(part.transform.position, views[1].transform.position), 6f, type.ToString());

                effects.Render(items, 5f);
                Assert.AreEqual(0, effects.LiveBursts, type + " ends");
                Assert.IsEmpty(effects.GetComponentsInChildren<MeshRenderer>(), type + " leaves nothing");
            }
        }

        [Test]
        public void Events_OfTheRaceAsAWhole_ShowNothing()
        {
            var (effects, _, items) = Make(1);
            effects.OnEvents(new[] { new SimEvent(SimEventType.Go, -1), new SimEvent(SimEventType.LapCompleted, 0, -1, 2) });
            effects.Render(items, 0.02f);
            Assert.AreEqual(0, effects.LiveBursts);
        }

        [Test]
        public void BigTrick_LandsClearlyBiggerThanASmallOne()
        {
            float Reach(bool big)
            {
                var (effects, views, items) = Make(1);
                var trick = On(40f, 0f);
                trick.Airborne = true;
                trick.Trick = new TrickAttempt { Performing = true, IsBig = big, Duration = 1f, Elapsed = 0.9f, Slot = 0 };
                views[0].Render(in trick, in trick, 1f);
                var landed = On(41f, 0f);
                effects.OnEvents(new[] { new SimEvent(SimEventType.TrickLanded, 0, -1, 0) });
                views[0].Render(in landed, in landed, 1f);
                effects.Render(items, 0.25f);
                return effects.GetComponentsInChildren<MeshRenderer>()
                    .Max(part => Vector3.Distance(part.bounds.center, views[0].transform.position) + part.bounds.extents.magnitude);
            }

            Assert.Greater(Reach(true), 1.6f * Reach(false));
        }

        [Test]
        public void Shockwave_SpreadsAsFarAsItHits()
        {
            var (effects, views, items) = Make(2);
            effects.OnEvents(new[] { new SimEvent(SimEventType.ItemUsed, 0, -1, (int)ItemType.Shockwave) });
            var widest = 0f;
            for (var i = 0; i < 60; i++)
            {
                effects.Render(items, 1f / 60f);
                foreach (var part in effects.GetComponentsInChildren<MeshRenderer>())
                    widest = Mathf.Max(widest, part.bounds.extents.x);
            }
            Assert.AreEqual(new TuningSet().ShockwaveRadius, widest, 1.5f);
        }

        [Test]
        public void FallIntoWater_Splashes()
        {
            Assert.AreEqual(BurstKind.Splash, RaceEffects.BurstFor(SimEventType.FellOff));
        }

        [Test]
        public void Splash_IsOnTheWaterBesideTheBoardwalk([Values(-1f, 1f)] float side)
        {
            var (effects, views, items) = Make(1);
            var path = _track.Shortcuts[0].Path;
            var frame = path.Sample(path.Length / 2f);
            var fell = On(path.Length / 2f, side * frame.HalfWidth);
            fell.PathId = 1;
            fell.Height = 0f;
            views[0].Render(in fell, in fell, 1f);
            effects.OnEvents(new[] { new SimEvent(SimEventType.FellOff, 0) });
            effects.Render(items, 0.1f);

            var splash = effects.GetComponentInChildren<MeshRenderer>().transform.position;
            Assert.AreEqual(GroundBuilder.WaterLevel(_track), splash.y, 0.2f);
            var across = Vector3.Dot(splash - SimToUnity.ToUnity(frame.Position), SimToUnity.ToUnity(frame.Right)) * side;
            Assert.Greater(across, frame.HalfWidth + 1f);
        }

        [Test]
        public void OwnRiderRing_TiltsWithARamp()
        {
            var (effects, views, items) = Make(1, localRider: 0);
            var ramp = _track.Ramps[0];
            var on = On((ramp.SStart + ramp.SLip) / 2f, 0f);
            views[0].Render(in on, in on, 1f);
            effects.Render(items, 0f);
            Assert.Greater(effects.OwnRing.forward.y, 0.05f);
        }

        [Test]
        public void OwnRiderRing_OnlyUnderTheLocalRider()
        {
            var (effects, views, items) = Make(6, localRider: 2);
            effects.Render(items, 0f);
            var ring = effects.OwnRing;
            Assert.IsNotNull(ring);
            Assert.IsTrue(ring.gameObject.activeInHierarchy);
            for (var i = 0; i < 6; i++)
            {
                var away = ring.position - views[i].transform.position;
                away.y = 0f;
                if (i == 2) Assert.Less(away.magnitude, 0.2f);
                else Assert.Greater(away.magnitude, 1f, $"rider {i}");
            }
        }

        [Test]
        public void OwnRiderRing_StaysOnTheRoadInAJump()
        {
            var (effects, views, items) = Make(1, localRider: 0);
            var high = On(20f, 0f);
            high.Height += 4f;
            high.Airborne = true;
            views[0].Render(in high, in high, 1f);
            effects.Render(items, 0f);
            Assert.Greater(views[0].transform.position.y - effects.OwnRing.position.y, 3.9f);
        }

        /// <summary>A smoke run has no local rider.</summary>
        [Test]
        public void OwnRiderRing_NoneWithoutALocalRider()
        {
            var (effects, _, items) = Make(6);
            effects.Render(items, 0f);
            Assert.IsNull(effects.OwnRing);
        }

        [Test]
        public void Slicks_SitWhereTheHazardIs()
        {
            var (effects, _, items) = Make(3);
            var riders = new[] { On(60f, -3f), On(300f, 0f), On(700f, 4f) };
            var inputs = new RiderInput[3];
            for (var i = 0; i < 3; i++)
            {
                riders[i].HeldItem = ItemType.Slick;
                inputs[i] = RiderInput.Neutral;
                inputs[i].UseItem = true;
            }
            var random = new SimRandom(1);
            items.Step(riders, inputs, new[] { 0, 1, 2 }, ref random, SimConstants.Dt,
                new List<(ItemHit hit, int rider, int other, ItemType item)>());
            Assert.AreEqual(3, items.Hazards.Count);
            effects.Render(items, 1f);

            Assert.AreEqual(3, effects.VisibleHazardMarkers);
            var puddles = effects.GetComponentsInChildren<Transform>().Where(part => part.name.StartsWith("Slick ")).ToArray();
            Assert.AreEqual(3, puddles.Length);
            foreach (var hazard in items.Hazards)
            {
                var frame = _track.SampleRider(hazard.PathId, hazard.S);
                var at = SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * hazard.Lateral;
                Assert.IsTrue(puddles.Any(puddle => Vector3.Distance(puddle.position, at) < 0.2f), $"at {hazard.S} m");
            }

            effects.Render(new ItemSystem(_track, new TuningSet(), true), 0.1f);
            Assert.AreEqual(0, effects.VisibleHazardMarkers);
            Assert.IsFalse(puddles.Any(puddle => puddle.gameObject.activeInHierarchy));
        }

        [Test]
        public void Effects_DoNotAllocate()
        {
            var (effects, views, items) = Make(6, localRider: 0);
            var perTick = Seen.Select((type, i) => (IReadOnlyList<SimEvent>)new List<SimEvent>
                { new SimEvent(type, i % 6, 0, 1 + i % 4) }.AsReadOnly()).ToArray();
            var state = On(30f, 0f);
            state.BoostActiveTimer = 1f;
            state.ShieldUp = true;

            void Ticks(int count)
            {
                for (var tick = 0; tick < count; tick++)
                {
                    if (tick % 7 == 0) effects.OnEvents(perTick[tick / 7 % perTick.Length]);
                    for (var i = 0; i < views.Length; i++) views[i].Render(in state, in state, 1f, 1f / 60f);
                    effects.Render(items, 1f / 60f);
                }
            }

            Ticks(100);
            Assert.That(() => Ticks(600), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void BoostFlame_BurnsExactlyWhileBoosting()
        {
            var (_, views, _) = Make(1);
            var r = On(30f, 0f);
            views[0].Render(in r, in r, 1f, 0.02f);
            Assert.IsFalse(views[0].Flame.activeInHierarchy);
            r.BoostActiveTimer = 1f;
            views[0].Render(in r, in r, 1f, 0.02f);
            Assert.IsTrue(views[0].Flame.activeInHierarchy);
            r.RespawnTimer = 0.5f;
            views[0].Render(in r, in r, 1f, 0.02f);
            Assert.IsFalse(views[0].Flame.activeInHierarchy, "not while respawning");
        }

        [Test]
        public void Shield_IsClearInTheMiddleAndBrightAtItsEdge()
        {
            var (_, views, _) = Make(1);
            var material = views[0].Shield.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreEqual("Hoverboard/Bubble", material.shader.name);
            Assert.Less(material.GetColor("_BaseColor").a, 0.2f);
            Assert.Greater(material.GetColor("_EdgeColor").a, 0.7f);
        }

        [Test]
        public void ItemBoxes_AreTheMadeModel([Values(false, true)] bool night)
        {
            var track = night ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark();
            var look = _made.Add(night ? WorldLook.Night() : WorldLook.Day());
            var view = TrackMeshBuilder.Build(track, look);
            _made.Add(view.gameObject);
            var boxes = view.GetComponentsInChildren<ItemBoxView>();
            Assert.AreEqual(track.ItemBoxes.Count, boxes.Length);
            var made = ArtLibrary.Load().Prop(ItemBoxView.ArtId);
            Assert.IsNotNull(made);
            var mesh = made.Model.GetComponentInChildren<MeshFilter>().sharedMesh;
            foreach (var box in boxes)
            {
                var filter = box.GetComponentInChildren<MeshFilter>();
                Assert.AreSame(mesh, filter.sharedMesh);
                Assert.Less(Vector3.Distance(filter.GetComponent<Renderer>().bounds.center, box.transform.position), 0.3f);
            }
        }
    }
}
