using System;
using System.Collections.Generic;
using System.IO;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Cameras;
using GlideZero.Game.Inputs;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Game.UI;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GlideZero.Game.Boot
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
        StatDebugPanel _tuning;
        Action _pending;
        GameScreen _screen;
        bool _pausePressed;
        uint _seed;
        bool _unattended;
        bool _listeningForDevices;

        public GameFlow Flow { get; private set; }
        public RaceRunner Runner => _runner;
        internal ChaseCamera Chase => _chase;
        internal ScreenHost Screens { get; private set; }
        internal GameSounds Sounds { get; private set; }

        /// <summary>
        /// Where records are kept, and the sound settings and what is equipped beside them. Set it before the object is first active to keep a
        /// test away from the player's own file.
        /// </summary>
        public string MedalPath
        {
            get => _medalPath ?? Path.Combine(Application.persistentDataPath, "medals.json");
            set => _medalPath = value;
        }

        string Beside(string file) => Path.Combine(Path.GetDirectoryName(MedalPath), file);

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
            var art = ArtLibrary.Load();
            Flow = new GameFlow(medals, EquippedSet.Load(Beside("equipped.json"), new Locker(Beside("locker.json"), PieceCatalog.Default)));
            _seed = unchecked((uint)Environment.TickCount);

            var sound = new SoundSettings(Beside("sound.json"));
            Sounds = GameSounds.Create(transform, _runner, sound, art);
            _runner.Ticked += events => Sounds.OnEvents(events, LocalRider);
            Screens = ScreenHost.Create(transform, Flow, medals, _sun, _runner, _chase, sound);
            Screens.Menu.StartPressed += () => _pending = StartRace;
            Screens.Menu.QuitPressed += Application.Quit;
            Screens.Pause.ResumePressed += () => _pending = TogglePause;
            Screens.Pause.RestartPressed += () => _pending = Restart;
            Screens.Pause.MenuPressed += () => _pending = BackToMenu;
            Screens.Results.RestartPressed += () => _pending = Restart;
            Screens.Results.MenuPressed += () => _pending = BackToMenu;

            var diagnostics = Child("Diagnostics");
            _tuning = diagnostics.AddComponent<StatDebugPanel>();
            _tuning.Flow = Flow;
            _tuning.Reader = _reader;
            Screens.Blocked = () => _tuning.IsOpen;
            diagnostics.AddComponent<PerfOverlay>();

            _runner.RaceFinished += OnRaceFinished;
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
        }

        void Update()
        {
            if (_unattended) return;

            PayAtTheLine();

            // Button clicks come from the screens and presses from input callbacks; both are
            // acted on here, where objects can safely come and go.
            var action = _pending;
            _pending = null;
            if (_pausePressed) action = TogglePause;
            _pausePressed = false;
            action?.Invoke();

            if (Flow.Current != _screen)
            {
                _screen = Flow.Current;
                Screens.Show(_screen);
            }
            // The menu plays the music of the track chosen there.
            Sounds.Show(_screen, Flow.Track.Id);
            _chase.LookBack = Flow.Current == GameScreen.Racing && _reader.LookBackHeld;
        }

        /// <summary>Before anything else is acted on, so that leaving in the same moment costs nothing.</summary>
        void PayAtTheLine()
        {
            if (Flow.Place > 0 || Flow.Current != GameScreen.Racing && Flow.Current != GameScreen.Paused) return;
            var sim = _runner.Sim;
            if (sim == null || sim.Rider(LocalRider).FinishTick < 0) return;
            var place = 1;
            while (sim.Standings[place - 1] != LocalRider) place++;
            Flow.PlayerFinished(place);
        }

        // Esc in the menu is its way back.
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

        /// <summary>From the menu onto the track.</summary>
        public void StartRace() => Race(Flow.Start(NextSeed()));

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
        }

        uint NextSeed() => unchecked(++_seed);

        void Race(RaceConfig config)
        {
            _config = config;
            Stage(config, LocalRider);
            _reader.Latch.Consume();
            Screens.Hud.Begin(config, LocalRider);
        }

        /// <summary>A race nobody rides, for the smoke and showcase runs.</summary>
        internal void Spectate(RaceConfig config) => Stage(config, -1);

        void Stage(RaceConfig config, int localRider)
        {
            Time.timeScale = 1f;
            _runner.End();
            ClearTrack();

            _look = WorldLook.For(config.Track);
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
            // Back to the menu or on to another race: no streaks or flash left over from this one.
            _chase.ClearEffects();
        }

        internal void OnRaceFinished(RaceResult result)
        {
            if (Flow.Current != GameScreen.Racing && Flow.Current != GameScreen.Paused) return;
            Flow.RaceEnded(result);
            Time.timeScale = 1f;
            Screens.Results.Show(Flow, _config.Riders, LocalRider);
        }

        GameObject Child(string childName)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            return child;
        }
    }
}
