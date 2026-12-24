using System;
using GlideZero.Game.Equipment;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace GlideZero.Game.UI
{
    /// <summary>
    /// How a rider rides, in the points that clothes give, board included. The middle of a bar
    /// is the Allround board without clothes, and a point is as long on every bar.
    /// </summary>
    sealed class StatBars
    {
        /// <summary>The points from the middle to an end: the strongest board with a full stat needs 118.</summary>
        const float Reach = 122f;
        static readonly Stat[] Stats = (Stat[])Enum.GetValues(typeof(Stat));

        readonly Label _title;
        readonly VisualElement[] _fills = new VisualElement[Stats.Length];
        readonly VisualElement[] _changes = new VisualElement[Stats.Length];
        readonly Label[] _before = new Label[Stats.Length];
        readonly Label[] _numbers = new Label[Stats.Length];

        internal VisualElement Root { get; }

        internal StatBars(VisualElement parent)
        {
            Root = ScreenParts.Box(parent);
            _title = ScreenParts.Text(Root, "", "heading");
            for (var i = 0; i < Stats.Length; i++)
            {
                var stat = ScreenParts.Box(Root, "stat");
                var words = ScreenParts.Box(stat, "stat-words");
                ScreenParts.Text(words, Stats[i].ToString(), "stat-name");
                _before[i] = ScreenParts.Text(words, "", "stat-before");
                _numbers[i] = ScreenParts.Text(words, "", "stat-number");
                var bar = ScreenParts.Box(stat, "progress", "stat-bar");
                _fills[i] = ScreenParts.Box(bar, "progress-fill");
                _changes[i] = ScreenParts.Box(bar, "stat-change");
                ScreenParts.Box(bar, "stat-middle");
            }
        }

        /// <summary>From the numbers a race on a street track would use.</summary>
        internal static float Points(Stat stat, RiderStats stats, BoardDefinition board)
        {
            var tuning = TuningSet.For(RidingRules.Street);
            float Of(RiderStats of, BoardDefinition on)
            {
                var ride = StatModel.Derive(of, on, tuning);
                return stat switch
                {
                    Stat.Speed => ride.MaxSpeed,
                    Stat.Acceleration => ride.Accel,
                    Stat.Cornering => ride.MaxLateralAccel,
                    _ => ride.LandingTolerance,
                };
            }
            var even = Of(default, Boards.Allround);
            var full = Of(new RiderStats { TopSpeed = 1f, Acceleration = 1f, Cornering = 1f, Balance = 1f }, Boards.Allround);
            return PieceCatalog.FullStat * (Of(stats, board) - even) / (full - even);
        }

        /// <summary>How much of its bar is filled.</summary>
        internal static float Share(float points) => Mathf.Clamp01(0.5f + 0.5f * points / Reach);

        internal static string Number(float points)
        {
            var whole = Mathf.RoundToInt(points);
            return whole > 0 ? "+" + whole : whole.ToString();
        }

        /// <param name="then">What it would become; the same as now for no change.</param>
        internal void Show(string title, RiderStats now, RiderStats then, BoardDefinition board)
        {
            _title.text = title;
            for (var i = 0; i < Stats.Length; i++)
            {
                var (from, to) = (Points(Stats[i], now, board), Points(Stats[i], then, board));
                var changes = Number(from) != Number(to);
                var (low, high) = (Share(Mathf.Min(from, to)), Share(Mathf.Max(from, to)));
                _fills[i].style.width = Length.Percent(100f * low);
                _changes[i].style.left = Length.Percent(100f * low);
                _changes[i].style.width = Length.Percent(100f * (high - low));
                _changes[i].style.display = changes ? DisplayStyle.Flex : DisplayStyle.None;
                _changes[i].EnableInClassList("lost", to < from);
                _before[i].style.display = changes ? DisplayStyle.Flex : DisplayStyle.None;
                _before[i].text = Number(from) + " to";
                _numbers[i].text = Number(to);
            }
        }
    }
}
