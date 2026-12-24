using GlideZero.Game.Art;
using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// A RiderModel placed between two simulation states. Its Pose child carries the turning of
    /// tricks, crashes and wobbles, so the root keeps the facing.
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
        const float ShoveSeconds = 0.35f;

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
        float _scale = 1f;
        int _stumbleSide;
        int _shoveSide;
        float _shoveLeft;

        public int Index { get; private set; }

        /// <summary>The track's forward where the rider was last drawn, for the camera.</summary>
        public Vector3 TrackForward { get; private set; } = Vector3.forward;

        public Color BodyColor { get; private set; }
        /// <summary>What the board lights up in, and the ground under it at night.</summary>
        public Color GlowColor { get; private set; }

        internal Transform Pose => _pose;

        internal RiderModel Model => _model;

        /// <summary>What the body was last drawn doing.</summary>
        internal RiderPose Showing { get; private set; }

        /// <summary>How many times its made size the rider is drawn at.</summary>
        internal float Scale => _scale;

        /// <summary>From the road up to the root, which grows with the rider.</summary>
        internal float RootHeight => RideHeight * _scale;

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

        /// <summary>Where on the track it was last drawn.</summary>
        internal int PathId { get; private set; }
        internal float S { get; private set; }
        internal float Lateral { get; private set; }
        internal float Progress { get; private set; }

        /// <summary>Seconds until the rider's shockwave goes off, or 0 when none is coming.</summary>
        internal float ShockwaveLeft { get; private set; }

        /// <summary>From the middle of the road out over the edge the rider is nearer.</summary>
        internal Vector3 RoadOutwards { get; private set; }

        /// <summary>Whether the trick last performed was a big one. Landing it clears that from the state.</summary>
        internal bool LastTrickWasBig { get; private set; }

        /// <summary>Tricks defaults to TrickCatalog.Default.</summary>
        public void Init(TrackDefinition track, RiderEntry entry, int index, bool night, TrickCatalog tricks = null)
        {
            if (_pose != null) throw new System.InvalidOperationException("A rider view is initialised once.");
            _track = track;
            _scale = track.RiderScale;
            transform.localScale = Vector3.one * _scale;
            _tricks = tricks ?? TrickCatalog.Default;
            Index = index;
            name = $"Rider {index} ({entry.Name})";

            var assets = gameObject.AddComponent<GeneratedAssets>();
            var art = ArtLibrary.Load();
            var outfit = art.Outfit(entry.Outfit, track.Rules);
            BodyColor = entry.Colours < outfit.Colours.Length ? outfit.Colours[entry.Colours].MainColor : outfit.MainColor;
            GlowColor = RiderModel.GlowOf(BodyColor);

            _pose = new GameObject("Pose").transform;
            _pose.SetParent(transform, false);

            _model = RiderModel.Create(_pose, art, entry.Outfit, entry.Board?.Id, track.Rules, entry.Colours, assets);
            _model.transform.localPosition = new Vector3(0f, DeckHeight - RideHeight, 0f);
            if (night) _model.Glow(ModelNightGlow, assets);

            // On the root, not the pose, so the bubble stays still through tricks and crashes.
            _shield = new ShieldBubble(transform, assets, night, track.Rules == RidingRules.Street);
            _flame = new BoostFlame(transform, assets, night);

            AddExhaust(assets, night);
            if (night) AddNightExtras(assets);
        }

        void AddExhaust(GeneratedAssets assets, bool night)
        {
            // Off the tail of the board, on the root so tricks don't fling it about.
            var exhaustObject = new GameObject("Exhaust");
            exhaustObject.transform.SetParent(transform, false);
            exhaustObject.transform.localPosition = new Vector3(0f, -0.3f, -0.95f);
            _exhaust = exhaustObject.AddComponent<TrailRenderer>();
            _exhaust.time = ExhaustSeconds;
            // A trail is as wide as it says, whatever the size of what draws it.
            _exhaust.startWidth = ExhaustWidth * _scale;
            _exhaust.endWidth = 0.05f * _scale;
            _exhaust.minVertexDistance = 0.2f;
            _exhaust.shadowCastingMode = ShadowCastingMode.Off;
            _exhaust.receiveShadows = false;
            _exhaust.emitting = false;
            var hot = ViewMaterials.Brighten(Color.Lerp(BodyColor, Color.white, 0.25f),
                night ? ExhaustGlowNight : ExhaustGlowDay);
            hot.a = ExhaustAlpha;
            _exhaust.sharedMaterial = assets.Own(ViewMaterials.Translucent("Exhaust", hot));
        }

        void AddNightExtras(GeneratedAssets assets)
        {
            // Under the board, so it reads as the board glowing.
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "Strip";
            // The simulation does all of the colliding.
            ViewMaterials.Destroy(strip.GetComponent<Collider>());
            _strip = strip.transform;
            _strip.SetParent(_model.Board, false);
            _strip.localPosition = new Vector3(0f, -0.1f, 0f);
            _strip.localScale = new Vector3(0.16f, 0.05f, 1.1f);
            strip.GetComponent<MeshRenderer>().sharedMaterial =
                assets.Own(ViewMaterials.Lit("Strip", GlowColor, NightGlow));

            // On the root, not the pose, so a spin doesn't whip the trail around.
            var trailObject = new GameObject("Trail");
            trailObject.transform.SetParent(transform, false);
            trailObject.transform.localPosition = new Vector3(0f, -0.4f, 0f);
            _trail = trailObject.AddComponent<TrailRenderer>();
            _trail.time = TrailSeconds;
            _trail.startWidth = 0.45f * _scale;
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
            light.range = LightRange * _scale;
            light.intensity = LightIntensity;
            light.color = Color.Lerp(GlowColor, Color.white, 0.5f);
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
            var heading = Mathf.Lerp(prev.NoseHeading, cur.NoseHeading, t);

            var frame = _track.SampleRider(cur.PathId, s);
            var forward = SimToUnity.ToUnity(frame.Forward);
            var right = SimToUnity.ToUnity(frame.Right);
            var up = SimToUnity.ToUnity(frame.Up);
            TrackForward = forward;

            var position = SimToUnity.ToUnity(frame.Position) + right * lateral + up * (height + RootHeight);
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

            PathId = cur.PathId;
            S = s;
            Lateral = lateral;
            Progress = Mathf.Lerp(prev.Progress, cur.Progress, t);
            ShockwaveLeft = cur.ShockwaveTimer;
            RoadPoint = SimToUnity.ToUnity(frame.Position) + right * lateral + up * _track.GroundHeight(cur.PathId, s);
            RoadOutwards = right * (lateral < 0f ? -1f : 1f);
            RoadFacing = Quaternion.LookRotation(forward + up * RampSlope(cur.PathId, s), up);
            if (cur.Trick.Performing) LastTrickWasBig = cur.Trick.IsBig;

            var turn = PoseRotation(in prev, in cur, t, out var tumbling);
            _pose.localRotation = turn;
            var middle = new Vector3(0f, MiddleHeight, 0f);
            _pose.localPosition = tumbling ? middle - turn * middle : Vector3.zero;
            if (cur.StumbleTimer <= 0f) _stumbleSide = 0;
            else if (_stumbleSide == 0) _stumbleSide = StumbleSide(in cur);
            var shove = _shoveLeft > 0f ? new RiderShove(_shoveSide, 1f - _shoveLeft / ShoveSeconds) : default;
            _shoveLeft -= deltaTime;
            Showing = RiderPoseMath.Pick(in prev, in cur, t, _tricks, _track, _stumbleSide, shove);
            _model.Show(Showing, deltaTime);
            var visible = cur.RespawnTimer <= 0f || ((int)(cur.RespawnTimer * BlinkRate) & 1) == 0;
            if (_pose.gameObject.activeSelf != visible) _pose.gameObject.SetActive(visible);
            _shield.Show(cur.ShieldUp, deltaTime);
            _flame.Show(_exhaust.emitting, deltaTime);
        }

        /// <summary>Over to the side the rider was shoved to, or else towards the wall that was hit.</summary>
        static int StumbleSide(in RiderState r) =>
            (r.ShovedTimer > 0f && r.LateralVelocity != 0f ? r.LateralVelocity : r.Lateral) < 0f ? -1 : 1;

        /// <summary>Throws the arms at another rider, for a moment.</summary>
        internal void ShoveAt(RiderView other)
        {
            _shoveSide = Vector3.Dot(other.RoadPoint - RoadPoint, RoadFacing * Vector3.right) < 0f ? -1 : 1;
            _shoveLeft = ShoveSeconds;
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
            // The street riders' fall is a clip that has the whole of it.
            if (cur.CrashTimer > 0f && _track.Rules == RidingRules.Street)
            {
                tumbling = false;
                return Quaternion.identity;
            }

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
    }
}
