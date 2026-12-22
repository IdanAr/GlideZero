using System;
using System.Collections;
using System.IO;
using Hoverboard.Game.Boot;
using Hoverboard.Game.Inputs;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Hoverboard.Game.PlayTests
{
    public class GameBootstrapPlayTests
    {
        const int Timeout = 12000;

        string _directory;
        float _captureDeltaTime;
        GameObject _game;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "hoverboard-boot-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _captureDeltaTime = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            if (_game != null) Object.DestroyImmediate(_game);
            Time.captureDeltaTime = _captureDeltaTime;
            Time.timeScale = 1f;
            Directory.Delete(_directory, true);
        }

        GameBootstrap Boot()
        {
            // Inactive until the medal path is set, so the player's file is never touched.
            _game = new GameObject("GameBootstrap");
            _game.SetActive(false);
            var boot = _game.AddComponent<GameBootstrap>();
            boot.MedalPath = Path.Combine(_directory, "medals.json");
            _game.SetActive(true);
            return boot;
        }

        [UnityTest]
        public IEnumerator Boot_MainMenuToTimeAttackRace_Finishes()
        {
            var boot = Boot();
            var flow = boot.Flow;
            yield return null;
            Assert.AreEqual(GameScreen.MainMenu, flow.Current);

            flow.ChooseRace(TrackLibrary.SkyPark().WithLaps(1), RaceMode.TimeAttack, BotDifficulty.Normal);
            yield return null;
            boot.ConfirmLoadout();

            // A bot's brain rides for the player, through the player's own latch. The
            // reader is off, or it would put the axes back to the idle keyboard's.
            var reader = boot.GetComponentInChildren<PlayerInputReader>();
            reader.enabled = false;
            var brain = new BotBrain(0, BotProfile.For(BotDifficulty.Hard), 1);
            var latch = boot.Runner.Latch;
            Assert.AreSame(reader.Latch, latch);

            var frames = 0;
            while (flow.Current == GameScreen.Racing && frames++ < Timeout)
            {
                var input = brain.Think(boot.Runner.Sim);
                latch.SetAxes(input.Steer, input.Throttle, input.Brake);
                for (var tap = 0; tap < input.TrickTaps; tap++) latch.PressTrick(input.TrickSlot);
                if (input.Boost) latch.PressBoost();
                yield return null;
            }

            Assert.AreEqual(GameScreen.Results, flow.Current);
            Assert.IsFalse(flow.Result.Order[0].Dnf);
            Assert.IsTrue(flow.NewBest);
            Assert.IsTrue(File.Exists(boot.MedalPath));

            // The results screen stays up, then the menu takes the race away.
            yield return null;
            boot.BackToMenu();
            yield return null;
            Assert.AreEqual(GameScreen.MainMenu, flow.Current);
            Assert.IsNull(boot.Runner.Sim);
        }

        [UnityTest]
        public IEnumerator Boot_PauseAndRestart_ReplaceTheRace()
        {
            var boot = Boot();
            boot.Flow.ChooseRace(TrackLibrary.NeonDistrict(), RaceMode.Solo, BotDifficulty.Easy);
            boot.ConfirmLoadout();
            for (var i = 0; i < 5; i++) yield return null;

            boot.TogglePause();
            Assert.AreEqual(0f, Time.timeScale);
            var first = boot.Runner.Sim;
            boot.Restart();

            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(GameScreen.Racing, boot.Flow.Current);
            Assert.AreNotSame(first, boot.Runner.Sim);
            Assert.AreNotEqual(first.Config.Seed, boot.Runner.Sim.Config.Seed);
            Assert.AreEqual(1, Object.FindObjectsByType<Views.TrackView>().Length);
            for (var i = 0; i < 5; i++) yield return null;
            Assert.Greater(boot.Runner.Sim.Tick, 0);
        }
    }
}
