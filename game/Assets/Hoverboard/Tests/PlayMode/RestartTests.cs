using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Hoverboard.Game.Boot;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Hoverboard.Game.PlayTests
{
    public class RestartTests
    {
        string _directory;
        GameObject _game;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "hoverboard-restart-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_game != null) Object.DestroyImmediate(_game);
            Time.timeScale = 1f;
            Directory.Delete(_directory, true);
        }

        static (int meshes, int materials, int textures, int objects, int sounds) Count() =>
            (Resources.FindObjectsOfTypeAll<Mesh>().Length, Resources.FindObjectsOfTypeAll<Material>().Length,
                Resources.FindObjectsOfTypeAll<Texture>().Length, Resources.FindObjectsOfTypeAll<GameObject>().Length,
                Resources.FindObjectsOfTypeAll<AudioSource>().Length + Resources.FindObjectsOfTypeAll<AudioClip>().Length);

        [UnityTest]
        public IEnumerator TenRestarts_LeaveNothingBehind([Values(false, true)] bool night)
        {
            _game = new GameObject("GameBootstrap");
            _game.SetActive(false);
            var boot = _game.AddComponent<GameBootstrap>();
            boot.MedalPath = Path.Combine(_directory, "medals.json");
            _game.SetActive(true);
            yield return null;

            boot.Flow.ChooseRace(night ? TrackLibrary.NeonDistrict() : TrackLibrary.SkyPark(), RaceMode.Solo,
                BotDifficulty.Normal);
            boot.ConfirmLoadout();
            var second = default((int, int, int, int, int));
            for (var restart = 1; restart <= 10; restart++)
            {
                yield return null;
                // Every effect is under way when the race is thrown away.
                var effects = _game.GetComponentInChildren<RaceEffects>();
                var events = new List<SimEvent>();
                foreach (SimEventType type in Enum.GetValues(typeof(SimEventType)))
                    for (var rider = 0; rider < boot.Runner.Sim.RiderCount; rider++)
                        events.Add(new SimEvent(type, rider, -1, (int)ItemType.Shockwave));
                effects.OnEvents(events);
                for (var i = 0; i < 2; i++) yield return null;
                boot.Restart();
                yield return null;
                if (restart == 2) second = Count();
            }
            Assert.AreEqual(second, Count());
            Assert.AreEqual(1, _game.GetComponentsInChildren<AudioListener>().Length);
            Assert.Greater(_game.GetComponentsInChildren<AudioSource>().Length, 2);
        }
    }
}
