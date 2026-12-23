using System.Collections.Generic;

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
        public string[] Props;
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

        public IReadOnlyList<SceneryBand> Bands { get; }
        public IReadOnlyList<Landmark> Landmarks { get; }

        public SceneryTheme(ThemeProp[] props, SceneryBand[] bands, Landmark[] landmarks)
        {
            foreach (var prop in props) _props.Add(prop.Id, prop);
            Bands = bands;
            Landmarks = landmarks;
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
                new SceneryBand
                {
                    From = 2f, To = 8f, Per100Metres = 22f, Props = new[]
                    {
                        "prop-hedge-long", "prop-hedge-ball", "prop-flower-bed", "prop-bench", "prop-lamp",
                        "prop-bunting-pole", "prop-barrel", "prop-signpost", "prop-balloon-cart"
                    }
                },
                new SceneryBand
                {
                    From = 8f, To = 25f, Per100Metres = 24f, Props = new[]
                    {
                        "prop-tree-round", "prop-tree-cone", "prop-tree-twin", "prop-striped-tent", "prop-snack-stall",
                        "prop-ticket-booth", "prop-teacup-ride", "prop-fountain", "prop-flower-tower",
                        "prop-bandstand", "prop-duck-boat"
                    }
                },
                new SceneryBand
                {
                    From = 25f, To = 60f, Per100Metres = 18f, Props = new[]
                    {
                        "prop-tree-round", "prop-tree-cone", "prop-tree-twin", "prop-striped-tent"
                    }
                }
            },
            new[]
            {
                L("prop-carousel", 30f, -34f), L("prop-giant-balloon", 170f, -34f),
                L("prop-coaster-hill", 420f, -40f), L("prop-lakeside-pavilion", 640f, -34f)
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
                new SceneryBand
                {
                    From = 2f, To = 8f, Per100Metres = 22f, Props = new[]
                    {
                        "prop-crate-stack", "prop-barrier-light", "prop-stool-set", "prop-vent-box", "prop-bench",
                        "prop-lantern-string", "prop-vending-wall", "prop-photo-booth", "prop-arcade-sign"
                    }
                },
                new SceneryBand
                {
                    From = 8f, To = 25f, Per100Metres = 24f, Props = new[]
                    {
                        "prop-neon-palm", "prop-food-stall", "prop-claw-kiosk", "prop-sign-tower", "prop-tree-round",
                        "prop-tree-cone", "prop-canal-jetty", "prop-canal-boat", "prop-vending-wall"
                    }
                },
                new SceneryBand
                {
                    From = 25f, To = 60f, Per100Metres = 18f, Props = new[]
                    {
                        "prop-neon-palm", "prop-tree-round", "prop-tree-cone", "prop-sign-tower"
                    }
                }
            },
            new[]
            {
                L("prop-arcade-hall", 30f, -34f), L("prop-lit-wheel", 170f, -34f), L("prop-drop-tower", 420f, -34f)
            });

        static ThemeProp P(string id, float radius, float height, bool floats = false) =>
            new ThemeProp { Id = id, Radius = radius, Height = height, Floats = floats };

        static Landmark L(string id, float s, float lateral) => new Landmark { PropId = id, S = s, Lateral = lateral };
    }
}
