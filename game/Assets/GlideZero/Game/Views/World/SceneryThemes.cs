using System.Collections.Generic;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>A prop a theme uses.</summary>
    sealed class ThemeProp
    {
        public string Id;
        /// <summary>It belongs on the water, and nowhere else.</summary>
        public bool Floats;
        /// <summary>Borrowed from a day track, so it stands dark at night while the others are lit.</summary>
        public bool FromTheDay;
    }

    /// <summary>A sign with a word on it, beside the road.</summary>
    sealed class ThemeSign
    {
        public string Text;
        public string Colour;
        public float S;
        /// <summary>Minus one is left of the road.</summary>
        public float Side;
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
        public IReadOnlyList<ThemeSign> Signs { get; }

        public SceneryTheme(ThemeProp[] props, SceneryZone[] zones, Landmark[] landmarks,
            params ThemeSign[] signs)
        {
            foreach (var prop in props) _props.Add(prop.Id, prop);
            Zones = zones;
            Landmarks = landmarks;
            Signs = signs;
        }

        /// <summary>For tall buildings: none may hide the road that the riders are coming to.</summary>
        public bool KeepsRoadAheadInView { get; set; }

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
                P("prop-carousel"), P("prop-coaster-hill"), P("prop-giant-balloon"),
                P("prop-lakeside-pavilion"),
                P("prop-striped-tent"), P("prop-snack-stall"), P("prop-ticket-booth"),
                P("prop-teacup-ride"), P("prop-fountain"), P("prop-balloon-cart"),
                P("prop-flower-tower"), P("prop-bandstand"),
                P("prop-tree-round"), P("prop-tree-cone"), P("prop-tree-twin"),
                P("prop-hedge-long"), P("prop-hedge-ball"), P("prop-flower-bed"),
                P("prop-bench"), P("prop-lamp"), P("prop-bunting-pole"),
                P("prop-barrel"), P("prop-signpost"), P("prop-duck-boat", true)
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
                P("prop-arcade-hall"), P("prop-lit-wheel"), P("prop-drop-tower"),
                P("prop-food-stall"), P("prop-claw-kiosk"), P("prop-canal-jetty", true),
                P("prop-vending-wall"), P("prop-photo-booth"), P("prop-sign-tower"),
                P("prop-neon-palm"), P("prop-lantern-string"), P("prop-crate-stack"),
                P("prop-barrier-light"), P("prop-stool-set"), P("prop-canal-boat", true),
                P("prop-vent-box"), P("prop-arcade-sign"),
                FromTheDay("prop-tree-round"), FromTheDay("prop-tree-cone"),
                FromTheDay("prop-bench")
            },
            new[]
            {
                // The arcades, round the line.
                Z(-80f, new[] { "vending-wall", "barrier-light", "arcade-sign", "stool-set", "bench", "photo-booth", "crate-stack" },
                    new[] { "claw-kiosk", "sign-tower", "neon-palm", "photo-booth", "arcade-sign", "vending-wall", "food-stall" },
                    new[] { "neon-palm", "sign-tower", "tree-round", "claw-kiosk" }),
                // The back alleys, through the bends.
                Z(120f, new[] { "crate-stack", "vent-box", "barrier-light", "vending-wall", "lantern-string", "bench" },
                    new[] { "crate-stack", "vent-box", "sign-tower", "tree-cone", "photo-booth", "tree-round", "neon-palm" },
                    new[] { "tree-cone", "tree-round", "sign-tower", "neon-palm" }),
                // The night market, down the avenue.
                Z(420f, new[] { "lantern-string", "stool-set", "barrier-light", "crate-stack", "bench", "vending-wall", "arcade-sign" },
                    new[] { "food-stall", "lantern-string", "claw-kiosk", "stool-set", "sign-tower", "photo-booth", "neon-palm" },
                    new[] { "neon-palm", "food-stall", "tree-round", "sign-tower" }),
                // The canal.
                Z(680f, new[] { "barrier-light", "bench", "lantern-string", "crate-stack", "stool-set", "vent-box", "vending-wall" },
                    new[] { "canal-boat", "neon-palm", "canal-jetty", "tree-round", "food-stall", "canal-boat", "tree-cone", "sign-tower" },
                    new[] { "neon-palm", "canal-boat", "tree-round", "tree-cone" })
            },
            new[]
            {
                L("prop-arcade-hall", 34f, -20f), L("prop-lit-wheel", 685f, -26f), L("prop-drop-tower", 300f, -22f),
                L("prop-lit-wheel", 150f, 22f), L("prop-arcade-hall", 520f, 20f)
            },
            new[]
            {
                Sign("ARCADE", 58f, -1f, "#FFD23D"), Sign("BACK ALLEY", 225f, 1f, "#7CFF4F"),
                Sign("NIGHT MARKET", 440f, -1f, "#FF8A1F"), Sign("NOODLES", 560f, 1f, "#FFD23D"),
                Sign("CANAL WAY", 715f, -1f, "#00F0FF")
            });

        public static readonly SceneryTheme Alley = new SceneryTheme(
            new[]
            {
                P("prop-alley-building"), P("prop-alley-shed"), P("prop-alley-pipes"), P("prop-alley-crates"),
                P("prop-alley-pole"), P("prop-alley-barrel"), P("prop-alley-tyres"), P("prop-alley-block"),
                P("prop-tree-round"), P("prop-tree-cone")
            },
            new[]
            {
                // The yards round the line.
                Z(-60f, new[] { "alley-crates", "alley-barrel", "alley-tyres", "alley-block" },
                    new[] { "alley-building", "alley-shed", "alley-pole", "alley-crates", "alley-pipes", "alley-building" },
                    new[] { "alley-building", "alley-shed", "alley-building", "tree-round" }),
                // The works, inside and round the two hairpins.
                Z(70f, new[] { "alley-tyres", "alley-barrel", "alley-pipes", "alley-block", "alley-crates" },
                    new[] { "alley-pipes", "alley-shed", "alley-pole", "alley-crates", "alley-building", "tree-cone" },
                    new[] { "alley-building", "alley-shed", "alley-building", "tree-cone" }),
                // The depot, down the row of barrels.
                Z(230f, new[] { "alley-barrel", "alley-crates", "alley-tyres", "alley-block" },
                    new[] { "alley-shed", "alley-crates", "alley-pole", "alley-building", "alley-pipes", "alley-shed" },
                    new[] { "alley-shed", "alley-building", "alley-building", "tree-round" }),
                // The back streets, from the jump home.
                Z(400f, new[] { "alley-block", "alley-crates", "alley-barrel", "alley-tyres" },
                    new[] { "alley-building", "alley-pole", "alley-pipes", "alley-shed", "alley-building", "tree-round" },
                    new[] { "alley-building", "alley-building", "alley-shed", "tree-round" })
            },
            new Landmark[0]);

        public static readonly SceneryTheme City = new SceneryTheme(
            new[]
            {
                P("prop-city-block"), P("prop-city-tower"), P("prop-city-shop"), P("prop-city-vending"),
                P("prop-city-lamp"), P("prop-city-roof"),
                FromTheDay("prop-alley-crates"), FromTheDay("prop-alley-pipes"), FromTheDay("prop-alley-tyres"),
                FromTheDay("prop-alley-shed"), FromTheDay("prop-alley-pole")
            },
            new[]
            {
                // The square round the line.
                Z(-70f, new[] { "city-vending", "city-lamp", "alley-crates", "alley-pipes", "alley-tyres" },
                    new[] { "city-shop", "city-vending", "alley-pole", "city-block", "alley-pipes" },
                    new[] { "city-tower", "city-block", "city-shop", "city-tower" }),
                // Old town, up the hairpins.
                Z(130f, new[] { "alley-crates", "city-vending", "city-lamp", "alley-tyres", "alley-pipes" },
                    new[] { "city-shop", "alley-pipes", "city-roof", "alley-pole", "alley-crates", "city-shop" },
                    new[] { "city-block", "city-tower", "city-shop", "city-block" }),
                // The avenue and the straight along the top.
                Z(430f, new[] { "city-lamp", "alley-tyres", "city-vending", "alley-crates", "alley-pipes" },
                    new[] { "city-shop", "city-block", "city-vending", "alley-pole", "city-roof" },
                    new[] { "city-tower", "city-tower", "city-block" }),
                // The works, down the long straight and home.
                Z(800f, new[] { "alley-pipes", "city-lamp", "alley-crates", "alley-tyres", "city-vending" },
                    new[] { "city-roof", "alley-pipes", "city-shop", "alley-pole", "city-block", "alley-shed" },
                    new[] { "city-block", "city-tower", "city-block", "city-shop" })
            },
            new Landmark[0],
            Sign("OLD TOWN", 165f, -1f, "#FFB82E"), Sign("SKYLINE AVENUE", 440f, 1f, "#35D6FF"),
            Sign("LOWER WORKS", 900f, 1f, "#FF3FD2"))
        { KeepsRoadAheadInView = true };

        public static SceneryTheme Of(TrackDefinition track) =>
            track.Rules == RidingRules.Street ? track.IsNight ? City : Alley : track.IsNight ? NeonDistrict : SkyPark;

        static ThemeProp P(string id, bool floats = false) =>
            new ThemeProp { Id = id, Floats = floats };

        static ThemeProp FromTheDay(string id) =>
            new ThemeProp { Id = id, FromTheDay = true };

        static ThemeSign Sign(string text, float s, float side, string colour) =>
            new ThemeSign { Text = text, S = s, Side = side, Colour = colour };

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
