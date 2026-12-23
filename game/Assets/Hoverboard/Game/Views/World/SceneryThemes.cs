using System.Collections.Generic;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>A prop a theme uses. The sizes hold until its model is made: then the model's own count.</summary>
    sealed class ThemeProp
    {
        public string Id;
        public float Radius;
        public float Height;
        /// <summary>It belongs on the water, and nowhere else.</summary>
        public bool Floats;
    }

    /// <summary>A strip along both sides of the road, in metres from the wall, and what stands in it.</summary>
    sealed class SceneryBand
    {
        public float From;
        public float To;
        /// <summary>Props for each 100 metres of road, both sides together.</summary>
        public float Per100Metres;
    }

    /// <summary>A part of the track with a character of its own, up to where the next one starts.</summary>
    sealed class SceneryZone
    {
        /// <summary>Metres along the track. Below zero counts back from the line.</summary>
        public float From;
        /// <summary>What stands in each of the theme's bands, nearest first.</summary>
        public string[][] Props;
    }

    /// <summary>One large thing placed by hand: metres along the track and right of its middle.</summary>
    sealed class Landmark
    {
        public string PropId;
        public float S;
        public float Lateral;
    }

    sealed class SceneryTheme
    {
        readonly Dictionary<string, ThemeProp> _props = new Dictionary<string, ThemeProp>();

        /// <summary>Nearest first, the same all the way round.</summary>
        public static readonly IReadOnlyList<SceneryBand> Bands = new[]
        {
            new SceneryBand { From = 2f, To = 8f, Per100Metres = 26f },
            new SceneryBand { From = 8f, To = 25f, Per100Metres = 32f },
            new SceneryBand { From = 25f, To = 60f, Per100Metres = 26f }
        };

        /// <summary>In the order they come along the track; the last one runs over the line to the first.</summary>
        public IReadOnlyList<SceneryZone> Zones { get; }
        public IReadOnlyList<Landmark> Landmarks { get; }

        public SceneryTheme(ThemeProp[] props, SceneryZone[] zones, Landmark[] landmarks)
        {
            foreach (var prop in props) _props.Add(prop.Id, prop);
            Zones = zones;
            Landmarks = landmarks;
        }

        public IEnumerable<string> PropIds => _props.Keys;

        public SceneryZone ZoneAt(float s, float lapLength)
        {
            SceneryZone here = null, last = null;
            float hereFrom = -1f, lastFrom = -1f;
            foreach (var zone in Zones)
            {
                var from = Mathf.Repeat(zone.From, lapLength);
                if (from <= s && from > hereFrom) (here, hereFrom) = (zone, from);
                if (from > lastFrom) (last, lastFrom) = (zone, from);
            }
            return here ?? last;
        }

        public ThemeProp Prop(string id) => _props.TryGetValue(id, out var prop) ? prop : null;
    }

    static class SceneryThemes
    {
        public static readonly SceneryTheme SkyPark = new SceneryTheme(
            new[]
            {
                P("prop-carousel", 6f, 7f), P("prop-coaster-hill", 10f, 12f), P("prop-giant-balloon", 6f, 14f),
                P("prop-lakeside-pavilion", 6f, 6f),
                P("prop-striped-tent", 3f, 4f), P("prop-snack-stall", 1.8f, 3f), P("prop-ticket-booth", 1.4f, 3f),
                P("prop-teacup-ride", 3.5f, 2.5f), P("prop-fountain", 2.5f, 2.5f), P("prop-balloon-cart", 1.3f, 2.8f),
                P("prop-flower-tower", 1.5f, 3.5f), P("prop-bandstand", 3.5f, 4.5f),
                P("prop-tree-round", 1.5f, 3.6f), P("prop-tree-cone", 1.2f, 4.2f), P("prop-tree-twin", 1.8f, 4f),
                P("prop-hedge-long", 1.3f, 1f), P("prop-hedge-ball", 0.8f, 1.2f), P("prop-flower-bed", 1.2f, 0.6f),
                P("prop-bench", 0.9f, 0.9f), P("prop-lamp", 0.4f, 3f), P("prop-bunting-pole", 0.5f, 3f),
                P("prop-barrel", 0.5f, 0.9f), P("prop-signpost", 0.6f, 2f), P("prop-duck-boat", 1.2f, 1.8f, true)
            },
            new[]
            {
                // The start plaza: a crowd's worth of stalls round the line.
                Z(-70f, new[] { "bunting-pole", "balloon-cart", "bench", "flower-bed", "barrel", "hedge-ball", "lamp" },
                    new[] { "ticket-booth", "snack-stall", "striped-tent", "fountain", "flower-tower", "tree-round", "bandstand" },
                    new[] { "striped-tent", "tree-round", "tree-twin", "bandstand" }),
                // The gardens, through the bends.
                Z(120f, new[] { "hedge-long", "hedge-ball", "flower-bed", "bench", "signpost", "lamp" },
                    new[] { "tree-twin", "tree-round", "tree-cone", "flower-tower", "fountain", "flower-bed", "hedge-long" },
                    new[] { "tree-twin", "tree-round", "tree-cone" }),
                // The avenue: tents and rides in rows.
                Z(290f, new[] { "lamp", "bunting-pole", "balloon-cart", "bench", "hedge-ball", "barrel", "signpost" },
                    new[] { "striped-tent", "snack-stall", "ticket-booth", "teacup-ride", "tree-round", "bandstand", "flower-tower" },
                    new[] { "tree-round", "tree-cone", "striped-tent" }),
                // The hairpin, in the pines below the coaster.
                Z(530f, new[] { "barrel", "bunting-pole", "signpost", "lamp", "flower-bed", "bench", "hedge-ball" },
                    new[] { "tree-cone", "striped-tent", "ticket-booth", "teacup-ride", "snack-stall", "tree-round" },
                    new[] { "tree-cone", "tree-cone", "tree-round" }),
                // The long way down to the lake.
                Z(690f, new[] { "bench", "flower-bed", "lamp", "hedge-long", "signpost", "hedge-ball", "barrel" },
                    new[] { "tree-round", "tree-twin", "tree-cone", "duck-boat", "flower-tower", "duck-boat", "snack-stall", "fountain" },
                    new[] { "tree-round", "tree-twin", "tree-cone", "duck-boat" })
            },
            new[]
            {
                L("prop-carousel", 34f, -18f), L("prop-giant-balloon", 200f, -21f), L("prop-giant-balloon", 420f, 19f),
                L("prop-coaster-hill", 590f, -23f), L("prop-lakeside-pavilion", 885f, 27f)
            });

        public static readonly SceneryTheme NeonDistrict = new SceneryTheme(
            new[]
            {
                P("prop-arcade-hall", 8f, 9f), P("prop-lit-wheel", 7f, 14f), P("prop-drop-tower", 4f, 16f),
                P("prop-food-stall", 1.8f, 3f), P("prop-claw-kiosk", 1.4f, 2.8f), P("prop-canal-jetty", 2.5f, 1.2f, true),
                P("prop-vending-wall", 1.6f, 2.4f), P("prop-photo-booth", 1.2f, 2.4f), P("prop-sign-tower", 1.5f, 5f),
                P("prop-neon-palm", 1.4f, 4f), P("prop-lantern-string", 1.5f, 3f), P("prop-crate-stack", 0.9f, 1.6f),
                P("prop-barrier-light", 0.6f, 1f), P("prop-stool-set", 0.9f, 1f), P("prop-canal-boat", 1.5f, 1.4f, true),
                P("prop-vent-box", 0.8f, 1.2f), P("prop-arcade-sign", 1.5f, 3f),
                P("prop-tree-round", 1.5f, 3.6f), P("prop-tree-cone", 1.2f, 4.2f), P("prop-bench", 0.9f, 0.9f)
            },
            new[]
            {
                Z(0f, new[]
                    {
                        "crate-stack", "barrier-light", "stool-set", "vent-box", "bench", "lantern-string", "vending-wall",
                        "photo-booth", "arcade-sign"
                    },
                    new[]
                    {
                        "neon-palm", "food-stall", "claw-kiosk", "sign-tower", "tree-round", "tree-cone", "canal-jetty",
                        "canal-boat", "vending-wall"
                    },
                    new[] { "neon-palm", "tree-round", "tree-cone", "sign-tower" })
            },
            new[]
            {
                L("prop-arcade-hall", 30f, -19f), L("prop-lit-wheel", 170f, -19f), L("prop-drop-tower", 420f, -17f)
            });

        static ThemeProp P(string id, float radius, float height, bool floats = false) =>
            new ThemeProp { Id = id, Radius = radius, Height = height, Floats = floats };

        /// <summary>The ids come without their "prop-".</summary>
        static SceneryZone Z(float from, params string[][] props)
        {
            foreach (var band in props)
                for (var i = 0; i < band.Length; i++) band[i] = "prop-" + band[i];
            return new SceneryZone { From = from, Props = props };
        }

        static Landmark L(string id, float s, float lateral) => new Landmark { PropId = id, S = s, Lateral = lateral };
    }
}
