using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Audio;
using GlideZero.Game.Art;
using GlideZero.Game.Cameras;
using GlideZero.Game.Race;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>What a drift and a hit look and sound like by the street rules.</summary>
    public class HitEffectTests
    {
        const float Frame = 1f / 60f;
        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        (RaceEffects effects, ItemSystem items) MakeEffects()
        {
            var track = TrackLibrary.BackAlleys();
            var views = new RiderView[2];
            for (var i = 0; i < views.Length; i++)
            {
                views[i] = _made.Add(new GameObject($"Rider {i}")).AddComponent<RiderView>();
                views[i].Init(track, new RiderEntry { Name = "r", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 }, Look = RiderLook.Whole(i) },
                    i, false);
            }
            var effects = _made.Add(new GameObject("Effects")).AddComponent<RaceEffects>();
            effects.Init(track, views, false);
            return (effects, new ItemSystem(track, TuningSet.For(RidingRules.Street), true));
        }

        static SimEvent Of(SimEventType type, int rider = 0, int value = 0, int other = -1) => new SimEvent(type, rider, other, value);

        (ChaseCamera chase, RaceRunner runner) MakeCamera(TrackDefinition track)
        {
            var runner = _made.Add(new GameObject("Runner")).AddComponent<RaceRunner>();
            runner.Begin(new RaceConfig
            {
                Track = track,
                Mode = RaceMode.Solo,
                Riders = Enumerable.Range(0, 2).Select(i => new RiderEntry
                {
                    Name = "r", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 4 }, IsBot = i > 0, Look = RiderLook.Whole(i)
                }).ToList(),
                Seed = 1,
                Tuning = TuningSet.For(track.Rules),
                Tricks = TrickCatalog.Default,
            }, 0, null);
            var chase = _made.Add(new GameObject("Camera")).AddComponent<ChaseCamera>();
            chase.Runner = runner;
            return (chase, runner);
        }

        [Test]
        public void Sparks_AreOffUncharged_AndChangeColourWithTheCharge()
        {
            var (effects, items) = MakeEffects();
            var sparks = effects.Sparks(0);
            void Draw()
            {
                for (var i = 0; i < 6; i++) effects.Render(items, Frame);
            }

            effects.OnEvents(new[] { Of(SimEventType.DriftStarted) });
            Draw();
            Assert.AreEqual(0, sparks.Level);
            Assert.AreEqual(0, sparks.Particles.particleCount, "a drift that has earned nothing");

            effects.OnEvents(new[] { Of(SimEventType.DriftCharged, 0, 1) });
            Draw();
            Assert.Greater(sparks.Particles.particleCount, 0);
            var first = sparks.Color;
            Assert.AreEqual(0, effects.Sparks(1).Particles.particleCount, "the other rider's");

            effects.OnEvents(new[] { Of(SimEventType.DriftCharged, 0, 2) });
            Draw();
            Assert.AreEqual(2, sparks.Level);
            Assert.Greater(Vector4.Distance(first, sparks.Color), 0.4f, "plainly another colour");

            effects.OnEvents(new[] { Of(SimEventType.DriftEnded, 0, 2) });
            Assert.AreEqual(0, sparks.Level);
        }

        [Test]
        public void Bursts_GrowWithTheRiders()
        {
            Assert.AreEqual(BurstKind.Crash, RaceEffects.BurstFor(SimEventType.Fell));
            Assert.AreEqual(BurstKind.Wobble, RaceEffects.BurstFor(SimEventType.Stumbled));
            Assert.AreEqual(BurstKind.Wall, RaceEffects.BurstFor(SimEventType.ObstacleHit));
            var (effects, items) = MakeEffects();
            effects.OnEvents(new[] { Of(SimEventType.Fell) });
            effects.Render(items, Frame);
            var burst = effects.GetComponentsInChildren<Transform>().First(t => t.name == "Burst");
            Assert.AreEqual(2f * 3f, burst.localScale.x, 1e-3f);
        }

        /// <summary>Chips and dust, not petals: a shard is never near the size of a rider.</summary>
        [TestCase(SimEventType.TrickLanded)]
        [TestCase(SimEventType.Fell)]
        [TestCase(SimEventType.Stumbled)]
        [TestCase(SimEventType.ObstacleHit)]
        [TestCase(SimEventType.BoostStarted)]
        [TestCase(SimEventType.SlidOnIce)]
        public void Bursts_OnTheStreet_AreSmallChips(SimEventType type)
        {
            var (effects, items) = MakeEffects();
            effects.OnEvents(new[] { Of(type) });
            effects.Render(items, Frame);
            var burst = effects.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Burst");
            var metres = burst.transform.localScale.x * burst.sharedMaterial.GetFloat("_ShardSize");
            Assert.That(metres, Is.InRange(0.1f, 0.5f));
            Assert.LessOrEqual(burst.transform.localScale.x, 8f);
            foreach (var name in new[] { "_BaseColor", "_SecondColor", "_RingColor" })
            {
                var color = burst.sharedMaterial.GetColor(name);
                Assert.GreaterOrEqual(color.g, color.b - 0.05f, $"{name}: no pink or purple");
            }
        }

        /// <summary>The boost it pays raises its own event in the same tick, which would sound over it.</summary>
        [Test]
        public void PaidDrift_SoundsLikeADriftBoost()
        {
            var parent = _made.Add(new GameObject("Sounds")).transform;
            var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"glidezero-hit-{System.Guid.NewGuid():N}.json");
            var sounds = GameSounds.Create(parent, null, new SoundSettings(path), ArtLibrary.Load());
            sounds.OnEvents(new[] { Of(SimEventType.DriftEnded, 0, 1), Of(SimEventType.BoostStarted) }, 0);
            Assert.AreEqual("sound-drift-boost", sounds.Last.clip.name);
            sounds.OnEvents(new[] { Of(SimEventType.BoostStarted) }, 0);
            Assert.AreEqual("sound-boost", sounds.Last.clip.name);
        }

        [Test]
        public void Fall_OfThePlayerOrBesideThem_Flashes()
        {
            var (chase, _) = MakeCamera(TrackLibrary.BackAlleys());
            chase.OnEvents(new[] { Of(SimEventType.WallHit), Of(SimEventType.Stumbled) });
            Assert.IsFalse(chase.Flash.Showing, "a stumble");
            chase.OnEvents(new[] { Of(SimEventType.WallHit), Of(SimEventType.Fell) });
            Assert.IsTrue(chase.Flash.Showing, "the player's own fall");

            // The two stand next to each other on the grid.
            chase.ClearEffects();
            chase.OnEvents(new[] { Of(SimEventType.Fell, 1) });
            Assert.IsTrue(chase.Flash.Showing, "right beside the player");
        }

        [Test]
        public void Water_SplashesWhereTheRiderIs()
        {
            var (effects, items) = MakeEffects();
            var track = TrackLibrary.BackAlleys();
            var rider = RiderState.AtGrid(track, 0);
            effects.ViewAt(0).Render(in rider, in rider, 1f);
            var at = effects.ViewAt(0).RoadPoint;
            effects.OnEvents(new[] { Of(SimEventType.HitWater) });
            effects.Render(items, Frame);
            Assert.AreEqual(1, effects.LiveBursts);
            var burst = effects.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Burst");
            Assert.Less(Vector3.Distance(at, burst.transform.position), 0.5f);
            var color = burst.sharedMaterial.GetColor("_SecondColor");
            Assert.Greater(color.b, color.r, "water, not dust");
        }

        [TestCase(SimEventType.SlidOnIce)]
        [TestCase(SimEventType.HitWater)]
        public void IceAndWater_AreFeltByTheCamera_WithoutAFlash(SimEventType type)
        {
            var (chase, _) = MakeCamera(TrackLibrary.BackAlleys());
            chase.OnEvents(new[] { Of(type, 1) });
            Assert.AreEqual(Vector3.zero, chase.Shake.Offset(0f), "another rider's");
            chase.OnEvents(new[] { Of(type) });
            Assert.Greater(chase.Shake.Offset(0f).magnitude, 0.02f);
            Assert.IsFalse(chase.Flash.Showing);
        }

        [Test]
        public void Fall_FarAway_DoesNothing()
        {
            var (chase, runner) = MakeCamera(TrackLibrary.BackAlleys());
            runner.View(1).transform.position += Vector3.forward * 40f;
            chase.OnEvents(new[] { Of(SimEventType.Fell, 1) });
            Assert.IsFalse(chase.Flash.Showing);
            Assert.AreEqual(Vector3.zero, chase.Shake.Offset(0f));
        }

        [Test]
        public void ClassicTracks_NeitherFlashNorShake()
        {
            var (chase, _) = MakeCamera(TrackLibrary.SkyPark());
            chase.OnEvents(new[] { Of(SimEventType.WallHit), Of(SimEventType.Crashed) });
            Assert.IsFalse(chase.Flash.Showing);
            Assert.AreEqual(Vector3.zero, chase.Shake.Offset(0f));
        }

        ImpactFlash MakeFlash() => ImpactFlash.Attach(_made.Add(new GameObject("Camera")).AddComponent<Camera>());

        [Test]
        public void Flash_ShowsOnceASecond()
        {
            var flash = MakeFlash();
            Assert.IsTrue(flash.TryShow(10f));
            Assert.IsFalse(flash.TryShow(10.05f));
            Assert.IsFalse(flash.TryShow(10.99f));
            Assert.IsTrue(flash.TryShow(11.01f));
        }

        /// <summary>Gentle on the eyes: short, thin, and only ever lighter, never the picture turned round.</summary>
        [Test]
        public void Flash_IsShortAndThin()
        {
            var flash = MakeFlash();
            Assert.IsTrue(flash.TryShow(5f));
            Assert.Greater(flash.Cover, 0.2f, "it can be seen");
            for (var t = 0f; t < 0.12f; t += 0.005f)
            {
                flash.Draw(5f + t);
                Assert.That(flash.Cover, Is.InRange(0f, 0.4f), $"at {t}");
            }
            flash.Draw(5.12f);
            Assert.IsFalse(flash.Showing);
            Assert.AreEqual(0f, flash.Cover);
            foreach (var drawn in flash.GetComponentsInChildren<Renderer>(true))
            {
                var material = drawn.sharedMaterial;
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.SrcAlpha, material.GetFloat("_SrcBlend"));
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha, material.GetFloat("_DstBlend"));
            }
        }

        [Test]
        public void Shake_IsSmallAndSoonOver()
        {
            var shake = new CameraShake();
            Assert.AreEqual(Vector3.zero, shake.Offset(1f));
            for (var i = 0; i < 5; i++) shake.Add(1f);
            var most = 0f;
            for (var t = 0f; t < 0.4f; t += 0.002f) most = Mathf.Max(most, shake.Offset(1f + t).magnitude);
            Assert.That(most, Is.InRange(0.15f, 0.35f));
            Assert.AreEqual(Vector3.zero, shake.Offset(1.4f));
        }

        [Test]
        public void Shake_SmallKnockDoesNotCutABigOneShort()
        {
            var one = new CameraShake();
            var both = new CameraShake();
            one.Add(1f);
            both.Add(1f);
            one.Offset(0f);
            both.Offset(0f);
            both.Add(0.1f);
            for (var t = 0f; t < 0.1f; t += 0.01f)
            {
                Assert.Greater(one.Offset(t).magnitude, 0f);
                Assert.GreaterOrEqual(both.Offset(t).magnitude, one.Offset(t).magnitude - 1e-4f);
            }
        }

        [Test]
        public void ClearEffects_LeavesNothingForTheNextRace()
        {
            var (chase, _) = MakeCamera(TrackLibrary.BackAlleys());
            chase.OnEvents(new[] { Of(SimEventType.Fell) });
            chase.ClearEffects();
            Assert.IsFalse(chase.Flash.Showing);
            Assert.AreEqual(Vector3.zero, chase.Shake.Offset(0f));
            chase.OnEvents(new[] { Of(SimEventType.Fell) });
            Assert.IsTrue(chase.Flash.Showing, "the wait for the next flash starts again too");
        }

        [Test]
        public void EveryHit_SoundsLikeItself()
        {
            var art = ArtLibrary.Load();
            var track = TrackLibrary.BackAlleys();
            var ids = new List<string>
            {
                GameSounds.SoundFor(SimEventType.DriftCharged, 1), GameSounds.SoundFor(SimEventType.DriftCharged, 2),
                GameSounds.SoundFor(SimEventType.DriftEnded, 1), GameSounds.SoundFor(SimEventType.Stumbled, 0),
                GameSounds.SoundFor(SimEventType.Fell, 0), GameSounds.SoundFor(SimEventType.Shoved, 0),
                GameSounds.Slide, GameSounds.Scrape,
                GameSounds.SoundFor(SimEventType.SlidOnIce, 0), GameSounds.SoundFor(SimEventType.HitWater, 0),
            };
            foreach (var kind in new[] { ObstacleKind.Barrel, ObstacleKind.TyreStack, ObstacleKind.ConcreteBlock })
                ids.Add(GameSounds.SoundFor(SimEventType.ObstacleHit,
                    Enumerable.Range(0, track.Obstacles.Count).First(i => track.Obstacles[i].Kind == kind), track));
            CollectionAssert.AllItemsAreNotNull(ids);
            CollectionAssert.AllItemsAreUnique(ids);
            foreach (var id in ids) Assert.IsNotNull(art.Sound(id), id);
            Assert.IsNull(GameSounds.SoundFor(SimEventType.DriftEnded, 0), "nothing was paid");
        }

        [TestCase(ObstacleKind.Laser, "sound-laser")]
        [TestCase(ObstacleKind.SlidingBarrier, "sound-wall")]
        public void TimedHazards_SoundLikeThemselves(ObstacleKind kind, string sound)
        {
            var track = TrackLibrary.NeonCity();
            var hit = Enumerable.Range(0, track.Obstacles.Count).First(i => track.Obstacles[i].Kind == kind);
            Assert.AreEqual(sound, GameSounds.SoundFor(SimEventType.ObstacleHit, hit, track));
            Assert.IsNotNull(ArtLibrary.Load().Sound(sound));
        }

        [Test]
        public void Scrape_IsAWallHitThatOnlyGrazes()
        {
            var events = new[] { Of(SimEventType.WallHit), Of(SimEventType.WallHit, 1), Of(SimEventType.Fell, 1) };
            Assert.IsTrue(HitEvents.IsScrape(events, 0));
            Assert.IsFalse(HitEvents.IsScrape(events, 1));
            Assert.IsFalse(HitEvents.IsScrape(events, 2));
        }

        [TestCase(0f, 0, false, 0f)]
        [TestCase(0.5f, 0, true, 0f)]
        public void Slide_IsHeardOnTheRoadOnly(float slip, int drift, bool airborne, float expected)
        {
            var r = new RiderState { Speed = 25f, Slip = slip, DriftSide = (sbyte)drift, Airborne = airborne };
            Assert.AreEqual(expected, GameSounds.SlideLoudness(in r));
            r = new RiderState { Speed = 25f, DriftSide = 1, Slip = 0.5f };
            Assert.Greater(GameSounds.SlideLoudness(in r), 0f);
        }
    }
}
