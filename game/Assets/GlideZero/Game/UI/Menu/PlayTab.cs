using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>Home: solo or against the clock, the next medal, the chosen track and START. And from there, the tracks.</summary>
    public sealed class PlayTab : HubPage
    {
        readonly GameFlow _flow;
        readonly IReadOnlyList<TrackDefinition> _tracks;
        readonly MedalStore _medals;
        readonly ArtLibrary _art;
        readonly VisualElement _home;
        readonly VisualElement _soloPicture;
        readonly VisualElement _timeAttackPicture;
        readonly VisualElement _trackPicture;
        readonly Label _trackNote;
        readonly Label _trackName;
        readonly Label _goal;
        readonly Label _goalBest;
        readonly VisualElement _goalBar;
        readonly VisualElement _goalFill;
        readonly Label _goalCount;
        bool _fromPicker;

        internal event Action StartPressed;
        /// <summary>The tracks came up, or went away again.</summary>
        internal event Action Changed;

        internal Button SoloCard { get; }
        internal Button TimeAttackCard { get; }
        internal Button TrackCard { get; }
        internal Button StartButton { get; }
        internal VisualElement Goal { get; }
        internal TrackPicker Picker { get; }
        /// <summary>The tracks are up instead of home.</summary>
        internal bool Picking { get; private set; }

        internal override Button Default => Picking ? Picker.Default : _fromPicker ? TrackCard : StartButton;
        internal override bool ShowsRider => !Picking;

        internal PlayTab(GameFlow flow, IReadOnlyList<TrackDefinition> tracks, MedalStore medals, ArtLibrary art) : base("Play")
        {
            _flow = flow;
            _tracks = tracks;
            _medals = medals;
            _art = art;

            _home = ScreenParts.Box(Root, "hub-page");
            Label note, name;
            SoloCard = ScreenParts.Button(_home, "", () => Choose(RaceMode.Solo), "card", "home-solo");
            (_soloPicture, note, name) = FillCard(SoloCard);
            (note.text, name.text) = ("You against 5 rivals", "SOLO RACE");
            TimeAttackCard = ScreenParts.Button(_home, "", () => Choose(RaceMode.TimeAttack), "card", "home-clock");
            (_timeAttackPicture, note, name) = FillCard(TimeAttackCard);
            (note.text, name.text) = ("Alone against the clock", "TIME ATTACK");

            Goal = ScreenParts.Box(_home, "panel", "home-goal");
            ScreenParts.Text(Goal, "NEXT GOAL", "heading");
            _goal = ScreenParts.Text(Goal, "");
            _goalBest = ScreenParts.Text(Goal, "", "quiet-text");
            _goalBar = ScreenParts.Box(Goal, "progress");
            _goalFill = ScreenParts.Box(_goalBar, "progress-fill");
            _goalCount = ScreenParts.Text(Goal, "", "quiet-text");

            TrackCard = ScreenParts.Button(_home, "", PickTrack, "card", "home-track");
            (_trackPicture, _trackNote, _trackName) = FillCard(TrackCard);
            ScreenParts.Text(TrackCard, "Change track or level", "card-foot");
            StartButton = ScreenParts.Button(_home, "", () => StartPressed?.Invoke(), "go", "home-start");

            // Left and right cross the rider in the middle, whatever is beside them.
            _home.RegisterCallback<NavigationMoveEvent>(move =>
            {
                var left = move.target == SoloCard || move.target == TimeAttackCard;
                if (left && move.direction == NavigationMoveEvent.Direction.Right) Select(move, StartButton);
                else if (!left && move.direction == NavigationMoveEvent.Direction.Left)
                    Select(move, _flow.Mode == RaceMode.Solo ? SoloCard : TimeAttackCard);
            });

            Picker = new TrackPicker(flow, tracks, medals, art, Choose, Choose);
            Picker.RacePressed += () => StartPressed?.Invoke();
            Root.Add(Picker.Root);

            flow.ChoiceChanged += ShowChoice;
            flow.Equipped.Changed += ShowStart;
            Refresh();
        }

        internal override void Refresh()
        {
            Pick(false);
            _fromPicker = false;
            ShowGoal();
            ShowStart();
            ShowChoice();
        }

        internal void PickTrack()
        {
            Pick(true);
            Picker.Refresh();
            Changed?.Invoke();
        }

        internal override bool GoBack()
        {
            if (!Picking) return false;
            Pick(false);
            _fromPicker = true;
            return true;
        }

        void Pick(bool picking)
        {
            Picking = picking;
            _home.style.display = picking ? DisplayStyle.None : DisplayStyle.Flex;
            Picker.Root.style.display = picking ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal void Choose(TrackDefinition track) => Choose(track, _flow.Mode, _flow.BotLevel);
        internal void Choose(RaceMode mode) => Choose(_flow.Track, mode, _flow.BotLevel);
        internal void Choose(BotDifficulty level) => Choose(_flow.Track, _flow.Mode, level);

        void Choose(TrackDefinition track, RaceMode mode, BotDifficulty level)
        {
            // A press can still come in the frame the race begins.
            if (_flow.Current == GameScreen.MainMenu) _flow.Choose(track, mode, level);
        }

        void ShowChoice()
        {
            var track = _flow.Track;
            var solo = _flow.Mode == RaceMode.Solo;
            SoloCard.EnableInClassList("picked", solo);
            TimeAttackCard.EnableInClassList("picked", !solo);
            _trackNote.text = $"{TrackWords.LevelOf(track)}, {track.Laps} laps{(solo ? $", rivals: {_flow.BotLevel}" : "")}";
            _trackName.text = TrackWords.Title(track);
            // One that can't be picked here can still be raced, but has no pictures.
            if (_tracks.All(one => one.Id != track.Id)) return;
            SetPicture(_soloPicture, _art, "picture-" + track.Id);
            SetPicture(_timeAttackPicture, _art, "clock-" + track.Id);
            SetPicture(_trackPicture, _art, "backdrop-" + track.Id);
        }

        void ShowStart()
        {
            StartButton.text = Picker.RaceButton.text = "PICK 4 TRICKS";
            if (_flow.Equipped.Ready) (StartButton.text, Picker.RaceButton.text) = ("START", "RACE");
            foreach (var button in new[] { StartButton, Picker.RaceButton }) button.EnableInClassList("not-ready", !_flow.Equipped.Ready);
        }

        void ShowGoal()
        {
            var goal = NextGoal.For(_tracks, _medals);
            var (reached, of) = NextGoal.Count(_tracks, _medals);
            _goalCount.text = $"Medals: {reached} of {of}";
            _goalBar.style.visibility = goal == null ? Visibility.Hidden : Visibility.Visible;
            if (goal == null)
            {
                (_goal.text, _goalBest.text) = ("Gold on every track", "Now beat your own times");
                return;
            }
            var (track, medal, seconds, best) = goal.Value;
            _goal.text = $"{medal} on {track.DisplayName}: {HudMath.FormatTime(seconds)}";
            _goalBest.text = best == null ? "In Time Attack. No time yet" : $"In Time Attack. Your best: {HudMath.FormatTime(best.Value)}";
            _goalFill.style.width = Length.Percent(100f * NextGoal.Progress(track, medal, best));
        }
    }
}
