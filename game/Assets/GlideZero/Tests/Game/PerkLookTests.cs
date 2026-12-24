using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GlideZero.Game.Tests
{
    /// <summary>What the five perks and their boxes look and sound like on the street tracks.</summary>
    public class PerkLookTests
    {
        const float Frame = 1f / 60f;
        /// <summary>Metres from the start line: a straight on Back Alleys.</summary>
        const float Straight = 600f;

        readonly ViewTestObjects _made = new ViewTestObjects();
        readonly TrackDefinition _track = TrackLibrary.BackAlleys();
        readonly TuningSet _rules = TuningSet.For(RidingRules.Street);
        readonly RiderInput[] _inputs = { RiderInput.Neutral, RiderInput.Neutral };
        SimRandom _random = new SimRandom(1);
        RiderState[] _states;
        RiderView[] _views;
        RaceEffects _effects;
        ItemSystem _items;

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        /// <summary>Two riders on the straight, the second so many metres ahead, and the first holding a perk.</summary>
        void Make(ItemType held, float ahead = 40f, bool hits = true, bool night = false)
        {
            _rules.LightningHitChance = hits ? 1f : 0f;
            _states = new RiderState[2];
            _views = new RiderView[2];
            for (var i = 0; i < 2; i++)
            {
                _states[i] = RiderState.AtGrid(_track, 0);
                _states[i].S = _states[i].Progress = Straight + i * ahead;
                _states[i].Lateral = i * 3f - 1f;
                _states[i].Height = _track.GroundHeight(0, _states[i].S);
                _views[i] = _made.Add(new GameObject($"Rider {i}")).AddComponent<RiderView>();
                _views[i].Init(_track, new RiderEntry { Name = "r", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 }, Look = RiderLook.Whole(i) }, i, night);
            }
            _states[0].HeldItem = held;
            _effects = _made.Add(new GameObject("Effects")).AddComponent<RaceEffects>();
            _effects.Init(_track, _views, night);
            _items = new ItemSystem(_track, _rules, true);
            Draw();
        }

        readonly List<(ItemHit hit, int rider, int other, ItemType item)> _hits = new List<(ItemHit, int, int, ItemType)>();

        void Step(bool use = false)
        {
            _inputs[0].UseItem = use;
            _hits.Clear();
            _items.Step(_states, _inputs, new[] { 1, 0 }, ref _random, SimConstants.Dt, _hits);
            Draw();
        }

        void Draw()
        {
            for (var i = 0; i < 2; i++) _views[i].Render(in _states[i], in _states[i], 1f, Frame);
            _effects.Render(_items, Frame);
        }

        static Bounds BoundsOf(GameObject root)
        {
            var parts = root.GetComponentsInChildren<MeshRenderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            return bounds;
        }

        static void NotPink(Material material, params string[] names)
        {
            foreach (var name in names)
            {
                var color = material.GetColor(name);
                Assert.GreaterOrEqual(color.g, Mathf.Min(color.r, color.b), $"{material.name} {name}: no pink or purple");
            }
        }

        // The box

        [Test]
        public void StreetTracks_HaveTheirOwnBox_AndSkyParkKeepsIts()
        {
            foreach (var track in TrackLibrary.All)
            {
                var view = _made.Add(TrackMeshBuilder.Build(track, _made.Add(WorldLook.For(track))).gameObject);
                var boxes = view.GetComponentsInChildren<ItemBoxView>(true);
                Assert.AreEqual(track.ItemBoxes.Count, boxes.Length, track.Id);
                foreach (var box in boxes)
                    Assert.AreEqual(track.Rules == RidingRules.Street,
                        box.GetComponentsInChildren<Transform>(true).Any(part => part.name == "ring"), track.Id);
            }
        }

        [Test]
        public void StreetBox_IsDarkWithIceBlueLights()
        {
            var view = _made.Add(TrackMeshBuilder.Build(_track, _made.Add(WorldLook.For(_track))).gameObject);
            var box = view.GetComponentsInChildren<ItemBoxView>(true)[0];
            var parts = box.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(part => part.name);
            foreach (var name in new[] { "glow", "ring" })
            {
                var colour = parts[name].sharedMaterial.color;
                Assert.Greater(colour.b, colour.r + 0.2f, name);
                Assert.Greater(colour.g, colour.r + 0.1f, name);
            }
            Assert.AreNotEqual(parts["glow"].sharedMaterial, parts["prop-perk-box"].sharedMaterial);
        }

        // Shockwave

        [Test]
        public void Warning_IsAsWideAsTheWave_AndStaysForItsHalfSecond()
        {
            Make(ItemType.Shockwave);
            Assert.IsFalse(_effects.Warning(0).Root.activeSelf, "before");
            Step(true);
            for (var i = 0; i < 25; i++, Step())
            {
                Assert.IsTrue(_effects.Warning(0).Root.activeSelf, $"tick {i}");
                Assert.IsFalse(_effects.Warning(1).Root.activeSelf, "nobody else's");
            }
            Assert.AreEqual(_rules.ShockwaveRadius, BoundsOf(_effects.Warning(0).Root).extents.x, 0.35f);
            var middle = _effects.Warning(0).Root.transform.position;
            Assert.Less(Vector3.Distance(middle, _views[0].RoadPoint), 0.3f, "round its user, on the road");
            for (var i = 0; i < 10; i++) Step();
            Assert.IsFalse(_effects.Warning(0).Root.activeSelf, "the wave has gone off");
        }

        [Test]
        public void Warning_GoesWhenItsUserFalls()
        {
            Make(ItemType.Shockwave);
            Step(true);
            Step();
            Assert.IsTrue(_effects.Warning(0).Root.activeSelf);
            _states[0].CrashTimer = 1f;
            Step();
            Assert.IsFalse(_effects.Warning(0).Root.activeSelf);
        }

        [Test]
        public void Wave_SpreadsAsFarAsItHits_WhenItGoesOff()
        {
            Make(ItemType.None);
            _effects.OnEvents(new[] { new SimEvent(SimEventType.ItemUsed, 0, -1, (int)ItemType.Shockwave) });
            Assert.Less(Widest(), 5f, "using it is only the start");
            _effects.OnEvents(new[] { new SimEvent(SimEventType.ShockwaveFired, 0) });
            Assert.AreEqual(_rules.ShockwaveRadius, Widest(), 1f);
        }

        float Widest()
        {
            var widest = 0f;
            for (var i = 0; i < 60; i++)
            {
                _effects.Render(_items, Frame);
                foreach (var part in _effects.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Burst"))
                    widest = Mathf.Max(widest, part.bounds.extents.x);
            }
            return widest;
        }

        // Lightning

        [Test]
        public void Ball_FliesFromItsUserToItsTarget()
        {
            Make(ItemType.Lightning);
            Assert.IsFalse(_effects.Ball(0).Root.activeSelf);
            Step(true);
            var ball = _effects.Ball(0).Root;
            Assert.IsTrue(ball.activeSelf);
            Assert.Less(Vector3.Distance(ball.transform.position, _views[0].transform.position), 5f, "from its user");
            var before = Vector3.Distance(ball.transform.position, _views[1].transform.position);
            while (_items.Balls.Count > 0 && _items.Balls[0].Left > 2f * SimConstants.Dt)
            {
                Step();
                var now = Vector3.Distance(ball.transform.position, _views[1].transform.position);
                Assert.LessOrEqual(now, before + 0.2f, "always nearer");
                before = now;
            }
            Assert.Less(before, 4f, "to its target");
            for (var i = 0; i < 5; i++) Step();
            Assert.IsFalse(ball.activeSelf, "gone");
        }

        [Test]
        public void Ball_ThatMisses_PassesBesideThem()
        {
            Make(ItemType.Lightning, hits: false);
            Step(true);
            while (_items.Balls.Count > 0 && _items.Balls[0].Left > 2f * SimConstants.Dt) Step();
            var apart = _effects.Ball(0).Root.transform.position - _views[1].transform.position;
            Assert.That(Mathf.Abs(Vector3.Dot(apart, _views[1].RoadFacing * Vector3.right)), Is.InRange(1.8f, 3.5f));
        }

        /// <summary>Round a bend a straight line would go through the houses.</summary>
        [Test]
        public void Ball_FollowsTheRoad()
        {
            Make(ItemType.Lightning, ahead: 150f);
            for (var i = 0; i < 2; i++)
            {
                _states[i].S = _states[i].Progress = 130f + 90f * i;
                _states[i].Lateral = 0f;
            }
            Draw();
            Assert.Greater(FromTheRoad((_views[0].RoadPoint + _views[1].RoadPoint) / 2f), 4f, "a bend between them");
            Step(true);
            while (_items.Balls.Count > 0 && _items.Balls[0].Left > 2f * SimConstants.Dt)
            {
                Step();
                Assert.Less(FromTheRoad(_effects.Ball(0).Root.transform.position), 1.5f);
            }
        }

        /// <summary>Metres to the nearest of the road's middle between 130 and 220 m, seen from above.</summary>
        float FromTheRoad(Vector3 at)
        {
            var nearest = float.MaxValue;
            for (var s = 130f; s <= 220f; s += 1f)
            {
                var road = SimToUnity.ToUnity(_track.SampleRider(0, s).Position);
                nearest = Mathf.Min(nearest, new Vector2(at.x - road.x, at.z - road.z).magnitude);
            }
            return nearest;
        }

        [Test]
        public void Ball_IsBigEnoughToSeeFromCameraA()
        {
            Make(ItemType.Lightning);
            Step(true);
            for (var i = 0; i < 10; i++) Step();
            Assert.That(BoundsOf(_effects.Ball(0).Root).extents.magnitude, Is.InRange(1.5f, 6f));
        }

        [Test]
        public void Bolts_StandWellOutOfTheCore()
        {
            Make(ItemType.Lightning);
            Step(true);
            for (var i = 0; i < 10; i++) Step();
            var parts = _effects.Ball(0).Root.GetComponentsInChildren<MeshRenderer>().ToDictionary(part => part.name);
            Assert.Greater(parts["Bolts"].bounds.size.x, 1.8f * parts["Core"].bounds.size.x);
        }

        [Test]
        public void LightningHit_FlashesOnTheRider()
        {
            Make(ItemType.None);
            _effects.OnEvents(new[] { new SimEvent(SimEventType.LightningHit, 1, 0) });
            Assert.AreEqual(1, _effects.LiveBursts);
            Assert.IsNull(RaceEffects.BurstFor(SimEventType.LightningMissed));
        }

        [Test]
        public void StruckRider_HasBoltsOnThem_ForAMoment()
        {
            Make(ItemType.None);
            Assert.IsFalse(_effects.Strike(1).Root.activeSelf, "before");
            _effects.OnEvents(new[] { new SimEvent(SimEventType.LightningHit, 1, 0) });
            Draw();
            Assert.IsTrue(_effects.Strike(1).Root.activeSelf);
            Assert.IsFalse(_effects.Strike(0).Root.activeSelf, "not on who threw it");
            _states[1].S += 5f;
            for (var i = 0; i < 10; i++) Draw();
            Assert.Less(Vector3.Distance(_effects.Strike(1).Root.transform.position, _views[1].transform.position), 2f, "goes with them");
            for (var i = 0; i < 40; i++) Draw();
            Assert.IsFalse(_effects.Strike(1).Root.activeSelf, "after");
        }

        // The others

        [TestCase(SimEventType.ItemPicked)]
        [TestCase(SimEventType.ItemUsed)]
        [TestCase(SimEventType.ShieldBlocked)]
        [TestCase(SimEventType.SpunOut)]
        [TestCase(SimEventType.LightningHit)]
        public void Bursts_AreSmallChips_AndNotPink(SimEventType type)
        {
            Make(ItemType.None);
            _effects.OnEvents(new[] { new SimEvent(type, 0, -1, (int)ItemType.Shield) });
            _effects.Render(_items, Frame);
            var burst = _effects.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Burst");
            var metres = burst.transform.localScale.x * burst.sharedMaterial.GetFloat("_ShardSize");
            Assert.That(metres, Is.InRange(0.1f, 0.5f));
            NotPink(burst.sharedMaterial, "_BaseColor", "_SecondColor", "_RingColor");
        }

        [Test]
        public void Slick_IsDrawnNoWiderThanItHits_AndNotPurple([Values(false, true)] bool night)
        {
            Make(ItemType.Slick, night: night);
            Step(true);
            for (var i = 0; i < 40; i++) Step();
            var puddle = _effects.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Slick"));
            Assert.LessOrEqual(BoundsOf(puddle.gameObject).extents.x, _rules.PickupRadius + 0.05f);
            Assert.GreaterOrEqual(BoundsOf(puddle.gameObject).extents.x, _rules.PickupRadius * 0.7f);
            foreach (var part in puddle.GetComponentsInChildren<MeshRenderer>()) NotPink(part.sharedMaterial, "_BaseColor");
        }

        /// <summary>The road is 16 m wide, and riders race side by side.</summary>
        [Test]
        public void Shield_FitsRoundItsRider()
        {
            Make(ItemType.Shield);
            Step(true);
            for (var i = 0; i < 40; i++) Step();
            Assert.That(BoundsOf(_views[0].Shield).size.x, Is.InRange(4.5f, 6f));
        }

        [Test]
        public void Shield_NeverHidesItsRider()
        {
            Make(ItemType.None);
            Assert.LessOrEqual(_views[0].Shield.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor").a, 0.2f);
        }

        [Test]
        public void Perks_AreHeard()
        {
            var art = ArtLibrary.Load();
            foreach (var (type, value, id) in new[]
            {
                (SimEventType.ItemUsed, ItemType.Shockwave, "sound-shockwave-warning"),
                (SimEventType.ShockwaveFired, ItemType.Shockwave, "sound-shockwave"),
                (SimEventType.ItemUsed, ItemType.Lightning, "sound-lightning"),
                (SimEventType.LightningHit, ItemType.Lightning, "sound-lightning-hit"),
                (SimEventType.ItemUsed, ItemType.Slick, "sound-use"),
            })
            {
                Assert.AreEqual(id, GameSounds.SoundFor(type, (int)value, _track));
                Assert.IsNotNull(art.Sound(id), id);
            }
            Assert.AreEqual("sound-shockwave", GameSounds.SoundFor(SimEventType.ItemUsed, (int)ItemType.Shockwave, TrackLibrary.SkyPark()));
        }

        [Test]
        public void Racing_WithPerks_MakesNothing()
        {
            Make(ItemType.Lightning);
            Step(true);
            _states[0].HeldItem = ItemType.Shockwave;
            _items.Step(_states, new[] { new RiderInput { UseItem = true }, RiderInput.Neutral }, new[] { 1, 0 }, ref _random, SimConstants.Dt, _hits);
            Draw();
            Assert.IsTrue(_effects.Warning(0).Root.activeSelf && _effects.Ball(0).Root.activeSelf);
            Assert.That(() => Draw(), Is.Not.AllocatingGCMemory());
        }
    }
}
