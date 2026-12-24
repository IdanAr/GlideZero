using System.Collections;
using System.Collections.Generic;
using GlideZero.Game.Cameras;
using GlideZero.Game.Race;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GlideZero.Game.PlayTests
{
    public class RaceRunnerPlayTests
    {
        const int Timeout = 6000;
        /// <summary>From the default camera, B, to the rider it looks at.</summary>
        static readonly float ChaseDistance =
            Mathf.Sqrt(CameraModes.RaisedChase.Back * CameraModes.RaisedChase.Back
                + CameraModes.RaisedChase.Up * CameraModes.RaisedChase.Up);

        readonly List<Object> _made = new List<Object>();
        WorldLook _look;
        float _captureDeltaTime;
        TrackView _trackView;
        RaceRunner _runner;
        Camera _camera;
        ChaseCamera _chase;

        [SetUp]
        public void SetUp()
        {
            _captureDeltaTime = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60f;
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _made)
                if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
            _look?.DestroyMaterials();
            _look = null;
            Time.captureDeltaTime = _captureDeltaTime;
            Time.timeScale = 1f;
        }

        void BuildScene(TrackDefinition track)
        {
            _look = track.IsNight ? WorldLook.Night() : WorldLook.Day();
            _trackView = TrackMeshBuilder.Build(track, _look);
            _made.Add(_trackView.gameObject);

            var sunObject = new GameObject("Sun");
            _made.Add(sunObject);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;

            var cameraObject = new GameObject("Camera");
            _made.Add(cameraObject);
            _camera = cameraObject.AddComponent<Camera>();
            _look.ApplyToScene(_camera, sun);

            var runnerObject = new GameObject("Runner");
            _made.Add(runnerObject);
            _runner = runnerObject.AddComponent<RaceRunner>();

            _chase = cameraObject.AddComponent<ChaseCamera>();
            _chase.Runner = _runner;
            // It follows the riders exactly, where A glides after them.
            _chase.SetMode(CameraMode.RaisedChase);
        }

        static int Puddles(Transform parent)
        {
            var active = 0;
            foreach (Transform child in parent)
                if (child.gameObject.activeSelf && child.name.StartsWith("Slick ")) active++;
            return active;
        }

        static RaceConfig Config(TrackDefinition track, int riders, int humans,
            RaceMode mode = RaceMode.Solo)
        {
            var entries = new RiderEntry[riders];
            for (var i = 0; i < riders; i++)
            {
                entries[i] = new RiderEntry
                {
                    Name = $"rider {i}",
                    Stats = RiderStats.Full,
                    Board = Boards.All[i % Boards.All.Count],
                    Loadout = new[] { 0, 1, 2, 3 },
                    IsBot = i >= humans,
                    Difficulty = (BotDifficulty)(i % 3),
                    Look = RiderLook.Whole(i),
                };
            }
            return new RaceConfig
            {
                Track = track,
                Mode = mode,
                Riders = entries,
                Seed = 7,
                Tuning = new TuningSet(),
                Tricks = TrickCatalog.Default,
            };
        }

        /// <summary>Camera A is far off: shadows and rain have to reach the road from there, and only then.</summary>
        [UnityTest]
        public IEnumerator CameraA_FarOff_KeepsShadowsAndRainOnTheRoad()
        {
            var track = TrackLibrary.NeonCity().WithLaps(1);
            BuildScene(track);
            _runner.Begin(Config(track, 2, 0), -1, _trackView);
            yield return null;
            var usual = ShadowReach.Metres;
            Assert.AreEqual(_camera.transform.position, _chase.NearEye, "B is near already");

            _chase.SetMode(CameraMode.QuarterView);
            yield return null;
            yield return null;
            var rider = _runner.View(_chase.Target).transform.position;
            var away = Vector3.Distance(_camera.transform.position, rider);
            Assert.Greater(ShadowReach.Metres, away + 40f, "shadows to the top of the picture");
            Assert.Less(Vector3.Distance(_chase.NearEye, rider), away / 2f, "rain near the road");

            _chase.SetMode(CameraMode.RaisedChase);
            yield return null;
            yield return null;
            Assert.AreEqual(usual, ShadowReach.Metres, "as before in B");

            _chase.SetMode(CameraMode.QuarterView);
            yield return null;
            yield return null;
            _chase.ClearEffects();
            Assert.AreEqual(usual, ShadowReach.Metres, "as before when the race is left");
            yield return null;
            yield return null;
            Object.DestroyImmediate(_camera.gameObject);
            Assert.AreEqual(usual, ShadowReach.Metres, "as before with no race camera");
        }

        [UnityTest]
        public IEnumerator SixBots_OneLapSkyPark_FinishesAndRaisesRaceFinished()
        {
            var track = TrackLibrary.SkyPark().WithLaps(1);
            BuildScene(track);
            var finished = new List<RaceResult>();
            _runner.RaceFinished += finished.Add;
            _runner.Begin(Config(track, 6, 0), -1, _trackView);

            Assert.AreEqual(6, _runner.GetComponentsInChildren<RiderView>().Length);

            var frames = 0;
            var cameraChecked = false;
            var leader = Vector3.zero;
            var effects = _runner.GetComponentInChildren<RaceEffects>();
            var mostHazards = 0;
            while (finished.Count == 0 && frames < Timeout)
            {
                yield return null;
                frames++;
                var hazards = _runner.Sim.Items.Hazards.Count;
                mostHazards = Mathf.Max(mostHazards, hazards);
                Assert.AreEqual(hazards, Puddles(effects.transform), $"hazard markers, frame {frames}");
                // A test resumes after Update and before LateUpdate, so the camera it sees
                // followed the riders as they were when it last resumed.
                if (frames == 600) leader = _runner.View(_runner.Sim.Standings[0]).transform.position;
                if (frames == 601)
                {
                    // Spectating follows the leader, from 18 back and 22 up whatever the heading.
                    Assert.AreEqual(ChaseDistance, Vector3.Distance(_camera.transform.position, leader), 1e-3f);
                    Assert.AreEqual(CameraModes.RaisedChase.FovDeg, _camera.fieldOfView, 1e-3f);
                    cameraChecked = true;
                }
            }

            Assert.AreEqual(1, finished.Count, $"no RaceFinished after {frames} frames");
            TestContext.WriteLine($"RaceFinished after {frames} frames, race seconds "
                + $"{_runner.Sim.RaceSeconds:F1}, at most {mostHazards} hazards on the track");
            Assert.IsTrue(cameraChecked);
            Assert.AreSame(_runner.Sim.Result, finished[0]);
            Assert.AreEqual(6, finished[0].Order.Count);

            // It stops stepping, and doesn't raise the event again.
            var tick = _runner.Sim.Tick;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(1, finished.Count);
            Assert.AreEqual(tick, _runner.Sim.Tick);
        }

        [UnityTest]
        public IEnumerator LocalRider_LatchedThrottle_MovesAfterGo()
        {
            var track = TrackLibrary.SkyPark();
            BuildScene(track);
            _runner.Begin(Config(track, 2, 1), 0, _trackView);
            _runner.Latch.SetAxes(0f, 1f, 0f);

            var start = _runner.Sim.Rider(0).Progress;
            var frames = 0;
            while (_runner.Sim.Phase == RacePhase.Countdown && frames < Timeout)
            {
                yield return null;
                frames++;
                Assert.AreEqual(start, _runner.Sim.Rider(0).Progress, "moved before Go");
            }
            Assert.AreEqual(RacePhase.Racing, _runner.Sim.Phase);

            for (var i = 0; i < 60; i++) yield return null;

            Assert.Greater(_runner.Sim.Rider(0).Speed, 1f);
            Assert.Greater(_runner.Sim.Rider(0).Progress, start + 1f);
            // One tick a frame at 60 Hz, so the previous state is a tick behind.
            Assert.Less(_runner.PreviousState(0).Progress, _runner.Sim.Rider(0).Progress);

            // The camera follows the local rider. It moves in LateUpdate, after the test resumes.
            var rider = _runner.View(0).transform.position;
            yield return null;
            Assert.AreEqual(ChaseDistance, Vector3.Distance(_camera.transform.position, rider), 1e-3f);
        }

        [UnityTest]
        public IEnumerator LocalRider_NoThrottle_StaysOnTheGrid()
        {
            var track = TrackLibrary.SkyPark();
            BuildScene(track);
            _runner.Begin(Config(track, 1, 1, RaceMode.TimeAttack), 0, _trackView);

            var start = _runner.Sim.Rider(0).Progress;
            for (var i = 0; i < 300; i++) yield return null;
            Assert.AreEqual(RacePhase.Racing, _runner.Sim.Phase);
            Assert.AreEqual(start, _runner.Sim.Rider(0).Progress, 0.01f);
        }

        [UnityTest]
        public IEnumerator Pause_TimeScaleZero_NoTicks()
        {
            var track = TrackLibrary.SkyPark();
            BuildScene(track);
            _runner.Begin(Config(track, 6, 1), 0, _trackView);

            for (var i = 0; i < 10; i++) yield return null;
            var tick = _runner.Sim.Tick;
            Assert.Greater(tick, 0);

            Time.timeScale = 0f;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(tick, _runner.Sim.Tick);

            Time.timeScale = 1f;
            for (var i = 0; i < 10; i++) yield return null;
            Assert.Greater(_runner.Sim.Tick, tick);
        }

        /// <summary>Where every gate and barrier of the track is drawn, and which of them show.</summary>
        List<(Vector3, bool)> Hazards()
        {
            var seen = new List<(Vector3, bool)>();
            foreach (var hazard in _trackView.Hazards)
                seen.Add((hazard.Body.transform.position, hazard.Body.activeInHierarchy));
            Assert.IsNotEmpty(seen);
            return seen;
        }

        [UnityTest]
        public IEnumerator Hazards_MoveWithTheRace_StopWhenPaused_AndBeginAgain()
        {
            var track = TrackLibrary.NeonCity();
            BuildScene(track);
            var config = Config(track, 1, 1, RaceMode.TimeAttack);
            config.Tuning = TuningSet.Street();
            _runner.Begin(config, 0, _trackView);
            var first = Hazards();

            while (_runner.Sim.RaceSeconds < 1f) yield return null;
            CollectionAssert.AreNotEqual(first, Hazards());
            var shown = Mathf.Lerp(_runner.Sim.RaceSeconds - SimConstants.Dt, _runner.Sim.RaceSeconds, _runner.InterpolationAlpha);
            foreach (var hazard in _trackView.Hazards)
            {
                var o = track.Obstacles[hazard.Index];
                if (o.Kind != ObstacleKind.SlidingBarrier) continue;
                var at = TrackShapes.Point(track.Main, o.S, o.At(shown).Lateral);
                Assert.Less(Vector3.Distance(at, hazard.Body.transform.position), 0.01f, "between the last two ticks, as the riders are");
            }

            Time.timeScale = 0f;
            yield return null;
            var paused = Hazards();
            for (var i = 0; i < 10; i++) yield return null;
            CollectionAssert.AreEqual(paused, Hazards());

            Time.timeScale = 1f;
            _runner.Begin(config, 0, _trackView);
            CollectionAssert.AreEqual(first, Hazards());
        }

        [UnityTest]
        public IEnumerator Begin_Again_ReplacesTheRiderViews()
        {
            var track = TrackLibrary.SkyPark();
            BuildScene(track);
            var finished = 0;
            _runner.RaceFinished += r => finished++;
            _runner.Begin(Config(track, 6, 0), -1, _trackView);
            for (var i = 0; i < 5; i++) yield return null;

            _runner.Begin(Config(track, 3, 1), 0, _trackView);
            Assert.AreEqual(3, _runner.GetComponentsInChildren<RiderView>().Length);
            Assert.AreEqual(3, Object.FindObjectsByType<RiderView>().Length);
            Assert.AreEqual(0, _runner.Sim.Tick);
            Assert.AreEqual(1, Object.FindObjectsByType<RaceEffects>().Length);

            for (var i = 0; i < 5; i++) yield return null;
            Assert.Greater(_runner.Sim.Tick, 0);
            Assert.AreEqual(0, finished);
        }
    }
}
