using System;
using System.Collections.Generic;
using GlideZero.Game.Cameras;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// Over the race: place, lap, time, map, boost, item, trick keys, and an arrow for each of
    /// the two nearest riders close behind and out of view. All of it keeps to the edges, off
    /// the road ahead, and drawing a frame of it makes no garbage.
    /// </summary>
    // After the camera, which the arrows are placed by.
    [DefaultExecutionOrder(200)]
    public sealed class RaceHud : MonoBehaviour
    {
        /// <summary>Race seconds for which the camera's keys are shown.</summary>
        const float HintSeconds = 10f;
        /// <summary>From either edge, which keeps the arrows between the trick keys and their mirror image.</summary>
        const float MarkerMargin = 510f;
        const float MarkerSpacing = 110f;
        const int MostShieldSeconds = 30;
        const int MostSecondsLeft = 60;
        static readonly string[] Places = { "1st", "2nd", "3rd", "4th", "5th", "6th", "7th", "8th" };
        static readonly string[] Metres = MakeMetres();
        static readonly string[] Ends = MakeEnds();
        static readonly int ItemCount = Enum.GetValues(typeof(ItemType)).Length;

        sealed class Marker
        {
            public VisualElement Root;
            public ArrowMark Arrow;
            public Label Metres;
        }

        RaceRunner _runner;
        ChaseCamera _chase;
        Camera _camera;
        MedalStore _medals;

        VisualElement _place;
        Label _placeText;
        Label _of;
        Label _lap;
        Clock _clock;
        Label _end;
        VisualElement _records;
        Label _best;
        readonly Label[] _targets = new Label[3];
        MapView _map;
        VisualElement _hints;
        VisualElement _lookBackHint;
        VisualElement _tricks;
        readonly Label[] _trickNames = new Label[ControlNames.Tricks.Length];
        VisualElement _prompt;
        VisualElement _item;
        ItemIcon _itemIcon;
        Label _itemText;
        VisualElement _boost;
        VisualElement _boostFill;
        Label _banner;
        readonly Marker[] _markers = new Marker[RearMarkerMath.MaxMarkers];
        readonly List<VisualElement> _dots = new List<VisualElement>();

        readonly int[] _nearest = new int[RearMarkerMath.MaxMarkers];
        readonly float[] _gaps = new float[RearMarkerMath.MaxMarkers];
        readonly float[] _across = new float[RearMarkerMath.MaxMarkers];
        // Every text the item line has had to show, by item and seconds of shield, and last the
        // ball's with nobody ahead.
        readonly string[] _itemTexts = new string[(ItemCount + 1) * (MostShieldSeconds + 2)];
        string[] _laps;
        WrongWayTimer _wrongWay;
        RaceSimulation _sim;
        int _rider;
        int _goTick;

        internal VisualElement Root { get; private set; }

        static string[] MakeEnds()
        {
            var ends = new string[MostSecondsLeft + 1];
            for (var s = 0; s < ends.Length; s++) ends[s] = $"Race ends in {s} s";
            return ends;
        }

        static string[] MakeMetres()
        {
            var metres = new string[(int)RearMarkerMath.Range + 1];
            for (var m = 0; m < metres.Length; m++) metres[m] = m + " m";
            return metres;
        }

        internal static RaceHud Create(Transform parent, RaceRunner runner, ChaseCamera chase, MedalStore medals)
        {
            var holder = new GameObject("RaceHud");
            holder.transform.SetParent(parent, false);
            var hud = holder.AddComponent<RaceHud>();
            hud._runner = runner;
            hud._chase = chase;
            hud._camera = chase != null ? chase.GetComponent<Camera>() : null;
            hud._medals = medals;
            hud.Build();
            return hud;
        }

        void Build()
        {
            Root = new VisualElement { name = "RaceHud", pickingMode = PickingMode.Ignore };
            Root.AddToClassList("hud");

            var info = Part("hud-info");
            _place = ScreenParts.Box(info, "place");
            _placeText = ScreenParts.Text(_place, "", "place-text");
            _of = ScreenParts.Text(_place, "", "place-of");
            var line = ScreenParts.Box(info, "hud-line");
            _lap = ScreenParts.Text(line, "", "lap");
            _clock = new Clock();
            line.Add(_clock);
            _end = ScreenParts.Text(info, "", "hud-end", "accent");
            _records = ScreenParts.Box(info, "records");
            _best = ScreenParts.Text(_records, "", "record");
            for (var i = 0; i < _targets.Length; i++)
            {
                var row = ScreenParts.Box(_records, "record-row");
                ScreenParts.Box(row, "medal", "small-medal", new[] { "gold", "silver", "bronze" }[i]);
                _targets[i] = ScreenParts.Text(row, "", "record");
            }

            var corner = Part("hud-map");
            _map = new MapView();
            corner.Add(_map);
            _hints = Part("hud-hints");
            ScreenParts.Text(_hints, "Camera: " + ControlNames.Camera, "hud-hint");
            _lookBackHint = ScreenParts.Text(_hints, "Look back: " + ControlNames.LookBack, "hud-hint");

            _tricks = Part("hud-tricks");
            for (var i = 0; i < _trickNames.Length; i++)
            {
                var row = ScreenParts.Box(_tricks, "hud-trick");
                ScreenParts.Text(row, ControlNames.Tricks[i], "hud-key");
                _trickNames[i] = ScreenParts.Text(row, "", "hud-trick-name");
            }

            var foot = Part("hud-foot");
            _prompt = ScreenParts.Box(foot, "hud-chip", "prompt");
            ScreenParts.Text(_prompt, "TRICK NOW", "chip-text");
            _item = ScreenParts.Box(foot, "hud-chip");
            _itemIcon = new ItemIcon();
            _item.Add(_itemIcon);
            _itemText = ScreenParts.Text(_item, "", "chip-text");
            _boost = ScreenParts.Box(foot, "boost");
            ScreenParts.Text(_boost, "BOOST: " + ControlNames.Boost, "boost-text");
            _boostFill = ScreenParts.Box(ScreenParts.Box(_boost, "boost-bar"), "boost-fill");

            var top = Part("hud-top");
            _banner = ScreenParts.Text(top, "", "banner");

            for (var i = 0; i < _markers.Length; i++)
            {
                var marker = _markers[i] = new Marker { Root = Part("marker"), Arrow = new ArrowMark() };
                marker.Root.Add(marker.Arrow);
                marker.Metres = ScreenParts.Text(marker.Root, "", "marker-text");
            }
            ShowMarkers(0, 0f, 0f);
        }

        VisualElement Part(string name)
        {
            var part = ScreenParts.Box(Root, "hud-part", name);
            part.name = name;
            return part;
        }

        /// <summary>Call once the runner has begun a race. The rider is whose race it shows.</summary>
        public void Begin(RaceConfig config, int rider)
        {
            _sim = _runner.Sim;
            _rider = rider;
            _goTick = Mathf.RoundToInt(config.Tuning.CountdownSeconds * SimConstants.TickRate);
            _wrongWay = new WrongWayTimer();

            var solo = config.Mode == RaceMode.Solo;
            Set(_place, solo);
            Set(_records, !solo);
            _of.text = $"of {config.Riders.Count}";
            _laps = new string[config.Track.Laps + 1];
            for (var i = 0; i < _laps.Length; i++) _laps[i] = $"Lap {i}/{config.Track.Laps}";
            var loadout = config.Riders[rider].Loadout;
            for (var i = 0; i < _trickNames.Length; i++) _trickNames[i].text = config.Tricks[loadout[i]].Name;
            if (!solo) ShowRecords(config.Track);

            _map.Show(config.Track);
            foreach (var dot in _dots) dot.RemoveFromHierarchy();
            _dots.Clear();
            for (var i = 0; i < config.Riders.Count; i++)
            {
                var dot = ScreenParts.Box(_map, "dot");
                dot.style.backgroundColor = _runner.View(i).BodyColor;
                _dots.Add(dot);
            }
            // Nothing covers the player's own.
            _dots[rider].AddToClassList("own");
            _dots[rider].BringToFront();
            Refresh(0f);
        }

        void ShowRecords(TrackDefinition track)
        {
            var best = _medals.BestTime(track.RecordId);
            _best.text = best.HasValue ? $"Best {HudMath.FormatTime(best.Value)}" : "No best time yet";
            for (var i = 0; i < _targets.Length; i++) _targets[i].text = HudMath.FormatTime(track.MedalSeconds[i]);
        }

        void LateUpdate() => Refresh(Time.deltaTime);

        internal void Refresh(float deltaTime)
        {
            // The race can be over, or already another one.
            if (_sim == null || _runner.Sim != _sim) return;
            ref readonly var rider = ref _sim.Rider(_rider);
            var finished = rider.FinishTick >= 0;

            var place = 0;
            while (place < _sim.RiderCount - 1 && _sim.Standings[place] != _rider) place++;
            _placeText.text = Places[Mathf.Min(place, Places.Length - 1)];
            _lap.text = _laps[Mathf.Clamp(_sim.Lap(_rider), 0, _laps.Length - 1)];
            // The clock stops for a rider who has finished, while the others still race.
            _clock.Show(finished ? _sim.RaceSeconds - (_sim.Tick - rider.FinishTick) * SimConstants.Dt : _sim.RaceSeconds);
            Set(_hints, _sim.RaceSeconds < HintSeconds);
            Set(_lookBackHint, _chase.Mode != CameraMode.QuarterView);
            // The others get a while longer once the first is home.
            var left = _sim.SecondsLeft;
            if (left != null) ShowEnd(Mathf.CeilToInt(left.Value));
            else Set(_end, false);

            for (var i = 0; i < _dots.Count; i++) Move(_dots[i], _map.Project(_runner.View(i).transform.position));

            _boostFill.style.scale = new Scale(new Vector2(
                Mathf.Clamp01(rider.BoostStored / _sim.Config.Tuning.MaxStoredBoost), 1f));
            _boost.EnableInClassList("active", rider.BoostActiveTimer > 0f);
            var trickNow = rider.Trick.WindowOpen && rider.Trick.Slot < 0 && !finished;
            _tricks.EnableInClassList("active", trickNow);
            Set(_prompt, trickNow);
            ShowItem(rider.HeldItem, rider.ShieldUp, rider.ShieldTimer,
                rider.HeldItem == ItemType.Lightning && _sim.OnePlaceAhead(_rider) < 0);
            // An empty hand needs no words, and Time Attack has no items.
            Set(_item, !trickNow && _sim.Config.Mode == RaceMode.Solo && (rider.HeldItem != ItemType.None || rider.ShieldUp));

            var wrongWay = _wrongWay.Advance(rider.Speed, deltaTime);
            // In time to raise a shield: the ball comes from behind, where the camera hardly looks.
            var aimedAt = _sim.Items.IsAimedAt(_rider);
            ShowBanner(HudMath.CountdownText(_sim.Tick, _goTick)
                ?? (finished ? "FINISHED" : wrongWay ? "WRONG WAY" : aimedAt ? "LIGHTNING BALL!" : null));
            _banner.EnableInClassList("warning", (wrongWay || aimedAt) && !finished);
            FindMarkers(in rider);
        }

        internal void ShowBanner(string text)
        {
            Set(_banner, text != null);
            if (text != null) _banner.text = text;
        }

        internal void ShowEnd(int seconds)
        {
            Set(_end, true);
            _end.text = Ends[Mathf.Clamp(seconds, 0, MostSecondsLeft)];
        }

        internal void ShowItem(ItemType held, bool shieldUp, float shieldSeconds, bool nobodyAhead = false)
        {
            Set(_item, true);
            _itemIcon.Item = held != ItemType.None ? held : shieldUp ? ItemType.Shield : ItemType.None;
            var seconds = shieldUp ? Mathf.Clamp(Mathf.CeilToInt(shieldSeconds - 1e-4f), 0, MostShieldSeconds) + 1 : 0;
            var row = nobodyAhead && held == ItemType.Lightning ? ItemCount : (int)held;
            ref var text = ref _itemTexts[row * (MostShieldSeconds + 2) + seconds];
            text = text ?? HudMath.ItemText(held, shieldUp, shieldSeconds, nobodyAhead);
            _itemText.text = text;
        }

        void FindMarkers(in RiderState rider)
        {
            var shown = 0;
            if (RearMarkerMath.Shown(_chase.Mode, _chase.LookingBack))
            {
                var count = 0;
                for (var i = 0; i < _sim.RiderCount; i++)
                {
                    if (i == _rider) continue;
                    ref readonly var other = ref _sim.Rider(i);
                    if (other.FinishTick < 0 && RearMarkerMath.Behind(rider.Progress, other.Progress, out var gap))
                        RearMarkerMath.Keep(i, gap, _nearest, _gaps, ref count);
                }
                for (var n = 0; n < count; n++)
                {
                    var view = _runner.View(_nearest[n]);
                    var at = view.transform.position;
                    // A rider the player can already see needs no marker on top of them.
                    if (RearMarkerMath.OnScreen(_camera.WorldToViewportPoint(at))) continue;
                    _markers[shown].Arrow.Colour = view.BodyColor;
                    _markers[shown].Metres.text = Metres[Mathf.Clamp(Mathf.RoundToInt(_gaps[n]), 0, Metres.Length - 1)];
                    _across[shown] = RearMarkerMath.ScreenX(_camera.transform.InverseTransformPoint(at));
                    shown++;
                }
            }
            ShowMarkers(shown, _across[0], _across[1]);
        }

        /// <summary>The first count markers at these shares of the way across, the second moved off the first.</summary>
        internal void ShowMarkers(int count, float first, float second)
        {
            Set(_markers[0].Root, count > 0);
            Set(_markers[1].Root, count > 1);
            var right = Root.layout.width - MarkerMargin;
            var x = Mathf.Lerp(MarkerMargin, right, first);
            if (count > 0) Move(_markers[0].Root, new Vector2(x, 0f));
            if (count > 1)
                Move(_markers[1].Root, new Vector2(RearMarkerMath.Beside(
                    Mathf.Lerp(MarkerMargin, right, second), x, MarkerSpacing, MarkerMargin, right), 0f));
        }

        static void Move(VisualElement part, Vector2 to) => part.style.translate = new Translate(to.x, to.y);

        static void Set(VisualElement part, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (part.style.display != display) part.style.display = display;
        }
    }
}
