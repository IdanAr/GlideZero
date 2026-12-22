using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hoverboard.Game.Diagnostics;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Hoverboard.Game.Boot
{
    /// <summary>
    /// The -smoke run of a built player: a lap of six Hard bots on each track, its frame
    /// rate logged, then the game quits with 0 if both races finished and 1 otherwise.
    /// It keeps no records and never opens the player's medal file.
    /// </summary>
    public sealed class SmokeRun : MonoBehaviour
    {
        const string Flag = "-smoke";
        const int Riders = 6;
        const uint Seed = 1;
        const float TimeoutSeconds = 180f;
        // More than a race that runs to the timeout at 5000 frames a second.
        const int FrameCapacity = 1 << 20;

        public GameBootstrap Boot { get; set; }

        public static bool Requested(string[] args) => Array.IndexOf(args, Flag) >= 0;

        public static RaceConfig Config(TrackDefinition track)
        {
            var riders = new List<RiderEntry>();
            for (var i = 0; i < Riders; i++)
                riders.Add(new RiderEntry
                {
                    Name = $"Bot {i + 1}",
                    Board = Boards.Allround,
                    Loadout = new[] { 0, 1, 2, 4 },
                    IsBot = true,
                    Difficulty = BotDifficulty.Hard,
                    Outfit = i % 3,
                });
            return new RaceConfig
            {
                Track = track.WithLaps(1),
                Mode = RaceMode.Solo,
                Riders = riders,
                Seed = Seed,
                Tuning = new TuningSet(),
                Tricks = TrickCatalog.Default,
            };
        }

        public static string ResultLine(string trackId, FrameStats stats, bool finished) =>
            string.Format(CultureInfo.InvariantCulture, "SMOKE track={0} avg_fps={1:0.0} low1_fps={2:0.0} finished={3}",
                trackId, stats.Fps, stats.OnePercentLowFps, Text(finished));

        static string Text(bool value) => value ? "true" : "false";

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            // Or a window that loses focus would stop, and the race with it.
            Application.runInBackground = true;
            Time.timeScale = 1f;

            var allFinished = true;
            foreach (var track in new[] { TrackLibrary.SkyPark(), TrackLibrary.NeonDistrict() })
            {
                var config = Config(track);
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
                var countdownTicks = Mathf.RoundToInt(config.Tuning.CountdownSeconds * SimConstants.TickRate);
                var frames = new FrameTimeWindow(FrameCapacity, float.MaxValue);

                // The frame after the track is built carries the building; drawn by the
                // next one, the look is all in place.
                yield return null;
                yield return null;
                LogLook(config.Track);

                while (sim.Result == null && Time.realtimeSinceStartup - started < TimeoutSeconds)
                {
                    yield return null;
                    // Racing frames only: the countdown is left out.
                    if (sim.Tick > countdownTicks) frames.Add(Time.unscaledDeltaTime);
                }

                var finished = sim.Result != null;
                allFinished &= finished;
                Debug.Log(ResultLine(track.Id, frames.Compute(), finished));
            }

            Application.Quit(allFinished ? 0 : 1);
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
