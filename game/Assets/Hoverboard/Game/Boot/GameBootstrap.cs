using System;
using System.Collections.Generic;
using System.IO;
using Hoverboard.Game.Cameras;
using Hoverboard.Game.Inputs;
using Hoverboard.Game.Persistence;
using Hoverboard.Game.Race;
using Hoverboard.Game.UI;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hoverboard.Game.Boot
{
    /// <summary>
    /// The one object of the Boot scene. It makes everything else, moves between the
    /// screens and puts each race on the track.
    /// </summary>
    // After the input reader, so that a frame's presses are all in before they are acted
    // on; before the race runner, so that a new or paused race starts from this frame.
    [DefaultExecutionOrder(-50)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        const int LocalRider = 0;
        // South is trick 1 and Confirm, so a press meant as a trick mustn't restart.
        const float ResultsConfirmDelay = 0.75f;
        static readonly Color MenuSky = new Color(0.08f, 0.1f, 0.2f);

        string _medalPath;

        Camera _camera;
        ChaseCamera _chase;
        Light _sun;
        PlayerInputReader _reader;
        RaceRunner _runner;
        WorldLook _look;
        TrackView _trackView;
        RaceConfig _config;
        UiKit _ui;
        StatDebugPanel _tuning;
        Hud _hud;
        PauseScreen _pause;
        ResultsScreen _results;
        Action _pending;
        GameScreen _screen;
        bool _confirmPressed;
        bool _pausePressed;
        float _resultsAt;
        uint _seed;
        bool _unattended;
        bool _listeningForDevices;

        public GameFlow Flow { get; private set; }
        public RaceRunner Runner => _runner;
        internal ChaseCamera Chase => _chase;
        internal ScreenHost Screens { get; private set; }

        /// <summary>
        /// Where records are kept. Set it before the object is first active to keep a
        /// test away from the player's own file.
        /// </summary>
        public string MedalPath
        {
            get => _medalPath ?? Path.Combine(Application.persistentDataPath, "medals.json");
            set => _medalPath = value;
        }

        void Awake()
        {
            var cameraObject = Child("Camera");
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = MenuSky;

            _sun = Child("Sun").AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;

            _reader = Child("Input").AddComponent<PlayerInputReader>();
            _runner = Child("Race").AddComponent<RaceRunner>();
            _runner.Latch = _reader.Latch;
            _chase = cameraObject.AddComponent<ChaseCamera>();
            _chase.Runner = _runner;
            cameraObject.AddComponent<CameraOverlay>().Visible =
                () => Flow == null || Flow.Current == GameScreen.Racing;

            // Smoke and showcase runs have no screens, and so never touch the player's records.
            var args = Environment.GetCommandLineArgs();
            var smoke = SmokeRun.Requested(args);
            var showcase = !smoke && Showcase.Folder(args, "/") != null;
            _unattended = smoke || showcase;
            if (smoke) gameObject.AddComponent<SmokeRun>().Boot = this;
            if (showcase) gameObject.AddComponent<Showcase>().Boot = this;
            if (_unattended) return;

            var medals = new MedalStore(MedalPath);
            Flow = new GameFlow(medals);
            _seed = unchecked((uint)Environment.TickCount);

            _ui = new UiKit();
            Screens = ScreenHost.Create(transform, Flow, medals, _sun);
            Screens.Menu.StartPressed += () => _pending = StartFromMenu;
            Screens.Menu.QuitPressed += Application.Quit;
            Screens.Loadout.ConfirmPressed += () => _pending = ConfirmLoadout;
            Screens.Loadout.BackPressed += () => _pending = BackToMenu;
            _hud = new Hud(_runner, medals);
            _pause = new PauseScreen();
            _pause.ResumePressed += () => _pending = TogglePause;
            _pause.RestartPressed += () => _pending = Restart;
            _pause.MenuPressed += () => _pending = BackToMenu;
            _results = new ResultsScreen();
            _results.RestartPressed += () => _pending = Restart;
            _results.MenuPressed += () => _pending = BackToMenu;

            var diagnostics = Child("Diagnostics");
            _tuning = diagnostics.AddComponent<StatDebugPanel>();
            _tuning.Flow = Flow;
            _tuning.Reader = _reader;
            Screens.Blocked = () => _tuning.IsOpen;
            diagnostics.AddComponent<PerfOverlay>();

            _runner.RaceFinished += OnRaceFinished;
            _reader.ConfirmPressed += OnConfirm;
            _reader.PausePressed += OnPause;
            _reader.CameraPressed += OnCameraPressed;
            InputSystem.onDeviceChange += OnDeviceChange;
            _listeningForDevices = true;
        }

        void OnDestroy()
        {
            if (_listeningForDevices) InputSystem.onDeviceChange -= OnDeviceChange;
            _listeningForDevices = false;
            Time.timeScale = 1f;
            ClearTrack();
            _ui?.Destroy();
        }

        void Update()
        {
            if (_unattended) return;

            // Button clicks come from the screens and presses from input callbacks; both are
            // acted on here, where objects can safely come and go.
            var action = _pending;
            _pending = null;
            if (_pausePressed) action = TogglePause;
            else if (_confirmPressed && action == null) action = ConfirmedByKey();
            _pausePressed = _confirmPressed = false;
            action?.Invoke();

            if (Flow.Current != _screen)
            {
                _screen = Flow.Current;
                Screens.Show(_screen);
            }
            if (Flow.Current == GameScreen.Racing) _hud.Tick(Time.deltaTime);
            _chase.LookBack = Flow.Current == GameScreen.Racing && _reader.LookBackHeld;
        }

        void OnGUI()
        {
            if (Flow == null) return;
            _ui.Begin();
            switch (Flow.Current)
            {
                case GameScreen.Racing:
                    _hud.Draw(_ui);
                    break;
                case GameScreen.Paused:
                    _hud.Draw(_ui);
                    _pause.Draw(_ui);
                    break;
                case GameScreen.Results:
                    _results.Draw(_ui);
                    break;
            }
        }

        void OnConfirm()
        {
            // Judged by the screen at the time of the press: in a race it is a trick.
            if (!_tuning.IsOpen && IsStopped(Flow.Current)) _confirmPressed = true;
        }

        static bool IsStopped(GameScreen screen) => screen == GameScreen.Paused || screen == GameScreen.Results;

        // Esc on the loadout is its way back.
        void OnPause() => _pausePressed = Flow.Current == GameScreen.Racing || Flow.Current == GameScreen.Paused;

        // The camera stays as it was left from race to race, until the game is closed.
        void OnCameraPressed()
        {
            if (Flow.Current == GameScreen.Racing) _chase.NextMode();
        }

        // Switching to another window or losing the controller mid-race pauses it, as Esc would.
        void OnApplicationFocus(bool focused)
        {
            if (!focused) AutoPause();
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Removed && device is Gamepad) AutoPause();
        }

        /// <summary>Pauses a race that is running; does nothing anywhere else, nor in a smoke or showcase run.</summary>
        public void AutoPause()
        {
            if (_unattended || Flow == null || Flow.Current != GameScreen.Racing) return;
            TogglePause();
        }

        // For the two screens that have no selected button yet.
        Action ConfirmedByKey()
        {
            switch (Flow.Current)
            {
                case GameScreen.Paused: return TogglePause;
                case GameScreen.Results:
                    return Time.unscaledTime - _resultsAt >= ResultsConfirmDelay ? Restart : (Action)null;
                default: return null;
            }
        }

        void StartFromMenu() =>
            Flow.ChooseRace(Screens.Menu.Track, Screens.Menu.Mode, Screens.Menu.BotLevel);

        /// <summary>From the loadout screen onto the track.</summary>
        public void ConfirmLoadout() => Race(Flow.ConfirmLoadout(NextSeed()));

        /// <summary>The same race again, from the pause or results screen.</summary>
        public void Restart() => Race(Flow.Restart(NextSeed()));

        /// <summary>Pauses a race or resumes it; does nothing on other screens.</summary>
        public void TogglePause()
        {
            var wasPaused = Flow.Current == GameScreen.Paused;
            Flow.TogglePause();
            Time.timeScale = Flow.Current == GameScreen.Paused ? 0f : 1f;
            // What was pressed to get back isn't for the race.
            if (wasPaused) _reader.Latch.Consume();
        }

        public void BackToMenu()
        {
            Flow.BackToMenu();
            Time.timeScale = 1f;
            _runner.End();
            ClearTrack();
            _camera.backgroundColor = MenuSky;
            Screens.Menu.Refresh();
        }

        uint NextSeed() => unchecked(++_seed);

        void Race(RaceConfig config)
        {
            _config = config;
            Stage(config, LocalRider);
            _reader.Latch.Consume();
            _hud.Begin(config);
        }

        /// <summary>A race nobody rides, for the smoke and showcase runs.</summary>
        internal void Spectate(RaceConfig config) => Stage(config, -1);

        void Stage(RaceConfig config, int localRider)
        {
            Time.timeScale = 1f;
            _runner.End();
            ClearTrack();

            _look = config.Track.IsNight ? WorldLook.Night() : WorldLook.Day();
            _trackView = TrackMeshBuilder.Build(config.Track, _look);
            _trackView.transform.SetParent(transform, false);
            WorldView.Build(_trackView.transform, config.Track, _look);
            _look.ApplyToScene(_camera, _sun);

            _runner.Begin(config, localRider, _trackView);
        }

        void ClearTrack()
        {
            // At once, as everywhere in the views, so nothing doomed is drawn or found.
            if (_trackView != null) DestroyImmediate(_trackView.gameObject);
            _trackView = null;
            _look?.DestroyMaterials();
            _look = null;
            WorldLook.ClearFromScene(_camera);
            // Back to the menu or on to another race: no streaks left over from this one.
            _chase.ClearBoost();
        }

        void OnRaceFinished(RaceResult result)
        {
            if (Flow.Current != GameScreen.Racing && Flow.Current != GameScreen.Paused) return;
            Flow.RaceEnded(result);
            Time.timeScale = 1f;
            _results.Show(Flow, _config.Riders);
            _resultsAt = Time.unscaledTime;
        }

        GameObject Child(string childName)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child;
        }
    }
}
