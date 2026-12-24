using System;
using System.Globalization;
using GlideZero.Game.Boot;
using GlideZero.Game.Diagnostics;
using GlideZero.Game.Inputs;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// F1 or the gamepad's Select: the player's stats and the main physics numbers, to feel
    /// and tune the growth edge before real progression exists. It writes into the flow's
    /// inputs for the next race and never touches the one running.
    /// </summary>
    public sealed class StatDebugPanel : MonoBehaviour
    {
        const float ColumnWidth = 700f;
        // Stats and buttons on the left, physics numbers on the right.
        const float PanelWidth = 2f * ColumnWidth;
        const float PanelHeight = 1040f;
        const float Margin = 20f;
        const float Inner = ColumnWidth - 2f * Margin;
        const float Physics = ColumnWidth;
        const int WindowId = 0x5747;

        readonly UiKit _ui = new UiKit();
        GUIStyle _slider;
        GUIStyle _thumb;
        string _edge;

        public GameFlow Flow { get; set; }
        public bool IsOpen { get; private set; }

        /// <summary>The input reader the key rise slider writes to; with none there is no slider.</summary>
        public PlayerInputReader Reader { get; set; }

        /// <summary>The default physics, the stats of what is worn, for rivals too, and the default key rise.</summary>
        public static void ResetToDefaults(GameFlow flow, PlayerInputReader reader = null)
        {
            if (reader != null) reader.KeyRiseSeconds = KeySteerRamp.DefaultRiseSeconds;
            flow.ResetTuning();
            flow.TestStats = null;
            flow.BotsUseMyStats = false;
        }

        void Update()
        {
            var key = Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
            var button = Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame;
            if (key || button) Toggle();
        }

        internal void Toggle() => IsOpen = !IsOpen;

        void OnGUI()
        {
            if (!IsOpen || Flow == null) return;
            GUI.depth = -10;
            _ui.Begin();
            if (_slider == null)
            {
                _slider = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 16f };
                _thumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = 24f, fixedHeight = 24f };
            }

            // A window, so that clicks on it don't reach the buttons of the screen behind.
            var area = new Rect(Margin, Margin, PanelWidth, PanelHeight);
            GUI.Window(WindowId, area, DrawWindow, GUIContent.none, GUIStyle.none);
        }

        void OnDestroy() => _ui.Destroy();

        void DrawWindow(int id)
        {
            _ui.Panel(new Rect(0f, 0f, PanelWidth, PanelHeight));
            var street = Flow.Rules == RidingRules.Street;
            _ui.Label(new Rect(Margin, 10f, Inner, 40f), $"{(street ? "Street tuning" : "Tuning")}  (F1 / Select)", 32);
            _ui.Label(new Rect(Margin, 50f, Inner, 30f), "Changes apply to the next race", 24,
                color: UiKit.Accent);

            GUI.changed = false;
            var y = 90f;
            // Moving a slider replaces what is worn; the reset button puts it back.
            var worn = Flow.StatsWorn;
            var stats = worn;
            stats.TopSpeed = Slider(ref y, "Top speed", stats.TopSpeed, 0f, 1f);
            stats.Acceleration = Slider(ref y, "Acceleration", stats.Acceleration, 0f, 1f);
            stats.Cornering = Slider(ref y, "Cornering", stats.Cornering, 0f, 1f);
            stats.Balance = Slider(ref y, "Balance", stats.Balance, 0f, 1f);
            if (!stats.Equals(worn)) Flow.TestStats = stats;

            var derived = StatModel.Derive(stats, Flow.Equipped.Board, Flow.Tuning);
            y += 6f;
            Line(ref y, $"On the {Flow.Equipped.Board.Name} board:");
            Line(ref y, FormattableString.Invariant(
                $"MaxSpeed {derived.MaxSpeed:0.00}   Accel {derived.Accel:0.00}   Grip {derived.Grip:0.00}"));
            Line(ref y, FormattableString.Invariant(
                $"MaxLateralAccel {derived.MaxLateralAccel:0.00}   LandingTolerance {derived.LandingTolerance:0.000}"));
            y += 10f;

            var p = 90f;
            if (street) StreetSliders(ref p, Flow.Tuning);
            else ClassicSliders(ref p, Flow.Tuning);
            // Not physics: it shapes the arrow keys' input, so it applies at once.
            if (Reader != null)
                Reader.KeyRiseSeconds = Slider(ref p, "Key rise (s), now", Reader.KeyRiseSeconds, 0f,
                    KeySteerRamp.MaxRiseSeconds, Physics);

            if (_ui.Button(new Rect(Margin, y, Inner, 56f),
                    $"Bots use my stats: {(Flow.BotsUseMyStats ? "ON" : "OFF")}", Flow.BotsUseMyStats, 26))
                Flow.BotsUseMyStats = !Flow.BotsUseMyStats;
            y += 70f;

            // A measurement of other numbers would mislead.
            if (GUI.changed) _edge = null;

            var half = (Inner - Margin) / 2f;
            if (_ui.Button(new Rect(Margin, y, half, 60f), "Measure edge", size: 26)) MeasureEdge();
            if (_ui.Button(new Rect(Margin + half + Margin, y, half, 60f), "Reset to defaults", size: 26))
            {
                ResetToDefaults(Flow, Reader);
                _edge = null;
            }
            y += 70f;
            if (_edge != null) _ui.Label(new Rect(Margin, y, Inner, 70f), _edge, 26);
        }

        void ClassicSliders(ref float p, TuningSet t)
        {
            t.BaseMaxSpeed = Slider(ref p, "BaseMaxSpeed", t.BaseMaxSpeed, 14f, 56f, Physics);
            t.BoostSpeedMultiplier = Slider(ref p, "BoostSpeedMultiplier", t.BoostSpeedMultiplier, 1f, 2f, Physics);
            t.CrashSeconds = Slider(ref p, "CrashSeconds", t.CrashSeconds, 0.3f, 1.2f, Physics);
            t.CrashSpeedFactor = Slider(ref p, "CrashSpeedFactor", t.CrashSpeedFactor, 0.2f, 0.8f, Physics);
            t.Gravity = Slider(ref p, "Gravity", t.Gravity, 10f, 40f, Physics);
            t.TakeoffWindowBefore = Slider(ref p, "TakeoffWindowBefore", t.TakeoffWindowBefore, 0.15f, 0.7f, Physics);
            p += 10f;
            t.WallHitLossHeadOn = Slider(ref p, "Wall hit loss head-on", t.WallHitLossHeadOn, 0f, 1f, Physics);
            t.WallHitLossExponent = Slider(ref p, "Wall graze curve", t.WallHitLossExponent, 0.3f, 3f, Physics);
            t.WallScrapeDecel = Slider(ref p, "Wall scrape (m/s²)", t.WallScrapeDecel, 0f, 20f, Physics);
            p += 10f;
            t.SteerTurnRate = Slider(ref p, "Steer turn rate (rad/s)", t.SteerTurnRate, 0.5f, 5f, Physics);
            t.BaseMaxLateralAccel = Slider(ref p, "Grip limit (m/s²)", t.BaseMaxLateralAccel, 10f, 60f, Physics);
            t.BaseGrip = Slider(ref p, "Turn response (1/s)", t.BaseGrip, 1f, 20f, Physics);
            t.MaxHeadingDegrees = Slider(ref p, "Max heading (°)", t.MaxHeadingDegrees, 20f, 89f, Physics);
            t.AirControl = Slider(ref p, "Air control", t.AirControl, 0f, 1f, Physics);
            t.SteerAssist = Slider(ref p, "Steer assist", t.SteerAssist, 0f, 1f, Physics);
        }

        void StreetSliders(ref float p, TuningSet t)
        {
            t.BaseMaxSpeed = Slider(ref p, "BaseMaxSpeed", t.BaseMaxSpeed, 14f, 40f, Physics);
            t.BoostSpeedMultiplier = Slider(ref p, "BoostSpeedMultiplier", t.BoostSpeedMultiplier, 1f, 2f, Physics);
            t.SteerTurnRate = Slider(ref p, "Steer turn rate (rad/s)", t.SteerTurnRate, 0.5f, 5f, Physics);
            t.BaseMaxLateralAccel = Slider(ref p, "Grip limit (m/s²)", t.BaseMaxLateralAccel, 10f, 60f, Physics);
            t.BaseGrip = Slider(ref p, "Turn response (1/s)", t.BaseGrip, 1f, 20f, Physics);
            t.SteerAssist = Slider(ref p, "Steer assist", t.SteerAssist, 0f, 1f, Physics);
            p += 6f;
            t.SlipCatchUpSeconds = Slider(ref p, "Slide catch-up (s)", t.SlipCatchUpSeconds, 0.05f, 1f, Physics);
            t.MaxSlipDegrees = Slider(ref p, "Slide angle (°)", t.MaxSlipDegrees, 0f, 60f, Physics);
            t.SlideSpeedLoss = Slider(ref p, "Slide speed loss", t.SlideSpeedLoss, 0f, 1f, Physics);
            p += 6f;
            t.DriftMinSlipDegrees = Slider(ref p, "Drift angle, wide (°)", t.DriftMinSlipDegrees, 10f, 60f, Physics);
            t.DriftMaxSlipDegrees = Slider(ref p, "Drift angle, tight (°)", t.DriftMaxSlipDegrees, 20f, 80f, Physics);
            t.DriftWideTurnDegrees = Slider(ref p, "Drift turn, wide (°/s)", t.DriftWideTurnDegrees, 20f, 120f, Physics);
            t.DriftTightTurnDegrees = Slider(ref p, "Drift turn, tight (°/s)", t.DriftTightTurnDegrees, 60f, 240f, Physics);
            t.DriftSpeedLoss = Slider(ref p, "Drift speed loss", t.DriftSpeedLoss, 0f, 1f, Physics);
            t.DriftFirstSeconds = Slider(ref p, "Drift, 1st boost (s)", t.DriftFirstSeconds, 0.2f, 2f, Physics);
            t.DriftSecondSeconds = Slider(ref p, "Drift, 2nd boost (s)", t.DriftSecondSeconds, 0.4f, 4f, Physics);
            p += 6f;
            t.ScrapeDegrees = Slider(ref p, "Scrape below (°)", t.ScrapeDegrees, 0f, 45f, Physics);
            t.FallDegrees = Slider(ref p, "Fall from (°)", t.FallDegrees, 20f, 90f, Physics);
            t.StumbleSeconds = Slider(ref p, "Stumble (s)", t.StumbleSeconds, 0.1f, 1.5f, Physics);
            t.ShoveLeastSpeed = Slider(ref p, "Shove at (m/s)", t.ShoveLeastSpeed, 0.5f, 8f, Physics);
            t.CrashSeconds = Slider(ref p, "Time on the ground (s)", t.CrashSeconds, 0.3f, 2f, Physics);
        }

        void MeasureEdge()
        {
            var track = Flow.Track ?? TrackLibrary.SkyPark();
            var board = Flow.Equipped.Board;
            var seconds = EdgeMeter.MeasureSecondsPer120(track, Flow.StatsWorn, board, Flow.Tuning);
            var value = float.IsNaN(seconds)
                ? "The reference driver can't finish"
                : seconds.ToString("+0.00;-0.00;+0.00", CultureInfo.InvariantCulture) + " s per 2 min";
            _edge = $"{value}\n{track.DisplayName}, {board.Name} board";
        }

        float Slider(ref float y, string name, float value, float min, float max, float column = 0f)
        {
            var x = column + Margin;
            _ui.Label(new Rect(x, y, 260f, 34f), name, 24);
            var next = GUI.HorizontalSlider(new Rect(x + 270f, y + 9f, 300f, 24f), value, min, max,
                _slider, _thumb);
            // Two decimals, so that a slider can be put back exactly on its default: any
            // other physics saves no medals.
            if (next != value) next = (float)Math.Round(next, 2);
            _ui.Label(new Rect(x + 580f, y, 90f, 34f),
                next.ToString("0.00", CultureInfo.InvariantCulture), 24);
            y += 40f;
            return next;
        }

        void Line(ref float y, string text)
        {
            _ui.Label(new Rect(Margin, y, Inner, 30f), text, 22);
            y += 30f;
        }
    }
}
