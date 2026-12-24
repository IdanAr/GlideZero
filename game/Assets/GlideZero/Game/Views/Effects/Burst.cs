using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Views
{
    enum BurstKind { Boost, Pickup, Use, Shockwave, Block, Wobble, Spin, Crash, SmallTrick, BigTrick, Wall, Splash, Puddle, Ice, Lightning }

    /// <summary>
    /// One burst of cartoon shards with a ring round it: a landing, a crash, a shockwave, a
    /// splash. The shader does the moving, so a burst costs one draw and a few numbers.
    /// </summary>
    sealed class Burst
    {
        const int ShardCount = 18;
        const int RingSteps = 48;
        const float NightGlow = 1.6f;

        static readonly int AgeId = Shader.PropertyToID("_Age");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SecondColorId = Shader.PropertyToID("_SecondColor");
        static readonly int RingColorId = Shader.PropertyToID("_RingColor");
        static readonly int ShardsId = Shader.PropertyToID("_Shards");
        static readonly int ShardSizeId = Shader.PropertyToID("_ShardSize");
        static readonly int RiseId = Shader.PropertyToID("_Rise");
        static readonly int RingWidthId = Shader.PropertyToID("_RingWidth");
        static readonly int RingLiftId = Shader.PropertyToID("_RingLift");
        static readonly int SlimId = Shader.PropertyToID("_Slim");
        static readonly int InkFromId = Shader.PropertyToID("_InkFrom");
        const float StreetSlim = 0.14f;
        const float NoInk = 2f;

        /// <summary>The sizes after Reach are parts of it.</summary>
        sealed class Style
        {
            public float Reach;
            public float Seconds;
            public float Shards;
            public float ShardSize;
            public float Rise;
            public float RingWidth;
            public float RingLift;
            /// <summary>Stays with the rider, and otherwise where it happened.</summary>
            public bool Follows;
            public Color Color;
            public Color Second;
            public Color Ring;
        }

        static Style Of(string color, string second, string ring) => new Style
        {
            Color = ViewMaterials.Hex(color), Second = ViewMaterials.Hex(second), Ring = ViewMaterials.Hex(ring)
        };

        /// <summary>By BurstKind.</summary>
        static readonly Style[] Styles = MakeStyles();
        /// <summary>By BurstKind, for the street rules: thin sparks and dust, that never hide the rider.</summary>
        static readonly Style[] StreetStyles = MakeStreetStyles();

        static Style[] MakeStreetStyles()
        {
            var styles = MakeStyles();
            void Set(BurstKind kind, Style style, float reach, float seconds, float shards, float shardSize, float rise, float ringWidth)
            {
                style.Reach = reach;
                style.Seconds = seconds;
                style.Shards = shards;
                style.ShardSize = shardSize;
                style.Rise = rise;
                style.RingWidth = ringWidth;
                style.Follows = styles[(int)kind].Follows;
                styles[(int)kind] = style;
            }

            // Sizes are for a rider of scale 1; a street rider is twice that.
            Set(BurstKind.Boost, Of("#FF8A1C", "#FFE14A", "#FFB52E"), 1.5f, 0.35f, 1f, 0.15f, 0.3f, 0.12f);
            Set(BurstKind.Wobble, Of("#FFFFFF", "#FFE14A", "#FFFFFF"), 1.6f, 0.35f, 1f, 0.14f, 0.8f, 0f);
            Set(BurstKind.Crash, Of("#FF8A1C", "#FFFFFF", "#FFF3E0"), 3f, 0.5f, 1f, 0.08f, 0.6f, 0.08f);
            Set(BurstKind.SmallTrick, Of("#EDE6DA", "#FFFFFF", "#EDE6DA"), 1.7f, 0.4f, 0.8f, 0.12f, 0.3f, 0.1f);
            Set(BurstKind.BigTrick, Of("#FFFFFF", "#FFD21F", "#EDE6DA"), 3f, 0.5f, 1f, 0.08f, 0.4f, 0.1f);
            Set(BurstKind.Wall, Of("#FFF6C8", "#FFB52E", "#FFFFFF"), 1.5f, 0.3f, 1f, 0.16f, 0.6f, 0f);
            Set(BurstKind.Pickup, Of("#BFF0FF", "#FFFFFF", "#6FDCFF"), 1.6f, 0.4f, 1f, 0.12f, 0.9f, 0.06f);
            Set(BurstKind.Use, Of("#FFFFFF", "#BFF0FF", "#BFF0FF"), 1.5f, 0.35f, 0.7f, 0.12f, 0.5f, 0.06f);
            Set(BurstKind.Shockwave, Of("#FFB52E", "#FFFFFF", "#FF8A3C"), 0f, 0.45f, 1f, 0.04f, 0.1f, 0.12f);
            Set(BurstKind.Block, Of("#7FF0FF", "#FFFFFF", "#7FF0FF"), 2f, 0.4f, 1f, 0.1f, 0.7f, 0.06f);
            Set(BurstKind.Spin, Of("#C8FF4A", "#4A5A20", "#C8FF4A"), 1.8f, 0.45f, 1f, 0.12f, 0.5f, 0f);
            Set(BurstKind.Lightning, Of("#FFFFFF", "#7FD8FF", "#BFF0FF"), 2.2f, 0.45f, 1f, 0.1f, 1.2f, 0.06f);
            return styles;
        }

        static Style[] MakeStyles()
        {
            var styles = new Style[15];
            void Set(BurstKind kind, Style style, float reach, float seconds, float shards, float shardSize, float rise,
                float ringWidth, float ringLift, bool follows)
            {
                style.Reach = reach;
                style.Seconds = seconds;
                style.Shards = shards;
                style.ShardSize = shardSize;
                style.Rise = rise;
                style.RingWidth = ringWidth;
                style.RingLift = ringLift;
                style.Follows = follows;
                styles[(int)kind] = style;
            }

            Set(BurstKind.Boost, Of("#FF8A1C", "#FFE14A", "#FFB52E"), 2.6f, 0.4f, 0.6f, 0.2f, 0.3f, 0.3f, 0.05f, true);
            Set(BurstKind.Pickup, Of("#FFD93D", "#FF5FB8", "#B45CFF"), 2.4f, 0.5f, 1f, 0.18f, 0.9f, 0.2f, 0.05f, true);
            Set(BurstKind.Use, Of("#FFFFFF", "#8FE8FF", "#8FE8FF"), 2.4f, 0.4f, 0.5f, 0.16f, 0.6f, 0.25f, 0.05f, true);
            // Its reach is the race's own.
            Set(BurstKind.Shockwave, Of("#FF5FB8", "#FFF0A0", "#FF4FA8"), 0f, 0.55f,
                1f, 0.05f, 0.12f, 0.2f, 0.1f, true);
            Set(BurstKind.Block, Of("#7FF0FF", "#FFFFFF", "#7FF0FF"), 3f, 0.45f, 1f, 0.2f, 0.7f, 0.2f, 0.1f, true);
            Set(BurstKind.Wobble, Of("#FFE14A", "#FF7AC8", "#FFE14A"), 2.2f, 0.45f, 0.6f, 0.18f, 1f, 0.15f, 0.05f, true);
            Set(BurstKind.Spin, Of("#A24CFF", "#5BE36B", "#A24CFF"), 2.8f, 0.55f, 1f, 0.18f, 0.6f, 0.25f, 0.1f, true);
            Set(BurstKind.Crash, Of("#FF4A3D", "#FFD23D", "#FFF3E0"), 3.8f, 0.65f, 1f, 0.2f, 0.7f, 0.25f, 0.12f, false);
            Set(BurstKind.SmallTrick, Of("#FFFFFF", "#8FE8FF", "#FFFFFF"), 2.4f, 0.4f, 0.4f, 0.14f, 0.3f, 0.2f, 0.06f, false);
            Set(BurstKind.BigTrick, Of("#FFD21F", "#FF4FA8", "#FFE98A"), 6.5f, 0.75f, 1f, 0.15f, 0.45f, 0.22f, 0.08f, false);
            Set(BurstKind.Wall, Of("#FFF6C8", "#FFB52E", "#FFFFFF"), 1.8f, 0.3f, 0.7f, 0.2f, 0.6f, 0f, 0f, true);
            Set(BurstKind.Splash, Of("#E8FBFF", "#5CCBF5", "#FFFFFF"), 4.5f, 0.9f, 1f, 0.17f, 1f, 0.2f, 0.06f, false);
            // Sizes for a street rider, who is twice as big: only the street has them on the road.
            Set(BurstKind.Puddle, Of("#E8FBFF", "#5CCBF5", "#FFFFFF"), 2.6f, 0.6f, 1f, 0.12f, 1f, 0.12f, 0.05f, true);
            Set(BurstKind.Ice, Of("#FFFFFF", "#DDF6F2", "#FFFFFF"), 2f, 0.45f, 1f, 0.12f, 0.5f, 0f, 0f, true);
            Set(BurstKind.Lightning, Of("#FFFFFF", "#7FD8FF", "#BFF0FF"), 2f, 0.45f, 1f, 0.12f, 0.9f, 0.08f, 0.05f, true);
            return styles;
        }

        readonly Transform _root;
        readonly Material _material;
        readonly bool _night;
        readonly Style[] _styles;
        readonly float _waveReach;
        Style _style;
        RiderView _followed;
        float _age;

        public bool Live { get; private set; }
        public float Left => Live ? _style.Seconds - _age : 0f;

        public Burst(Transform parent, GeneratedAssets assets, Mesh mesh, bool night, bool street, float waveReach)
        {
            _waveReach = waveReach;
            _night = night;
            _styles = street ? StreetStyles : Styles;
            _material = assets.Own(ViewMaterials.Custom(ViewMaterials.BurstShader, "Burst"));
            if (street)
            {
                _material.SetFloat(SlimId, StreetSlim);
                _material.SetFloat(InkFromId, NoInk);
            }
            var go = new GameObject("Burst");
            _root = go.transform;
            _root.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
        }

        /// <summary>At its place on the road, which a burst that follows then moves along with the rider's.</summary>
        public void Play(BurstKind kind, RiderView rider, Vector3 at, Vector3 up)
        {
            _style = _styles[(int)kind];
            _followed = _style.Follows ? rider : null;
            _age = 0f;
            Live = true;
            _root.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, up));
            // A shockwave is as wide as it reaches, whoever sends it.
            _root.localScale = Vector3.one * (kind == BurstKind.Shockwave ? _waveReach : _style.Reach * rider.Scale);
            _material.SetColor(BaseColorId, Lit(_style.Color));
            _material.SetColor(SecondColorId, Lit(_style.Second));
            _material.SetColor(RingColorId, Lit(_style.Ring));
            _material.SetFloat(ShardsId, _style.Shards);
            _material.SetFloat(ShardSizeId, _style.ShardSize);
            _material.SetFloat(RiseId, _style.Rise);
            _material.SetFloat(RingWidthId, _style.RingWidth);
            _material.SetFloat(RingLiftId, _style.RingLift);
            _material.SetFloat(AgeId, 0f);
            _root.gameObject.SetActive(true);
        }

        public void Step(float deltaTime)
        {
            if (!Live) return;
            _age += deltaTime;
            if (_age >= _style.Seconds)
            {
                Live = false;
                _root.gameObject.SetActive(false);
                return;
            }
            if (_followed != null) 
                _root.position = _followed.transform.position - _followed.transform.up * _followed.RootHeight;
            _material.SetFloat(AgeId, _age / _style.Seconds);
        }

        Color Lit(Color color) => _night ? ViewMaterials.Brighten(color, NightGlow) : color;

        /// <summary>Shards all round and upwards, then the ring. The shader says what the numbers are.</summary>
        public static Mesh MakeMesh()
        {
            var points = new List<Vector3>();
            var corners = new List<Vector2>();
            var kinds = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i < ShardCount; i++)
            {
                // The golden angle spreads any number of them evenly.
                var turn = i * 2.39996f;
                var chance = (i * 0.618034f + 0.31f) % 1f;
                var direction = new Vector3(Mathf.Cos(turn), 0.35f + 0.65f * ((i * 0.381966f) % 1f), Mathf.Sin(turn));
                var first = points.Count;
                foreach (var corner in new[] { Vector2.right, Vector2.up, Vector2.left, Vector2.down })
                {
                    points.Add(direction);
                    corners.Add(corner);
                    kinds.Add(new Vector2(chance, 0f));
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            for (var i = 0; i <= RingSteps; i++)
            {
                var turn = i * 2f * Mathf.PI / RingSteps;
                var first = points.Count;
                for (var outside = 0; outside < 2; outside++)
                {
                    points.Add(new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)));
                    corners.Add(new Vector2(outside, 0f));
                    kinds.Add(new Vector2(0f, 1f));
                }
                if (i < RingSteps)
                    triangles.AddRange(new[] { first, first + 1, first + 2, first + 2, first + 1, first + 3 });
            }

            var mesh = new Mesh { name = "Burst" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, kinds);
            mesh.SetTriangles(triangles, 0);
            // The shader moves everything, never past the reach.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return mesh;
        }
    }
}
