using System;
using Hoverboard.Game.Persistence;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.UI
{
    /// <summary>Track, mode and bot level, with each track's Time Attack record.</summary>
    public sealed class MainMenuScreen
    {
        const float CardWidth = 520f;
        const float Gap = 40f;

        static readonly string[] Levels = { "Easy", "Normal", "Hard" };

        readonly System.Collections.Generic.IReadOnlyList<TrackDefinition> _tracks;
        readonly MedalStore _medals;
        readonly string[] _cards;
        int _track;

        public RaceMode Mode { get; private set; } = RaceMode.Solo;
        public BotDifficulty BotLevel { get; private set; } = BotDifficulty.Normal;
        public TrackDefinition Track => _tracks[_track];

        public event Action StartPressed;
        public event Action QuitPressed;

        public MainMenuScreen(System.Collections.Generic.IReadOnlyList<TrackDefinition> tracks, MedalStore medals)
        {
            _tracks = tracks;
            _medals = medals;
            _cards = new string[tracks.Count];
            Refresh();
        }

        /// <summary>Reads the records again. Call when the menu comes up.</summary>
        public void Refresh()
        {
            for (var i = 0; i < _tracks.Count; i++)
            {
                var id = _tracks[i].Id;
                var best = _medals.BestTime(id);
                var medal = _medals.BestMedal(id);
                _cards[i] = $"{_tracks[i].DisplayName}\n\nBest medal: {(medal == Medal.None ? "—" : medal.ToString())}"
                    + $"\nBest time: {(best.HasValue ? HudMath.FormatTime(best.Value) : "—")}";
            }
        }

        public void Draw(UiKit ui)
        {
            var centre = ui.Width / 2f;
            var top = (ui.Height - 1080f) / 2f;
            ui.Panel(new Rect(centre - 620f, top + 60f, 1240f, 960f));
            ui.Label(new Rect(centre - 600f, top + 90f, 1200f, 90f), "Hoverboard (codename)", 64,
                TextAnchor.MiddleCenter);

            var x = centre - (_tracks.Count * CardWidth + (_tracks.Count - 1) * Gap) / 2f;
            for (var i = 0; i < _tracks.Count; i++)
                if (ui.Button(new Rect(x + i * (CardWidth + Gap), top + 220f, CardWidth, 220f), _cards[i], i == _track))
                    _track = i;

            if (ui.Button(new Rect(centre - 420f, top + 500f, 400f, 80f), "Solo vs 5 bots", Mode == RaceMode.Solo))
                Mode = RaceMode.Solo;
            if (ui.Button(new Rect(centre + 20f, top + 500f, 400f, 80f), "Time Attack", Mode == RaceMode.TimeAttack))
                Mode = RaceMode.TimeAttack;

            if (Mode == RaceMode.Solo)
            {
                ui.Label(new Rect(centre - 600f, top + 610f, 1200f, 40f), "Bot level", 28, TextAnchor.MiddleCenter);
                for (var i = 0; i < Levels.Length; i++)
                    if (ui.Button(new Rect(centre - 340f + i * 240f, top + 660f, 200f, 70f), Levels[i],
                            (int)BotLevel == i))
                        BotLevel = (BotDifficulty)i;
            }

            if (ui.Button(new Rect(centre - 200f, top + 790f, 400f, 90f), "Start  (Enter)", size: 36))
                StartPressed?.Invoke();
            if (ui.Button(new Rect(centre - 110f, top + 910f, 220f, 60f), "Quit"))
                QuitPressed?.Invoke();
        }
    }
}
