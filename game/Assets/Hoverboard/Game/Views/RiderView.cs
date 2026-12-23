using Hoverboard.Game.Art;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// A rider placed between two simulation states: a RiderModel, or a capsule on a board while
    /// any of its art is missing. Its Pose child carries the turning of tricks, crashes and
    /// wobbles, so the root keeps the facing.
    /// </summary>
    public sealed class RiderView : MonoBehaviour
    {
        internal const float RideHeight = 0.5f;
        /// <summary>The top of the board over the road, which leaves the pads under it just clear.</summary>
        internal const float DeckHeight = 0.36f;
        /// <summary>From the root up to what a rider turns around in a flip.</summary>
        const float MiddleHeight = 0.4f;
        /// <summary>Riders carry a little of their own light at night, so they stand out from the road.</summary>
        internal const float ModelNightGlow = 0.45f;
        const float NightGlow = 2f;
        /// <summary>Only just past the bloom threshold, or a pack's trails hide the riders.</summary>
        const float TrailGlow = 1.2f;
        const float OutlinePixels = 2f;
        const float TrailSeconds = 0.6f;
        const float ExhaustSeconds = 0.35f;
        const float ExhaustWidth = 0.6f;
        /// <summary>How bright the boost exhaust is; above 1 it blooms at night.</summary>
        const float ExhaustGlowDay = 1.8f;
        const float ExhaustGlowNight = 2.5f;
        const float ExhaustAlpha = 0.85f;
        const float LightRange = 6f;
        const float LightIntensity = 2f;
        // A jump this far between frames is a respawn, not riding: the trail starts again.
        const float TrailBreakDistance = 5f;
        const float TumbleDegPerSecond = 540f;
        const float SpinOutDegPerSecond = 720f;
        const float WobbleRate = 40f;
        const float WobbleDeg = 12f;
        const float GrabTiltDeg = 30f;
        const float BigGrabTiltDeg = 45f;
        const float BlinkRate = 10f;

        /// <summary>Body and visor, by RiderEntry.Outfit mod 3.</summary>
        static readonly (string body, string visor)[] Outfits =
        {
            ("#FF7A1A", "#1C1C28"),
            ("#2E8BFF", "#FFFFFF"),
            ("#3DDC5A", "#2A1640"),
        };

        TrackDefinition _track;
        TrickCatalog _tricks;
        Transform _pose;
        RiderModel _model;
        Transform _strip;
        TrailRenderer _trail;
        TrailRenderer _exhaust;
        ShieldBubble _shield;
        BoostFlame _flame;
        bool _placed;

        public int Index { get; private set; }

        /// <summary>The track's forward where the rider was last drawn, for the camera.</summary>
        public Vector3 TrackForward { get; private set; } = Vector3.forward;

        public Color BodyColor { get; private set; }
        public Color BoardColor { get; private set; }

        internal Transform Pose => _pose;

        /// <summary>Null while the rider is a stand-in.</summary>
        internal RiderModel Model => _model;

        /// <summary>The glow under the board and the trail behind it, both only at night.</summary>
        internal Transform Strip => _strip;
        internal TrailRenderer Trail => _trail;

        /// <summary>The boost exhaust, emitting while the rider boosts.</summary>
        internal TrailRenderer Exhaust => _exhaust;

        /// <summary>The bubble shown while the rider's shield is up.</summary>
        internal GameObject Shield => _shield.Root;

        /// <summary>The flame at the tail, burning while the rider boosts.</summary>
        internal GameObject Flame => _flame.Root;

        /// <summary>The road or ramp right under the rider, however high the jump, and the way it runs.</summary>
        internal Vector3 RoadPoint { get; private set; }
        internal Quaternion RoadFacing { get; private set; } = Quaternion.identity;

        /// <summary>From the middle of the road out over the edge the rider is nearer.</summary>
        internal Vector3 RoadOutwards { get; private set; }

        /// <summary>Whether the trick last performed was a big one. Landing it clears that from the state.</summary>
        internal bool LastTrickWasBig { get; private set; }

        public static Color BoardColorOf(BoardDefinition board)
        {
            switch (board?.Id)
            {
                case "rocket": return ViewMaterials.Hex("#FF2E4D");
                case "carver": return ViewMaterials.Hex("#FFD21F");
                default: return ViewMaterials.Hex("#E8F1FF");
            }
        }

        /// <summary>Builds the shapes. Tricks defaults to TrickCatalog.Default.</summary>
        public void Init(TrackDefinition track, RiderEntry entry, int index, bool night, TrickCatalog tricks = null)
        {
            if (_pose != null) throw new System.InvalidOperationException("A rider view is initialised once.");
            _track = track;
            _tricks = tricks ?? TrickCatalog.Default;
            Index = index;
            name = $"Rider {index} ({entry.Name})";

            var assets = gameObject.AddComponent<GeneratedAssets>();
            var wearing = ((entry.Outfit % Outfits.Length) + Outfits.Length) % Outfits.Length;
            var outfit = Outfits[wearing];
            BodyColor = ViewMaterials.Hex(outfit.body);
            BoardColor = BoardColorOf(entry.Board);

            _pose = new GameObject("Pose").transform;
            _pose.SetParent(transform, false);

            // An outfit not made yet mustn't show as another one, or its colour would be wrong.
            var art = ArtLibrary.Load();
            if (art != null && wearing < art.Outfits.Count)
                _model = RiderModel.Create(_pose, art, wearing, entry.Board?.Id);
            Transform board;
            if (_model != null)
            {
                _model.transform.localPosition = new Vector3(0f, DeckHeight - RideHeight, 0f);
                if (night) _model.Glow(ModelNightGlow, assets);
                board = _model.Board;
            }
            else board = StandIn(assets, outfit.visor);

            // On the root, not the pose, so the bubble stays still through tricks and crashes.
            _shield = new ShieldBubble(transform, assets, night);
            _flame = new BoostFlame(transform, assets, night);

            AddExhaust(assets, night);
            if (night) AddNightExtras(assets, board);
        }

        /// <summary>Returns the board.</summary>
        Transform StandIn(GeneratedAssets assets, string visorColor)
        {
            var body = Shape(PrimitiveType.Capsule, "Body", _pose, new Vector3(0f, 0.45f, 0f),
                new Vector3(0.6f, 0.6f, 0.6f));
            Outline(body, assets, "Body", BodyColor);

            var visor = Shape(PrimitiveType.Cube, "Visor", _pose, new Vector3(0f, 0.8f, 0.24f),
                new Vector3(0.4f, 0.14f, 0.16f));
            Outline(visor, assets, "Visor", ViewMaterials.Hex(visorColor));

            var board = Shape(PrimitiveType.Cube, "Board", _pose, new Vector3(0f, -0.38f, 0f),
                new Vector3(0.7f, 0.12f, 1.8f));
            Outline(board, assets, "Board", BoardColor);
            return board.transform;
        }

        void AddExhaust(GeneratedAssets assets, bool night)
        {
            // Off the tail of the board, on the root so tricks don't fling it about.
            var exhaustObject = new GameObject("Exhaust");
            exhaustObject.transform.SetParent(transform, false);
            exhaustObject.transform.localPosition = new Vector3(0f, -0.3f, -0.95f);
            _exhaust = exhaustObject.AddComponent<TrailRenderer>();
            _exhaust.time = ExhaustSeconds;
            _exhaust.startWidth = ExhaustWidth;
            _exhaust.endWidth = 0.05f;
            _exhaust.minVertexDistance = 0.2f;
            _exhaust.shadowCastingMode = ShadowCastingMode.Off;
            _exhaust.receiveShadows = false;
            _exhaust.emitting = false;
            var hot = ViewMaterials.Brighten(Color.Lerp(BodyColor, Color.white, 0.25f),
                night ? ExhaustGlowNight : ExhaustGlowDay);
            hot.a = ExhaustAlpha;
            _exhaust.sharedMaterial = assets.Own(ViewMaterials.Translucent("Exhaust", hot));
        }

        void AddNightExtras(GeneratedAssets assets, Transform board)
        {
            // Under the board, so it reads as the board glowing. The stand-in is a scaled cube.
            var strip = _model != null
                ? Shape(PrimitiveType.Cube, "Strip", board, new Vector3(0f, -0.13f, 0f), new Vector3(0.16f, 0.05f, 1.1f))
                : Shape(PrimitiveType.Cube, "Strip", board, new Vector3(0f, -0.6f, 0f), new Vector3(0.85f, 0.4f, 0.92f));
            _strip = strip.transform;
            Paint(strip, assets.Own(ViewMaterials.Lit("Strip", BodyColor, NightGlow)));

            // On the root, not the pose, so a spin doesn't whip the trail around.
            var trailObject = new GameObject("Trail");
            trailObject.transform.SetParent(transform, false);
            trailObject.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            _trail = trailObject.AddComponent<TrailRenderer>();
            _trail.time = TrailSeconds;
            _trail.startWidth = 0.45f;
            _trail.endWidth = 0f;
            _trail.minVertexDistance = 0.25f;
            _trail.shadowCastingMode = ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            _trail.sharedMaterial = assets.Own(ViewMaterials.Unlit("Trail",
                ViewMaterials.Brighten(BodyColor, TrailGlow / BodyColor.linear.maxColorComponent)));

            var lightObject = new GameObject("Light");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = LightRange;
            light.intensity = LightIntensity;
            light.color = Color.Lerp(BoardColor, Color.white, 0.5f);
            light.shadows = LightShadows.None;
        }

        /// <summary>
        /// Draws the rider alpha of the way from prev to cur. Across the start line or onto
        /// another path the two can't be blended, so it draws cur. DeltaTime moves the animation on.
        /// </summary>
        public void Render(in RiderState prev, in RiderState cur, float alpha, float deltaTime = 0f)
        {
            var blend = prev.PathId == cur.PathId && Mathf.Abs(cur.S - prev.S) <= _track.LapLength / 2f;
            var t = blend ? Mathf.Clamp01(alpha) : 1f;

            var s = Mathf.Lerp(prev.S, cur.S, t);
            var lateral = Mathf.Lerp(prev.Lateral, cur.Lateral, t);
            var height = Mathf.Lerp(prev.Height, cur.Height, t);
            var heading = Mathf.Lerp(prev.Heading, cur.Heading, t);

            var frame = _track.SampleRider(cur.PathId, s);
            var forward = SimToUnity.ToUnity(frame.Forward);
            var right = SimToUnity.ToUnity(frame.Right);
            var up = SimToUnity.ToUnity(frame.Up);
            TrackForward = forward;

            var position = SimToUnity.ToUnity(frame.Position) + right * lateral + up * (height + RideHeight);
            // The board's own heading against the road. Rolling backwards it still points the
            // way it did, so it doesn't snap round as the speed crosses zero.
            var facing = forward * Mathf.Cos(heading) + right * Mathf.Sin(heading);

            var jumped = !_placed || Vector3.Distance(transform.position, position) > TrailBreakDistance;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing, up));
            if (jumped && _trail != null) _trail.Clear();
            // A board being set back down after a fall leaves no exhaust behind it.
            var respawning = cur.RespawnTimer > 0f;
            if (jumped || respawning) _exhaust.Clear();
            _exhaust.emitting = cur.BoostActiveTimer > 0f && !respawning;
            _placed = true;

            RoadPoint = SimToUnity.ToUnity(frame.Position) + right * lateral + up * _track.GroundHeight(cur.PathId, s);
            RoadOutwards = right * (lateral < 0f ? -1f : 1f);
            RoadFacing = Quaternion.LookRotation(forward + up * RampSlope(cur.PathId, s), up);
            if (cur.Trick.Performing) LastTrickWasBig = cur.Trick.IsBig;

            var turn = PoseRotation(in prev, in cur, t, out var tumbling);
            _pose.localRotation = turn;
            var middle = new Vector3(0f, MiddleHeight, 0f);
            _pose.localPosition = tumbling ? middle - turn * middle : Vector3.zero;
            if (_model != null)
            {
                var move = RiderPoseMath.Pick(in prev, in cur, t, _tricks, _track);
                _model.Show(in move, deltaTime);
            }
            var visible = cur.RespawnTimer <= 0f || ((int)(cur.RespawnTimer * BlinkRate) & 1) == 0;
            if (_pose.gameObject.activeSelf != visible) _pose.gameObject.SetActive(visible);
            _shield.Show(cur.ShieldUp, deltaTime);
            _flame.Show(_exhaust.emitting, deltaTime);
        }

        /// <summary>Metres up per metre. Past the lip the road is flat again, not a cliff.</summary>
        float RampSlope(int pathId, float s)
        {
            const float step = 0.5f;
            return s < step ? 0f : Mathf.Max(0f, _track.GroundHeight(pathId, s) - _track.GroundHeight(pathId, s - step)) / step;
        }

        /// <summary>Tumbling turns go around the middle of the body, and others around the feet.</summary>
        Quaternion PoseRotation(in RiderState prev, in RiderState cur, float t, out bool tumbling)
        {
            tumbling = cur.CrashTimer > 0f;
            if (tumbling)
                return Quaternion.AngleAxis(cur.CrashTimer * TumbleDegPerSecond, Vector3.right)
                    * Quaternion.AngleAxis(cur.CrashTimer * TumbleDegPerSecond / 2f, Vector3.up);

            if (cur.SpinTimer > 0f)
                return Quaternion.AngleAxis(cur.SpinTimer * SpinOutDegPerSecond, Vector3.up);

            if (RiderPoseMath.IsPerforming(in cur, _tricks))
            {
                var trick = cur.Trick;
                var progress = RiderPoseMath.TrickProgress(in prev, in cur, t);
                var turns = trick.IsBig ? 2f : 1f;

                switch (_tricks[trick.TrickIndex].Kind)
                {
                    case TrickKind.Spin:
                        return Quaternion.AngleAxis(360f * turns * progress, Vector3.up);
                    case TrickKind.Flip:
                        tumbling = true;
                        return Quaternion.AngleAxis(-360f * turns * progress, Vector3.right);
                    default:
                        var tilt = Mathf.Sin(Mathf.PI * progress) * (trick.IsBig ? BigGrabTiltDeg : GrabTiltDeg);
                        return Quaternion.AngleAxis(tilt, Vector3.forward) * Quaternion.AngleAxis(-tilt / 2f, Vector3.right);
                }
            }

            if (cur.WobbleTimer > 0f)
                return Quaternion.AngleAxis(Mathf.Sin(cur.WobbleTimer * WobbleRate) * WobbleDeg, Vector3.forward);

            return Quaternion.identity;
        }

        static GameObject Shape(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            // Stand-ins don't collide: the simulation does all of that.
            ViewMaterials.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            return go;
        }

        static void Outline(GameObject go, GeneratedAssets assets, string name, Color color)
        {
            var filter = go.GetComponent<MeshFilter>();
            filter.sharedMesh = assets.Own(OutlineMesh.Smooth(filter.sharedMesh));
            Paint(go, assets.Own(ViewMaterials.Toon(name, color, outlinePixels: OutlinePixels)));
        }

        static void Paint(GameObject go, Material material)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
        }
    }
}
