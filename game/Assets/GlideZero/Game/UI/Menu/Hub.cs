using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Boot;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    public enum Tab
    {
        Play,
        Rider,
        Records,
        Settings,
    }

    /// <summary>
    /// The menu: a bar with four tabs, the page of the open one, and behind them the chosen
    /// track and the equipped rider.
    /// </summary>
    public sealed class Hub
    {
        const int TabCount = 4;
        /// <summary>After the first start, in which another press isn't meant for Start, which is in the same place.</summary>
        const float SettleSeconds = 0.5f;

        readonly GameFlow _flow;
        readonly ArtLibrary _art;
        readonly MenuStage _stage;
        readonly VisualElement _backdrop;
        readonly VisualElement _rider;
        Label _coins;
        readonly HubPage[] _pages;
        readonly Button[] _tabs = new Button[TabCount];
        VisualElement _tabRow;
        float _startsFrom = float.MinValue;

        /// <summary>The player wants to race, with four tricks picked.</summary>
        public event Action StartPressed;
        public event Action QuitPressed;
        /// <summary>Another page is up, or another part of one, with its own button to select.</summary>
        internal event Action Changed;

        internal VisualElement Root { get; }
        public Tab Open { get; private set; }
        internal PlayTab Play { get; }
        internal RiderTab Rider { get; }
        internal RecordsTab Records { get; }
        internal SettingsTab Settings { get; }
        /// <summary>Lies over the tabs until the player has chosen their first rider.</summary>
        internal FirstRider First { get; }
        /// <summary>The coins, in the tab where they are spent.</summary>
        internal VisualElement CoinsLabel { get; private set; }
        internal Func<float> Clock { get; set; } = () => UnityEngine.Time.unscaledTime;

        bool IsFirst => !_flow.Locker.Started;
        HubPage Shown => IsFirst ? (HubPage)First : Page(Open);
        internal HubPage Page(Tab tab) => _pages[(int)tab];
        internal Button TabButton(Tab tab) => _tabs[(int)tab];
        internal Button Default => Shown.Default;
        internal bool ShowsRider => Shown.ShowsRider;
        /// <summary>The picture behind it all.</summary>
        internal string Backdrop { get; private set; }

        /// <param name="stage">Null shows no rider.</param>
        public Hub(GameFlow flow, IReadOnlyList<TrackDefinition> tracks, MedalStore medals, ArtLibrary art, SoundSettings sound,
            MenuStage stage)
        {
            _flow = flow;
            _art = art;
            _stage = stage;
            // The first of the new tracks: the old ones are there to be picked.
            if (flow.Track == null)
                flow.Choose(tracks.FirstOrDefault(track => !TrackWords.IsOld(track)) ?? tracks[0], flow.Mode, flow.BotLevel);

            Root = new VisualElement { name = "Hub" };
            Root.AddToClassList("screen");
            _backdrop = ScreenParts.Box(Root, "backdrop");
            var page = ScreenParts.Box(Root, "page");
            _rider = ScreenParts.Box(page, "hub-rider");
            if (stage != null) _rider.style.backgroundImage = Background.FromRenderTexture(stage.Picture);

            Play = new PlayTab(flow, tracks, medals, art);
            Rider = new RiderTab(flow, art, stage);
            Records = new RecordsTab(tracks, medals);
            Settings = new SettingsTab(sound);
            _pages = new HubPage[] { Play, Rider, Records, Settings };
            foreach (var part in _pages) page.Add(part.Root);
            First = new FirstRider(flow, art);
            page.Add(First.Root);
            page.RegisterCallback<NavigationMoveEvent>(UpToTheTabs);
            MakeBar();

            Play.StartPressed += PressStart;
            Rider.Changed += Update;
            Rider.LookChanged += Dress;
            First.LookChanged += Dress;
            First.Done += () =>
            {
                _startsFrom = Clock() + SettleSeconds;
                Show(Tab.Play);
            };
            Play.Changed += Update;
            Settings.Changed += Update;
            Settings.QuitPressed += () => QuitPressed?.Invoke();
            Records.TrackPressed += track =>
            {
                Play.Choose(track);
                Play.Choose(RaceMode.TimeAttack);
                Show(Tab.Play);
            };
            flow.ChoiceChanged += ShowBackdrop;
            flow.Equipped.Changed += Dress;
            flow.Locker.Changed += ShowCoins;
            Show(Tab.Play);
        }

        void MakeBar()
        {
            var bar = ScreenParts.Box(Root, "bar");
            var logo = ScreenParts.Box(bar, "logo");
            ScreenParts.Text(logo, "GLIDE", "logo-text");
            ScreenParts.Text(logo, "ZERO", "logo-text", "accent");
            _tabRow = ScreenParts.Box(bar, "tab-row");
            ScreenParts.Text(_tabRow, ControlNames.TabBefore, "key");
            for (var i = 0; i < TabCount; i++)
            {
                var tab = (Tab)i;
                _tabs[i] = ScreenParts.Button(_tabRow, tab.ToString(), () => Show(tab), "tab");
            }
            ScreenParts.Text(_tabRow, ControlNames.TabAfter, "key");
            CoinsLabel = ScreenParts.Box(bar, "coins");
            ScreenParts.Box(CoinsLabel, "coin");
            _coins = ScreenParts.Text(CoinsLabel, "", "coins-text");
            bar.RegisterCallback<NavigationMoveEvent>(move =>
            {
                if (move.direction == NavigationMoveEvent.Direction.Down) HubPage.Select(move, Default);
            });
        }

        /// <summary>From the highest button of a page up goes to the tabs, which needn't be right above it.</summary>
        void UpToTheTabs(NavigationMoveEvent move)
        {
            if (move.direction != NavigationMoveEvent.Direction.Up || !(move.target is Button from) || IsFirst) return;
            var above = Page(Open).Root.Query<Button>()
                .Where(button => ScreenParts.IsShown(button) && button.worldBound.yMax <= from.worldBound.yMin + 1f).First();
            if (above == null) HubPage.Select(move, TabButton(Open));
        }

        public void Show(Tab tab)
        {
            Open = tab;
            for (var i = 0; i < TabCount; i++)
            {
                _pages[i].Root.style.display = i == (int)tab && !IsFirst ? DisplayStyle.Flex : DisplayStyle.None;
                _tabs[i].EnableInClassList("picked", i == (int)tab);
            }
            First.Root.style.display = _tabRow.style.display = DisplayStyle.None;
            (IsFirst ? First.Root : _tabRow).style.display = DisplayStyle.Flex;
            Refresh();
            Update();
        }

        /// <summary>The next tab, and after the last the first.</summary>
        public void Next() => Step(1);

        public void Previous() => Step(TabCount - 1);

        void Step(int tabs)
        {
            if (!IsFirst) Show((Tab)(((int)Open + tabs) % TabCount));
        }

        internal void GoBack()
        {
            if (IsFirst) return;
            if (Page(Open).GoBack()) Update();
            else if (Open != Tab.Play) Show(Tab.Play);
        }

        /// <summary>Reads the records and what is equipped again. Call when the menu comes up.</summary>
        internal void Refresh()
        {
            foreach (var page in _pages) page.Refresh();
            if (IsFirst) First.Refresh();
            ShowCoins();
            Dress();
        }

        internal void PressStart()
        {
            // A press can still come in the frame the race begins.
            if (_flow.Current != GameScreen.MainMenu || IsFirst || Clock() < _startsFrom) return;
            if (_flow.Equipped.Ready) StartPressed?.Invoke();
            else Show(Tab.Rider);
        }

        void Dress()
        {
            if (_stage == null) return;
            _stage.Cheering = false;
            var look = IsFirst ? First.Look : Open == Tab.Rider ? Rider.Look : _flow.Equipped.Look;
            _stage.Wear(_flow.Equipped.Board.Id, look, RidingRules.Street);
        }

        void ShowCoins() => _coins.text = _flow.Locker.Coins.ToString();

        void Update()
        {
            _rider.style.display = ShowsRider ? DisplayStyle.Flex : DisplayStyle.None;
            if (_stage != null && Open != Tab.Rider) _stage.StopTrick();
            CoinsLabel.style.display = Open == Tab.Rider && !IsFirst ? DisplayStyle.Flex : DisplayStyle.None;
            ShowBackdrop();
            Changed?.Invoke();
        }

        void ShowBackdrop()
        {
            var sharp = Open == Tab.Play && Play.Picking;
            var id = (sharp ? "backdrop-" : "blur-") + _flow.Track.Id;
            if (id == Backdrop) return;
            Backdrop = id;
            _backdrop.style.backgroundImage = _art.Picture(id);
        }
    }
}
