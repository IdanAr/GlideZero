using System;
using System.Collections.Generic;
using System.Globalization;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.UI
{
    /// <summary>The HUD's sums, apart from its drawing.</summary>
    public static class HudMath
    {
        const int TicksPerCount = 60;

        static readonly string[] Counts = { "1", "2", "3" };

        /// <summary>The big text after the given number of ticks, or null for none.</summary>
        public static string CountdownText(int tick, int goTick)
        {
            if (tick >= goTick) return tick < goTick + TicksPerCount ? "GO!" : null;
            var count = (goTick - tick + TicksPerCount - 1) / TicksPerCount;
            return count <= Counts.Length ? Counts[count - 1] : count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The perk slot: the perk held, and a raised shield with its whole seconds left,
        /// rounded up so that it never shows 0 while the shield is still up. A lightning ball
        /// can't be used with nobody ahead, so then it says so in place of the key.
        /// </summary>
        public static string ItemText(ItemType held, bool shieldUp, float shieldSeconds, bool nobodyAhead = false)
        {
            var item = nobodyAhead && held == ItemType.Lightning ? "Lightning ball (no one ahead)" : HeldText(held);
            if (!shieldUp) return item ?? "No perk";
            var shield = string.Format(CultureInfo.InvariantCulture, item == null ? "Shield up ({0} s)" : ", shield up ({0} s)",
                Math.Max(1, (int)Math.Ceiling(shieldSeconds - 1e-4f)));
            return item + shield;
        }

        static string HeldText(ItemType item)
        {
            switch (item)
            {
                case ItemType.Shockwave: return $"Shockwave ({ControlNames.Item})";
                case ItemType.Slick: return $"Slick ({ControlNames.Item})";
                case ItemType.Shield: return $"Shield ({ControlNames.Item})";
                case ItemType.Boost: return $"Boost perk ({ControlNames.Item})";
                case ItemType.Lightning: return $"Lightning ball ({ControlNames.Item})";
                default: return null;
            }
        }

        /// <summary>Minutes, seconds and hundredths.</summary>
        public static string FormatTime(float seconds)
        {
            var hundredths = (long)Math.Round(seconds * 100.0);
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}.{2:00}",
                hundredths / 6000, hundredths / 100 % 60, hundredths % 100);
        }
    }

    /// <summary>True once the rider has been going backwards for a second.</summary>
    public sealed class WrongWayTimer
    {
        const float BackwardsSpeed = -1f;
        const float Delay = 1f - 1e-4f;

        float _seconds;

        public bool Advance(float speed, float deltaTime)
        {
            _seconds = speed < BackwardsSpeed ? _seconds + deltaTime : 0f;
            return _seconds >= Delay;
        }
    }

    /// <summary>A top view of a track fitted into a square, +Z up.</summary>
    public sealed class Minimap
    {
        const float DotSpacing = 10f;

        readonly List<Vector2> _dots = new List<Vector2>();
        readonly Vector2 _centre;
        readonly float _scale;
        readonly float _half;

        /// <summary>A dot every 10 m of the main path, from the square's top-left corner.</summary>
        public IReadOnlyList<Vector2> Dots => _dots;

        public Minimap(TrackDefinition track, float size)
        {
            var points = new List<Vector3>();
            for (var s = 0f; s < track.LapLength; s += DotSpacing)
                points.Add(SimToUnity.ToUnity(track.Main.Sample(s).Position));

            var min = points[0];
            var max = points[0];
            foreach (var p in points)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            _centre = new Vector2((min.x + max.x) / 2f, (min.z + max.z) / 2f);
            _scale = size / Mathf.Max(max.x - min.x, max.z - min.z, 1f);
            _half = size / 2f;
            foreach (var p in points) _dots.Add(Project(p));
        }

        public Vector2 Project(Vector3 world) => new Vector2(
            _half + (world.x - _centre.x) * _scale,
            _half - (world.z - _centre.y) * _scale);
    }
}
