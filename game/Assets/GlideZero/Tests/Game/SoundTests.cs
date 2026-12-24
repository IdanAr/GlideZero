using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Boot;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace GlideZero.Game.Tests
{
    public class SoundTests
    {
        string _path;
        GameObject _parent;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), $"glidezero-sound-{Guid.NewGuid():N}.json");
            _parent = new GameObject("SoundTests");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_parent);
            File.Delete(_path);
        }

        GameSounds Make() => GameSounds.Create(_parent.transform, null, new SoundSettings(_path), ArtLibrary.Load());

        [Test]
        public void EveryEvent_HasASound()
        {
            var art = ArtLibrary.Load();
            foreach (SimEventType type in Enum.GetValues(typeof(SimEventType)))
            {
                // A value every event can have: a drift is heard only when it pays.
                var id = GameSounds.SoundFor(type, 1);
                Assert.AreNotEqual(GameSounds.Silent.Contains(type), id != null, $"{type}: a sound, or listed as silent");
                if (id != null) Assert.IsNotNull(art.Sound(id), $"{type}: {id}");
            }
            Assert.AreEqual("sound-shockwave", GameSounds.SoundFor(SimEventType.ItemUsed, (int)ItemType.Shockwave));
            var others = TrackLibrary.All.Select(track => GameSounds.MusicFor(track.Id))
                .Concat(new[] { "sound-shockwave", GameSounds.Hum, GameSounds.Count });
            foreach (var id in others) Assert.IsNotNull(art.Sound(id), id);
        }

        [Test]
        public void OtherRiders_AreQuieter()
        {
            var own = GameSounds.Loudness(true, 0f);
            var near = GameSounds.Loudness(false, 2f);
            var far = GameSounds.Loudness(false, 30f);
            Assert.AreEqual(1f, own);
            Assert.Less(near, own);
            Assert.Less(far, near);
            Assert.Greater(far, 0f);
            Assert.AreEqual(0f, GameSounds.Loudness(false, 200f));
        }

        [Test]
        public void OnEvents_PlaysThePlayersOwn_AtTheChosenVolume()
        {
            var sounds = Make();
            sounds.Settings.Effects = 0.5f;
            sounds.OnEvents(new[] { new SimEvent(SimEventType.Crashed, 0) }, 0);
            Assert.AreEqual("sound-crash", sounds.Last.clip.name);
            Assert.AreEqual(0.5f, sounds.Last.volume, 1e-4f);

            // Somebody else's lap is nobody's news.
            sounds.OnEvents(new[] { new SimEvent(SimEventType.LapCompleted, 3) }, 0);
            Assert.AreEqual("sound-crash", sounds.Last.clip.name);
        }

        /// <summary>The one it is thrown at has to raise a shield in time, however far off the thrower is.</summary>
        [TestCase(SimEventType.ItemUsed)]
        [TestCase(SimEventType.LightningHit)]
        public void LightningBall_IsHeardByBothItConcerns(SimEventType type)
        {
            var sounds = Make();
            sounds.OnEvents(new[] { new SimEvent(type, 3, 2, (int)ItemType.Lightning) }, 0);
            Assert.IsNull(sounds.Last, "between two others far off");
            sounds.OnEvents(new[] { new SimEvent(type, 3, 0, (int)ItemType.Lightning) }, 0);
            Assert.IsNotNull(sounds.Last);
            Assert.AreEqual(sounds.Settings.Effects, sounds.Last.volume, 1e-4f);
        }

        [Test]
        public void Pause_LowersTheMusic_AndStopsTheHum()
        {
            var sounds = Make();
            var track = TrackLibrary.All[1].Id;
            sounds.Show(GameScreen.Racing, track);
            Assert.AreEqual(GameSounds.MusicFor(track), sounds.Music.clip.name);
            var racing = sounds.Music.volume;
            Assert.Greater(racing, 0f);
            Assert.IsTrue(sounds.Humming);

            sounds.Show(GameScreen.Paused, track);
            Assert.Less(sounds.Music.volume, racing);
            Assert.Greater(sounds.Music.volume, 0f);
            Assert.IsFalse(sounds.Humming);

            sounds.Show(GameScreen.Racing, track);
            Assert.AreEqual(racing, sounds.Music.volume, 1e-4f);
            Assert.IsTrue(sounds.Humming);

            sounds.Settings.Music = 0f;
            Assert.AreEqual(0f, sounds.Music.volume);
            sounds.Show(GameScreen.MainMenu, TrackLibrary.All[0].Id);
            Assert.AreEqual(GameSounds.MusicFor(TrackLibrary.All[0].Id), sounds.Music.clip.name);
            Assert.IsFalse(sounds.Humming);
        }

        [Test]
        public void Hum_RisesWithSpeed()
        {
            Assert.Less(GameSounds.HumPitch(0f), GameSounds.HumPitch(15f));
            Assert.Less(GameSounds.HumPitch(15f), GameSounds.HumPitch(30f));
            Assert.AreEqual(GameSounds.HumPitch(1000f), GameSounds.HumPitch(500f));
            Assert.AreEqual(GameSounds.HumPitch(-3f), GameSounds.HumPitch(3f));
        }

        [Test]
        public void Settings_SurviveARestart()
        {
            var settings = new SoundSettings(_path);
            Assert.AreEqual(0.8f, settings.Effects);
            Assert.AreEqual(0.5f, settings.Music);
            settings.Effects = 0.3f;
            settings.Music = 7f;

            var next = new SoundSettings(_path);
            Assert.AreEqual(0.3f, next.Effects, 1e-5f);
            Assert.AreEqual(1f, next.Music);
        }

        [TestCase("")]
        [TestCase("{\"effects\":")]
        [TestCase("[]")]
        [TestCase("{\"effects\":\"loud\",\"music\":{}}")]
        public void CorruptSettings_UseDefaults(string text)
        {
            File.WriteAllText(_path, text);
            LogAssert.ignoreFailingMessages = true;
            var settings = new SoundSettings(_path);
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(0.8f, settings.Effects);
            Assert.AreEqual(0.5f, settings.Music);
            settings.Music = 0.2f;
            Assert.AreEqual(0.2f, new SoundSettings(_path).Music, 1e-5f);
        }

        [Test]
        public void Sounds_DoNotAllocate()
        {
            var sounds = Make();
            var track = TrackLibrary.All[0].Id;
            sounds.Show(GameScreen.Racing, track);
            var events = new List<SimEvent>();
            foreach (SimEventType type in Enum.GetValues(typeof(SimEventType)))
            {
                events.Add(new SimEvent(type, 0));
                events.Add(new SimEvent(type, 1));
            }
            // Everything once first: only a race under way counts.
            sounds.OnEvents(events, 0);
            sounds.Refresh();
            Assert.That(() =>
            {
                sounds.Show(GameScreen.Racing, track);
                sounds.OnEvents(events, 0);
                sounds.Refresh();
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
