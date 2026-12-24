using System;
using System.Collections.Generic;
using GlideZero.Game.Boot;
using GlideZero.Simulation;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>The order of a Solo race, or a Time Attack time and its medal, beside the cheering winner.</summary>
    public sealed class Results
    {
        static readonly string[] Places = { "You won!", "2nd place", "3rd place", "4th place", "5th place", "6th place" };

        readonly Label _title;
        readonly VisualElement _panel;

        public event Action RestartPressed;
        public event Action MenuPressed;

        internal void GoBack() => MenuPressed?.Invoke();

        internal VisualElement Root { get; }
        internal Button AgainButton { get; }
        internal RiderPreview Preview { get; }

        internal Results(RiderPreview preview)
        {
            Preview = preview;
            Root = new VisualElement { name = "Results" };
            Root.AddToClassList("screen");
            Root.AddToClassList("loadout");
            Root.Add(new Sunburst());
            var page = ScreenParts.Box(Root, "page");
            _title = ScreenParts.Text(page, "", "results-title");
            var middle = ScreenParts.Box(page, "results-middle");
            _panel = ScreenParts.Box(middle, "panel", "results-panel");
            var stage = ScreenParts.Box(middle, "stage", "results-stage");
            stage.style.backgroundImage = Background.FromRenderTexture(preview.Picture);
            var foot = ScreenParts.Box(page, "foot");
            ScreenParts.Button(foot, "Main menu", () => MenuPressed?.Invoke(), "quiet", "wide");
            AgainButton = ScreenParts.Button(foot, "AGAIN", () => RestartPressed?.Invoke(), "go");
        }

        /// <summary>Takes what the flow holds once a race has ended.</summary>
        public void Show(GameFlow flow, IReadOnlyList<RiderEntry> riders, int localRider)
        {
            var rows = Rows(riders, flow.Result, localRider);
            _panel.Clear();
            if (flow.Mode == RaceMode.TimeAttack) ShowTime(flow, rows[0].time);
            else ShowOrder(rows);

            var own = Array.FindIndex(rows, row => row.own);
            var finished = own >= 0 && !flow.Result.Order[own].Dnf;
            _title.text = !finished ? "Out of time"
                : flow.Mode == RaceMode.TimeAttack ? flow.NewBest ? "New best time!" : "Finished!"
                : own < Places.Length ? Places[own] : $"{own + 1}th place";

            var winner = riders[flow.Result.Order[0].Rider];
            Preview.Wear(winner.Board.Id, winner.Outfit, winner.Colours, flow.Rules);
            Preview.Trick = -1;
            Preview.Cheering = true;
        }

        public static (string position, string name, string time, string gap, bool own)[] Rows(
            IReadOnlyList<RiderEntry> riders, RaceResult result, int localRider)
        {
            var rows = new (string, string, string, string, bool)[result.Order.Count];
            var winner = result.Order[0];
            for (var i = 0; i < rows.Length; i++)
            {
                var row = result.Order[i];
                var time = row.Dnf ? "DNF" : HudMath.FormatTime(row.Seconds);
                var gap = i == 0 || row.Dnf || winner.Dnf
                    ? ""
                    : FormattableString.Invariant($"+{row.Seconds - winner.Seconds:0.00}");
                rows[i] = ((i + 1).ToString(), riders[row.Rider].Name, time, gap, row.Rider == localRider);
            }
            return rows;
        }

        void ShowOrder((string position, string name, string time, string gap, bool own)[] rows)
        {
            foreach (var row in rows)
            {
                var line = ScreenParts.Box(_panel, "result");
                if (row.own) line.AddToClassList("own");
                ScreenParts.Text(line, row.position, "result-place");
                ScreenParts.Text(line, row.name, "result-name");
                ScreenParts.Text(line, row.time, "result-time");
                ScreenParts.Text(line, row.gap, "result-gap");
            }
        }

        void ShowTime(GameFlow flow, string time)
        {
            var medal = flow.EarnedMedal;
            ScreenParts.Text(_panel, time, "attack-time");
            ScreenParts.Box(_panel, "medal", "big-medal", medal == Medal.None ? "none" : medal.ToString().ToLowerInvariant());
            ScreenParts.Text(_panel, medal == Medal.None ? "No medal this time" : $"{medal} medal", "attack-medal");
            if (flow.MedalNotSaved) ScreenParts.Text(_panel, "Tuned physics: medal not saved", "attack-note");
        }
    }
}
