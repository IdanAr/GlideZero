using System;
using System.Collections.Generic;

namespace GlideZero.Game.UI
{
    /// <summary>The names of the controls the screens show: the key, then the gamepad button.</summary>
    public static class ControlNames
    {
        /// <summary>Trick slots 1 to 4: A/S/D/F, and the gamepad's South, East, West and North.</summary>
        public static readonly string[] Tricks = { "A / Pad A", "S / Pad B", "D / Pad X", "F / Pad Y" };

        public const string Boost = "R / RB";
        public const string Item = "Space / LB";
        /// <summary>The next of the three cameras. The gamepad's Select opens the tuning panel, so the d-pad.</summary>
        public const string Camera = "C / D-pad Up";
        /// <summary>Held, with camera B or C: look back.</summary>
        public const string LookBack = "B / R3";
        public const string TabBefore = "Q / LB";
        public const string TabAfter = "E / RB";

        /// <summary>For the list in the settings.</summary>
        public static readonly IReadOnlyList<(string action, string key, string pad)> All = Array.AsReadOnly(new[]
        {
            ("Steer", "Left / Right arrows", "Left stick"),
            ("Speed up", "Up arrow", "Right trigger (RT)"),
            ("Brake", "Down arrow", "Left trigger (LT)"),
            ("Drift", "Tap Down while you steer", "Tap LT while you steer"),
            ("Tricks 1 to 4, in the air", "A, S, D, F", "A, B, X, Y"),
            Row("Boost", Boost),
            Row("Use item", Item),
            Row("Change camera", Camera),
            Row("Look back (hold)", LookBack),
            ("Pause", "Esc", "Start"),
            ("Menu: tab before / after", "Q / E", "LB / RB"),
            ("Menu: choose / back", "Enter / Esc", "A / B"),
        });

        static (string, string, string) Row(string action, string names)
        {
            var parts = names.Split(new[] { " / " }, StringSplitOptions.None);
            return (action, parts[0], parts[1]);
        }
    }
}
