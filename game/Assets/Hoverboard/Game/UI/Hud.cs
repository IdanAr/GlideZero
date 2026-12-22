using Hoverboard.Game.Persistence;
using Hoverboard.Game.Race;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.UI
{
    /// <summary>The race screen: lap, position, time, boost, item, trick keys and minimap.</summary>
    public sealed class Hud
    {
        const float MapSize = 300f;
        const float MapMargin = 30f;
        const float BarWidth = 500f;

        static readonly string[] Keys = { "A", "S", "D", "F" };

        readonly RaceRunner _runner;
        readonly MedalStore _medals;
        readonly string[] _tricks = new string[Keys.Length];
        Minimap _map;
        WrongWayTimer _wrongWayTimer;
        bool _wrongWay;
        string _best;
        string _targets;

        public Hud(RaceRunner runner, MedalStore medals)
        {
            _runner = runner;
            _medals = medals;
        }

        /// <summary>Call once the runner has begun a race.</summary>
        public void Begin(RaceConfig config)
        {
            _map = new Minimap(config.Track, MapSize);
            _wrongWayTimer = new WrongWayTimer();
            _wrongWay = false;

            var loadout = config.Riders[_runner.LocalRider].Loadout;
            for (var i = 0; i < _tricks.Length; i++) _tricks[i] = $"{Keys[i]}  {config.Tricks[loadout[i]].Name}";

            _best = _targets = null;
            if (config.Mode != RaceMode.TimeAttack) return;
            var best = _medals.BestTime(config.Track.Id);
            _best = $"Best  {(best.HasValue ? HudMath.FormatTime(best.Value) : "—")}";
            var medals = config.Track.MedalSeconds;
            _targets = $"Gold {HudMath.FormatTime(medals[0])}   Silver {HudMath.FormatTime(medals[1])}"
                + $"   Bronze {HudMath.FormatTime(medals[2])}";
        }

        /// <summary>Once a frame while racing, with scaled time.</summary>
        public void Tick(float deltaTime)
        {
            var sim = _runner.Sim;
            if (sim == null) return;
            _wrongWay = _wrongWayTimer.Advance(sim.Rider(_runner.LocalRider).Speed, deltaTime);
        }

        public void Draw(UiKit ui)
        {
            var sim = _runner.Sim;
            if (sim == null) return;
            var local = _runner.LocalRider;
            ref readonly var rider = ref sim.Rider(local);
            var config = sim.Config;

            DrawRace(ui, sim, local, in rider);
            DrawBoost(ui, config, in rider);
            DrawTricks(ui);
            DrawMap(ui, sim, local);

            var centre = ui.Width / 2f;
            var countdown = HudMath.CountdownText(sim.Tick,
                Mathf.RoundToInt(config.Tuning.CountdownSeconds * SimConstants.TickRate));
            if (countdown != null)
                ui.Label(new Rect(centre - 400f, ui.Height * 0.08f, 800f, 200f), countdown, 160,
                    TextAnchor.MiddleCenter);
            else if (rider.FinishTick >= 0)
                ui.Label(new Rect(centre - 400f, ui.Height * 0.22f, 800f, 120f), "FINISHED", 90,
                    TextAnchor.MiddleCenter, UiKit.Accent);
            else if (_wrongWay)
                ui.Label(new Rect(centre - 400f, ui.Height * 0.22f, 800f, 120f), "WRONG WAY", 90,
                    TextAnchor.MiddleCenter, new Color(1f, 0.3f, 0.3f));
        }

        void DrawRace(UiKit ui, RaceSimulation sim, int local, in RiderState rider)
        {
            var timeAttack = sim.Config.Mode == RaceMode.TimeAttack;
            ui.Panel(new Rect(20f, 20f, timeAttack ? 640f : 320f, timeAttack ? 230f : 180f));
            ui.Label(new Rect(40f, 30f, 300f, 50f), $"Lap {sim.Lap(local)}/{sim.Config.Track.Laps}", 40);

            // The clock stops for a rider who has finished, while the others still race.
            var seconds = rider.FinishTick < 0
                ? sim.RaceSeconds
                : sim.RaceSeconds - (sim.Tick - rider.FinishTick) * SimConstants.Dt;
            ui.Label(new Rect(40f, 85f, 300f, 60f), HudMath.FormatTime(seconds), 48);

            if (timeAttack)
            {
                ui.Label(new Rect(40f, 150f, 600f, 40f), _best, 28);
                ui.Label(new Rect(40f, 195f, 600f, 40f), _targets, 26);
                return;
            }

            var position = 1;
            while (position < sim.RiderCount && sim.Standings[position - 1] != local) position++;
            ui.Label(new Rect(40f, 148f, 300f, 45f), $"Position {position}/{sim.RiderCount}", 36);
        }

        void DrawBoost(UiKit ui, RaceConfig config, in RiderState rider)
        {
            var bar = new Rect(ui.Width / 2f - BarWidth / 2f, ui.Height - 70f, BarWidth, 30f);
            var active = rider.BoostActiveTimer > 0f;
            if (active)
            {
                var pulse = 0.5f + 0.3f * Mathf.Sin(Time.unscaledTime * 14f);
                ui.Fill(new Rect(bar.x - 10f, bar.y - 10f, bar.width + 20f, bar.height + 20f),
                    new Color(1f, 0.7f, 0.1f, pulse));
            }
            ui.Panel(bar);
            var fill = bar;
            fill.width *= Mathf.Clamp01(rider.BoostStored / config.Tuning.MaxStoredBoost);
            ui.Fill(fill, active ? new Color(1f, 0.9f, 0.3f) : UiKit.Accent);
            ui.Label(bar, "BOOST  (R)", 22, TextAnchor.MiddleCenter);

            if (config.Mode != RaceMode.Solo) return;
            ui.Label(new Rect(bar.x, bar.y - 60f, bar.width, 45f), ItemText(rider.HeldItem), 32,
                TextAnchor.MiddleCenter);
        }

        static string ItemText(ItemType item)
        {
            switch (item)
            {
                case ItemType.Shockwave: return "Shockwave  (Space)";
                case ItemType.Slick: return "Slick  (Space)";
                case ItemType.Shield: return "Shield  (Space)";
                case ItemType.Boost: return "Boost item  (Space)";
                default: return "No item";
            }
        }

        void DrawTricks(UiKit ui)
        {
            var top = ui.Height - 230f;
            ui.Panel(new Rect(20f, top, 280f, 210f));
            for (var i = 0; i < _tricks.Length; i++)
                ui.Label(new Rect(40f, top + 10f + i * 48f, 260f, 45f), _tricks[i], 30);
        }

        void DrawMap(UiKit ui, RaceSimulation sim, int local)
        {
            var x = ui.Width - MapSize - MapMargin;
            const float y = MapMargin;
            ui.Panel(new Rect(x - 15f, y - 15f, MapSize + 30f, MapSize + 30f));

            var dots = _map.Dots;
            for (var i = 0; i < dots.Count; i++)
                Dot(ui, x, y, dots[i], 6f, new Color(1f, 1f, 1f, 0.45f));

            // The local rider last, so that nothing covers it.
            for (var i = 0; i < sim.RiderCount; i++)
                if (i != local) Dot(ui, x, y, _map.Project(_runner.View(i).transform.position), 12f,
                    _runner.View(i).BodyColor);
            var own = _map.Project(_runner.View(local).transform.position);
            Dot(ui, x, y, own, 22f, Color.white);
            Dot(ui, x, y, own, 14f, _runner.View(local).BodyColor);
        }

        static void Dot(UiKit ui, float x, float y, Vector2 at, float size, Color color) =>
            ui.Fill(new Rect(x + at.x - size / 2f, y + at.y - size / 2f, size, size), color);
    }
}
