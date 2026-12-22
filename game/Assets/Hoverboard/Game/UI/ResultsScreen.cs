using System;
using System.Collections.Generic;
using Hoverboard.Game.Boot;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.UI
{
    /// <summary>The finishing order of a Solo race, or a Time Attack time and its medal.</summary>
    public sealed class ResultsScreen
    {
        (string position, string name, string time, string gap)[] _rows;
        RaceMode _mode;
        string _medal;
        bool _newBest;
        bool _medalNotSaved;

        public event Action RestartPressed;
        public event Action MenuPressed;

        /// <summary>Takes what the flow holds once a race has ended.</summary>
        public void Show(GameFlow flow, IReadOnlyList<RiderEntry> riders)
        {
            _rows = Rows(riders, flow.Result);
            _mode = flow.Mode;
            _medal = flow.EarnedMedal == Medal.None ? "No medal" : $"{flow.EarnedMedal} medal";
            _newBest = flow.NewBest;
            _medalNotSaved = flow.MedalNotSaved;
        }

        public static (string position, string name, string time, string gap)[] Rows(
            IReadOnlyList<RiderEntry> riders, RaceResult result)
        {
            var rows = new (string, string, string, string)[result.Order.Count];
            var winner = result.Order[0];
            for (var i = 0; i < rows.Length; i++)
            {
                var row = result.Order[i];
                var time = row.Dnf ? "DNF" : HudMath.FormatTime(row.Seconds);
                var gap = i == 0 || row.Dnf || winner.Dnf
                    ? ""
                    : FormattableString.Invariant($"+{row.Seconds - winner.Seconds:0.00}");
                rows[i] = ((i + 1).ToString(), riders[row.Rider].Name, time, gap);
            }
            return rows;
        }

        public void Draw(UiKit ui)
        {
            var centre = ui.Width / 2f;
            var top = (ui.Height - 1080f) / 2f;
            ui.Panel(new Rect(centre - 500f, top + 100f, 1000f, 880f));
            ui.Label(new Rect(centre - 480f, top + 130f, 960f, 80f), "Results", 60, TextAnchor.MiddleCenter);

            if (_mode == RaceMode.TimeAttack)
            {
                ui.Label(new Rect(centre - 480f, top + 280f, 960f, 130f), _rows[0].time, 100,
                    TextAnchor.MiddleCenter);
                ui.Label(new Rect(centre - 480f, top + 450f, 960f, 70f), _medal, 48, TextAnchor.MiddleCenter);
                if (_medalNotSaved)
                    ui.Label(new Rect(centre - 480f, top + 550f, 960f, 70f), "Tuned physics — medal not saved", 44,
                        TextAnchor.MiddleCenter, UiKit.Accent);
                else if (_newBest)
                    ui.Label(new Rect(centre - 480f, top + 550f, 960f, 70f), "NEW BEST", 56,
                        TextAnchor.MiddleCenter, UiKit.Accent);
            }
            else
            {
                for (var i = 0; i < _rows.Length; i++)
                {
                    var y = top + 250f + i * 85f;
                    var (position, name, time, gap) = _rows[i];
                    var color = name == "You" ? UiKit.Accent : Color.white;
                    ui.Label(new Rect(centre - 420f, y, 80f, 70f), position, 40, color: color);
                    ui.Label(new Rect(centre - 320f, y, 300f, 70f), name, 40, color: color);
                    ui.Label(new Rect(centre, y, 220f, 70f), time, 40, TextAnchor.MiddleRight, color);
                    ui.Label(new Rect(centre + 240f, y, 180f, 70f), gap, 40, TextAnchor.MiddleRight, color);
                }
            }

            if (ui.Button(new Rect(centre - 420f, top + 850f, 400f, 90f), "Restart  (Enter)", size: 36))
                RestartPressed?.Invoke();
            if (ui.Button(new Rect(centre + 20f, top + 850f, 400f, 90f), "Menu", size: 36))
                MenuPressed?.Invoke();
        }
    }
}
