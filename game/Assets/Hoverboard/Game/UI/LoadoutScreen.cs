using System;
using Hoverboard.Game.Boot;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.UI
{
    /// <summary>The four tricks, the board and the outfit.</summary>
    public sealed class LoadoutScreen
    {
        static readonly string[] Keys = { "A", "S", "D", "F" };
        static readonly string[] Outfits = { "Outfit 1", "Outfit 2", "Outfit 3" };
        static readonly string[] Stats = { "Top speed", "Acceleration", "Grip", "Cornering" };

        // The range the bars span, wide enough for every board's multipliers.
        const float BarMin = 0.7f;
        const float BarMax = 1.3f;

        readonly GameFlow _flow;
        readonly string[] _tricks;

        public event Action ConfirmPressed;
        public event Action BackPressed;

        public LoadoutScreen(GameFlow flow)
        {
            _flow = flow;
            _tricks = new string[flow.Tricks.All.Count];
            for (var i = 0; i < _tricks.Length; i++)
            {
                var trick = flow.Tricks[i];
                _tricks[i] = $"{trick.Name}\nsmall {trick.SmallSeconds:0.00} s · big {trick.BigSeconds:0.00} s";
            }
        }

        public void Draw(UiKit ui)
        {
            var centre = ui.Width / 2f;
            var top = (ui.Height - 1080f) / 2f;
            ui.Panel(new Rect(centre - 900f, top + 40f, 1800f, 1000f));
            ui.Label(new Rect(centre - 860f, top + 60f, 800f, 70f), "Pick 4 tricks", 48);

            var picks = _flow.Loadout;
            for (var i = 0; i < _tricks.Length; i++)
            {
                var area = new Rect(centre - 860f + (i % 2) * 430f, top + 160f + (i / 2) * 150f, 400f, 120f);
                var key = Array.IndexOf(picks, i);
                if (ui.Button(area, _tricks[i], key >= 0, 28)) _flow.ToggleTrick(i);
                if (key >= 0) ui.Label(new Rect(area.x + 14f, area.y + 4f, 80f, 40f), Keys[key], 30,
                    color: UiKit.Accent);
            }

            ui.Label(new Rect(centre + 80f, top + 60f, 600f, 70f), "Board", 48);
            var boards = Boards.All;
            for (var i = 0; i < boards.Count; i++)
                if (ui.Button(new Rect(centre + 80f + i * 260f, top + 160f, 240f, 80f), boards[i].Name,
                        boards[i] == _flow.Board))
                    _flow.Board = boards[i];

            var board = _flow.Board;
            Bar(ui, centre + 80f, top + 280f, Stats[0], board.MaxSpeedMul);
            Bar(ui, centre + 80f, top + 340f, Stats[1], board.AccelMul);
            Bar(ui, centre + 80f, top + 400f, Stats[2], board.GripMul);
            Bar(ui, centre + 80f, top + 460f, Stats[3], board.LateralAccelMul);

            ui.Label(new Rect(centre + 80f, top + 540f, 600f, 70f), "Outfit", 48);
            for (var i = 0; i < Outfits.Length; i++)
                if (ui.Button(new Rect(centre + 80f + i * 260f, top + 630f, 240f, 80f), Outfits[i], _flow.Outfit == i))
                    _flow.Outfit = i;

            if (ui.Button(new Rect(centre - 420f, top + 900f, 260f, 90f), "Back"))
                BackPressed?.Invoke();
            GUI.enabled = _flow.CanConfirmLoadout;
            if (ui.Button(new Rect(centre - 100f, top + 900f, 520f, 90f), "Confirm  (Enter)", size: 36))
                ConfirmPressed?.Invoke();
            GUI.enabled = true;
        }

        static void Bar(UiKit ui, float x, float y, string name, float multiplier)
        {
            ui.Label(new Rect(x, y, 220f, 40f), name, 28);
            var track = new Rect(x + 240f, y + 8f, 400f, 24f);
            ui.Fill(track, new Color(1f, 1f, 1f, 0.15f));
            track.width *= Mathf.InverseLerp(BarMin, BarMax, multiplier);
            ui.Fill(track, UiKit.Accent);
            // The mark of an even 1.
            ui.Fill(new Rect(x + 240f + 400f * Mathf.InverseLerp(BarMin, BarMax, 1f) - 1f, y + 2f, 3f, 36f),
                Color.white);
            ui.Label(new Rect(x + 660f, y, 120f, 40f), $"×{multiplier:0.00}", 28);
        }
    }
}
