using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Cameras;
using GlideZero.Game.Diagnostics;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Game.UI;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GlideZero.Game.Boot
{
    /// <summary>
    /// The -smoke run of a built player: a lap of six Hard bots on each track, its frame
    /// rate logged, then the game quits with 0 if every race finished and 1 otherwise.
    /// It keeps no records and never opens the player's medal file. With -screenshots [dir]
    /// it also saves a PNG of each camera mid-race on each track, into dir or ./artifacts.
    /// With -noperks the same races have no perks, to compare the frame rate.
    /// </summary>
    public sealed class SmokeRun : MonoBehaviour
    {
        const string Flag = "-smoke";
        const string ScreenshotsFlag = "-screenshots";
        const string NoPerksFlag = "-noperks";
        /// <summary>Race seconds into each track before the first screenshot.</summary>
        const float ScreenshotsFrom = 12f;
        /// <summary>Real seconds between switching camera and the shot: settled, and its name gone.</summary>
        const float ScreenshotSettle = ChaseCamera.NameSeconds + 0.3f;
        const int Riders = 6;
        const uint Seed = 1;
        const float TimeoutSeconds = 180f;
        const float OverallSeconds = 360f;
        // More than a race that runs to the timeout at 5000 frames a second.
        const int FrameCapacity = 1 << 20;

        public GameBootstrap Boot { get; set; }

        public static bool Requested(string[] args) => Array.IndexOf(args, Flag) >= 0;

        /// <summary>The folder for the camera screenshots, or null when they weren't asked for.</summary>
        public static string ScreenshotFolder(string[] args, string workingDirectory) =>
            FolderAfter(ScreenshotsFlag, args, workingDirectory);

        /// <summary>The folder given after a flag, ./artifacts if none is, or null without the flag.</summary>
        internal static string FolderAfter(string flag, string[] args, string workingDirectory)
        {
            var at = Array.IndexOf(args, flag);
            if (at < 0) return null;
            var given = at + 1 < args.Length && !args[at + 1].StartsWith("-", StringComparison.Ordinal)
                ? args[at + 1]
                : "artifacts";
            return Path.GetFullPath(Path.Combine(workingDirectory, given));
        }

        public static RaceConfig Config(TrackDefinition track) =>
            Config(track, Riders);

        public static RaceConfig Config(TrackDefinition track, bool perks) => Config(perks ? track : track.WithoutItemBoxes());

        /// <summary>How often each perk was used, by its number in ItemType.</summary>
        internal static string PerksLine(string trackId, int[] used)
        {
            var line = "SMOKE perks track=" + trackId;
            foreach (ItemType item in Enum.GetValues(typeof(ItemType)))
                if (item != ItemType.None) line += $" {item}={used[(int)item].ToString(CultureInfo.InvariantCulture)}";
            return line;
        }

        public static RaceConfig Config(TrackDefinition track, int count)
        {
            var street = track.Rules == RidingRules.Street;
            var looks = StreetLooks.Rivals(0, 0, ArtLibrary.Load().StreetOutfits.Count, Riders - 1);
            var riders = new List<RiderEntry>();
            for (var i = 0; i < count; i++)
                riders.Add(new RiderEntry
                {
                    Name = $"Bot {i + 1}",
                    Board = Boards.Allround,
                    Loadout = new[] { 0, 1, 2, 4 },
                    IsBot = true,
                    Difficulty = BotDifficulty.Hard,
                    Look = !street ? RiderLook.Whole(i % 3) : i == 0 ? Mixed((0, 0)) : Mixed(looks[i - 1]),
                });
            return new RaceConfig
            {
                Track = track.WithLaps(1),
                Mode = RaceMode.Solo,
                Riders = riders,
                Seed = Seed,
                Tuning = TuningSet.For(track.Rules),
                Tricks = TrickCatalog.Default,
            };
        }

        /// <summary>Everybody in somebody else's trousers and shoes, which is the most there is to draw.</summary>
        static RiderLook Mixed((int outfit, int colours) look)
        {
            Worn From(int next) => new Worn((look.outfit + next) % StreetLooks.Characters, look.colours);
            return new RiderLook(look.outfit, From(1), From(2), From(3));
        }

        /// <summary>What a track's pictures start with.</summary>
        internal static string ShotPrefix(TrackDefinition track) =>
            track.Rules == RidingRules.Street ? track.Id + "-" : track.IsNight ? "night-" : "";

        internal static bool OutOfTime(float seconds) => seconds > OverallSeconds;

        public static string ResultLine(string trackId, FrameStats stats, bool finished) =>
            string.Format(CultureInfo.InvariantCulture, "SMOKE track={0} avg_fps={1:0.0} low1_fps={2:0.0} finished={3}",
                trackId, stats.Fps, stats.OnePercentLowFps, Text(finished));

        static string Text(bool value) => value ? "true" : "false";

        // Apart from the races, which stop silently if anything in them throws.
        void Update()
        {
            if (!OutOfTime(Time.realtimeSinceStartup)) return;
            Debug.LogError("SMOKE out of time");
            Application.Quit(1);
            enabled = false;
        }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            // Or a window that loses focus would stop, and the race with it.
            Application.runInBackground = true;
            Time.timeScale = 1f;

            var shots = ScreenshotFolder(Environment.GetCommandLineArgs(), Directory.GetCurrentDirectory());
            var allFinished = true;
            var perks = Array.IndexOf(Environment.GetCommandLineArgs(), NoPerksFlag) < 0;
            var used = new int[Enum.GetValues(typeof(ItemType)).Length];
            Boot.Runner.Ticked += events =>
            {
                for (var i = 0; i < events.Count; i++)
                    if (events[i].Type == SimEventType.ItemUsed) used[events[i].Value]++;
            };
            // With the race display, whose drawing is part of a frame. No file is there, and none is made.
            var screens = ScreenHost.Create(transform, new GameFlow(),
                new MedalStore(Path.Combine(Application.temporaryCachePath, "smoke-medals.json")),
                FindAnyObjectByType<Light>(), Boot.Runner, Boot.Chase,
                new SoundSettings(Path.Combine(Application.temporaryCachePath, "unattended-sound.json")));
            foreach (var track in TrackLibrary.All)
            {
                var config = Config(track, perks);
                Array.Clear(used, 0, used.Length);
                try
                {
                    Boot.Spectate(config);
                }
                catch (Exception e)
                {
                    // A coroutine that throws just stops, and the game would never quit.
                    Debug.LogException(e);
                    Debug.Log(ResultLine(track.Id, default, false));
                    Application.Quit(1);
                    yield break;
                }

                var started = Time.realtimeSinceStartup;
                var sim = Boot.Runner.Sim;
                screens.Hud.Begin(sim.Config, Boot.Chase.Target);
                screens.Show(GameScreen.Racing);
                var countdownTicks = Mathf.RoundToInt(config.Tuning.CountdownSeconds * SimConstants.TickRate);
                var frames = new FrameTimeWindow(FrameCapacity, float.MaxValue);

                // The frame after the track is built carries the building; drawn by the
                // next one, the look is all in place.
                yield return null;
                yield return null;
                LogLook(config.Track);

                var shotsDue = shots != null;
                while (sim.Result == null && Time.realtimeSinceStartup - started < TimeoutSeconds)
                {
                    yield return null;
                    // Racing frames only: the countdown is left out.
                    if (sim.Tick > countdownTicks) frames.Add(Time.unscaledDeltaTime);
                    if (!shotsDue || sim.RaceSeconds < ScreenshotsFrom) continue;
                    shotsDue = false;
                    yield return Screenshots(shots, ShotPrefix(track));
                }

                var finished = sim.Result != null;
                allFinished &= finished;
                Debug.Log(ResultLine(track.Id, frames.Compute(), finished));
                Debug.Log(PerksLine(track.Id, used));
            }

            Application.Quit(allFinished ? 0 : 1);
        }

        /// <summary>One PNG of each camera, and of B and C looking back, in turn as the race goes on.</summary>
        IEnumerator Screenshots(string folder, string prefix)
        {
            Directory.CreateDirectory(folder);
            var chase = Boot.Chase;
            var was = chase.Mode;
            var shots = new[]
            {
                (CameraMode.QuarterView, false, "camera-A-quarter-view.png"),
                (CameraMode.RaisedChase, false, "camera-B-raised-chase.png"),
                (CameraMode.RaisedChase, true, "camera-B-look-back.png"),
                (CameraMode.Chase, false, "camera-C-chase.png"),
                (CameraMode.Chase, true, "camera-C-look-back.png"),
            };
            foreach (var (mode, back, file) in shots)
            {
                chase.SetMode(mode);
                chase.LookBack = back;
                var until = Time.realtimeSinceStartup + ScreenshotSettle;
                while (Time.realtimeSinceStartup < until) yield return null;
                var path = Path.Combine(folder, prefix + file);
                ScreenCapture.CaptureScreenshot(path);
                // Written at the end of a frame.
                yield return null;
                yield return null;
                Debug.Log("SMOKE screenshot " + path);
            }
            chase.LookBack = false;
            chase.SetMode(was);
        }

        /// <summary>So that a shader stripped from the build shows in the log, not only as pink.</summary>
        void LogLook(TrackDefinition track)
        {
            var cam = Camera.main;
            var bloom = cam != null && cam.GetUniversalAdditionalCameraData().renderPostProcessing;

            var materials = 0;
            var broken = 0;
            foreach (var drawn in Boot.GetComponentsInChildren<Renderer>())
            foreach (var material in drawn.sharedMaterials)
            {
                materials++;
                var shader = material == null ? null : material.shader;
                if (shader == null || !shader.isSupported || shader.name == "Hidden/InternalErrorShader")
                    broken++;
            }

            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "SMOKE look track={0} night={1} bloom={2} materials={3} broken={4} screen={5}x{6}",
                track.Id, Text(track.IsNight), Text(bloom), materials, broken, Screen.width, Screen.height));
        }
    }
}
