using System;
using System.Collections.Generic;
using Hoverboard.Game.Art;
using Hoverboard.Game.Audio;
using Hoverboard.Game.Persistence;
using Hoverboard.Simulation;
using UnityEngine.UIElements;

namespace Hoverboard.Game.UI
{
    /// <summary>Track, mode and bot level, with each track's Time Attack record.</summary>
    public sealed class MainMenu
    {
        static readonly string[] Levels = { "Easy", "Normal", "Hard" };
        static readonly string[] MedalClasses = { "none", "bronze", "silver", "gold" };

        sealed class Card
        {
            public Button Button;
            public VisualElement Medal;
            public Label MedalName;
            public Label Time;
        }

        readonly IReadOnlyList<TrackDefinition> _tracks;
        readonly MedalStore _medals;
        readonly ArtLibrary _art;
        readonly Card[] _cards;
        readonly Button _solo;
        readonly Button _timeAttack;
        readonly Button[] _levels = new Button[Levels.Length];
        readonly VisualElement _bots;
        int _track;

        public RaceMode Mode { get; private set; } = RaceMode.Solo;
        public BotDifficulty BotLevel { get; private set; } = BotDifficulty.Normal;
        public TrackDefinition Track => _tracks[_track];

        public event Action StartPressed;
        public event Action QuitPressed;

        internal VisualElement Root { get; }
        internal Button StartButton { get; }
        internal VolumeControls Volume { get; }

        internal static string CardPicture(TrackDefinition track) => "picture-" + track.Id;
        internal static string Backdrop(TrackDefinition track) => "backdrop-" + track.Id;

        public MainMenu(IReadOnlyList<TrackDefinition> tracks, MedalStore medals, ArtLibrary art, SoundSettings sound)
        {
            _tracks = tracks;
            _medals = medals;
            _art = art;

            Root = new VisualElement { name = "MainMenu" };
            Root.AddToClassList("screen");
            var page = ScreenParts.Box(Root, "page");
            var title = ScreenParts.Box(page, "title");
            ScreenParts.Text(title, "HOVERBOARD", "title-name");
            ScreenParts.Text(title, "codename", "title-tag");
            Volume = new VolumeControls(ScreenParts.Box(page, "panel", "menu-sound"), sound);

            var middle = ScreenParts.Box(page, "menu-middle");
            var cards = ScreenParts.Box(middle, "cards");
            _cards = new Card[tracks.Count];
            for (var i = 0; i < _cards.Length; i++) _cards[i] = MakeCard(cards, i);

            var side = ScreenParts.Box(middle, "panel", "menu-side");
            ScreenParts.Text(side, "Race", "heading");
            _solo = ScreenParts.Button(side, "Solo vs 5 bots", () => Choose(RaceMode.Solo), "choice");
            _timeAttack = ScreenParts.Button(side, "Time Attack", () => Choose(RaceMode.TimeAttack), "choice");
            _bots = ScreenParts.Box(side, "bots");
            ScreenParts.Text(_bots, "Bot level", "heading");
            var row = ScreenParts.Box(_bots, "row");
            for (var i = 0; i < Levels.Length; i++)
            {
                var level = (BotDifficulty)i;
                _levels[i] = ScreenParts.Button(row, Levels[i], () => Choose(level), "choice", "level");
            }

            var foot = ScreenParts.Box(page, "foot");
            ScreenParts.Button(foot, "Quit", () => QuitPressed?.Invoke(), "quiet");
            ScreenParts.Text(foot, "Arrows or stick to choose, Enter or A to confirm", "hint");
            StartButton = ScreenParts.Button(foot, "START", () => StartPressed?.Invoke(), "go");

            Refresh();
            ShowChoices();
        }

        internal Button TrackButton(int track) => _cards[track].Button;
        internal Button ModeButton(RaceMode mode) => mode == RaceMode.Solo ? _solo : _timeAttack;
        internal Button LevelButton(BotDifficulty level) => _levels[(int)level];

        /// <summary>Reads the records again. Call when the menu comes up.</summary>
        public void Refresh()
        {
            for (var i = 0; i < _cards.Length; i++)
            {
                var medal = _medals.BestMedal(_tracks[i].Id);
                var best = _medals.BestTime(_tracks[i].Id);
                _cards[i].MedalName.text = medal == Medal.None ? "No medal yet" : $"{medal} medal";
                _cards[i].Time.text = best.HasValue ? HudMath.FormatTime(best.Value) : "No time yet";
                for (var k = 0; k < MedalClasses.Length; k++)
                    _cards[i].Medal.EnableInClassList(MedalClasses[k], k == (int)medal);
            }
        }

        Card MakeCard(VisualElement parent, int track)
        {
            var card = new Card { Button = ScreenParts.Button(parent, "", () => ChooseTrack(track), "card") };
            var picture = ScreenParts.Box(card.Button, "card-picture");
            SetPicture(picture, CardPicture(_tracks[track]));
            ScreenParts.Text(card.Button, _tracks[track].DisplayName, "card-name");
            var record = ScreenParts.Box(card.Button, "card-record");
            card.Medal = ScreenParts.Box(record, "medal");
            card.MedalName = ScreenParts.Text(record, "", "card-medal");
            card.Time = ScreenParts.Text(record, "", "card-time");
            return card;
        }

        void ChooseTrack(int track)
        {
            _track = track;
            ShowChoices();
        }

        void Choose(RaceMode mode)
        {
            Mode = mode;
            ShowChoices();
        }

        void Choose(BotDifficulty level)
        {
            BotLevel = level;
            ShowChoices();
        }

        void ShowChoices()
        {
            for (var i = 0; i < _cards.Length; i++) _cards[i].Button.EnableInClassList("picked", i == _track);
            _solo.EnableInClassList("picked", Mode == RaceMode.Solo);
            _timeAttack.EnableInClassList("picked", Mode == RaceMode.TimeAttack);
            for (var i = 0; i < _levels.Length; i++) _levels[i].EnableInClassList("picked", i == (int)BotLevel);
            // Its place stays, so that nothing else moves.
            _bots.style.visibility = Mode == RaceMode.Solo ? Visibility.Visible : Visibility.Hidden;
            foreach (var level in _levels) level.SetEnabled(Mode == RaceMode.Solo);
            SetPicture(Root, Backdrop(Track));
        }

        void SetPicture(VisualElement part, string id)
        {
            var picture = _art != null ? _art.Picture(id) : null;
            if (picture != null) part.style.backgroundImage = picture;
        }
    }
}
