using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// A stand-in rider: a capsule on a board, placed between two simulation states. Its
    /// Pose child carries the tricks, crashes and wobbles, so the root keeps the facing.
    /// </summary>
    public sealed class RiderView : MonoBehaviour
    {
        const float RideHeight = 0.5f;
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
        const float ShieldDiameter = 2.4f;
        const float ShieldCentreHeight = 0.25f;
        static readonly Color ShieldColor = new Color(0.5f, 0.92f, 1f, 0.28f);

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
        TrailRenderer _trail;
        TrailRenderer _exhaust;
        GameObject _shield;
        bool _placed;

        public int Index { get; private set; }

        /// <summary>The track's forward where the rider was last drawn, for the camera.</summary>
        public Vector3 TrackForward { get; private set; } = Vector3.forward;

        public Color BodyColor { get; private set; }
        public Color BoardColor { get; private set; }

        internal Transform Pose => _pose;

        /// <summary>The boost exhaust, emitting while the rider boosts.</summary>
        internal TrailRenderer Exhaust => _exhaust;

        /// <summary>The bubble shown while the rider's shield is up.</summary>
        internal GameObject Shield => _shield;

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
            var outfit = Outfits[((entry.Outfit % Outfits.Length) + Outfits.Length) % Outfits.Length];
            BodyColor = ViewMaterials.Hex(outfit.body);
            BoardColor = BoardColorOf(entry.Board);

            _pose = new GameObject("Pose").transform;
            _pose.SetParent(transform, false);

            var body = Shape(PrimitiveType.Capsule, "Body", _pose, new Vector3(0f, 0.45f, 0f),
                new Vector3(0.6f, 0.6f, 0.6f));
            Outline(body, assets, "Body", BodyColor);

            var visor = Shape(PrimitiveType.Cube, "Visor", _pose, new Vector3(0f, 0.8f, 0.24f),
                new Vector3(0.4f, 0.14f, 0.16f));
            Outline(visor, assets, "Visor", ViewMaterials.Hex(outfit.visor));

            var board = Shape(PrimitiveType.Cube, "Board", _pose, new Vector3(0f, -0.38f, 0f),
                new Vector3(0.7f, 0.12f, 1.8f));
            Outline(board, assets, "Board", BoardColor);

            // On the root, not the pose, so the bubble stays still through tricks and crashes.
            _shield = Shape(PrimitiveType.Sphere, "Shield", transform, new Vector3(0f, ShieldCentreHeight, 0f),
                Vector3.one * ShieldDiameter);
            var shieldRenderer = _shield.GetComponent<MeshRenderer>();
            shieldRenderer.sharedMaterial = assets.Own(ViewMaterials.Translucent("Shield", ShieldColor));
            shieldRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shieldRenderer.receiveShadows = false;
            _shield.SetActive(false);

            AddExhaust(assets, night);
            if (night) AddNightExtras(assets, board.transform);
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
            var hot = ViewMaterials.Brighten(Color.Lerp(BoardColor, Color.white, 0.4f),
                night ? ExhaustGlowNight : ExhaustGlowDay);
            hot.a = ExhaustAlpha;
            _exhaust.sharedMaterial = assets.Own(ViewMaterials.Translucent("Exhaust", hot));
        }

        void AddNightExtras(GeneratedAssets assets, Transform board)
        {
            // Under the board, so it reads as the board glowing. Scaled in the board's space.
            var strip = Shape(PrimitiveType.Cube, "Strip", board, new Vector3(0f, -0.6f, 0f),
                new Vector3(0.85f, 0.4f, 0.92f));
            Paint(strip, assets.Own(ViewMaterials.Lit("Strip", BoardColor, NightGlow)));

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
            _trail.sharedMaterial = assets.Own(ViewMaterials.Unlit("Trail", ViewMaterials.Brighten(BoardColor, TrailGlow)));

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
        /// another path the two can't be blended, so it draws cur.
        /// </summary>
        public void Render(in RiderState prev, in RiderState cur, float alpha)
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

            _pose.localRotation = PoseRotation(in prev, in cur, t);
            var visible = cur.RespawnTimer <= 0f || ((int)(cur.RespawnTimer * BlinkRate) & 1) == 0;
            if (_pose.gameObject.activeSelf != visible) _pose.gameObject.SetActive(visible);
            if (_shield.activeSelf != cur.ShieldUp) _shield.SetActive(cur.ShieldUp);
        }

        Quaternion PoseRotation(in RiderState prev, in RiderState cur, float t)
        {
            if (cur.CrashTimer > 0f)
                return Quaternion.AngleAxis(cur.CrashTimer * TumbleDegPerSecond, Vector3.right)
                    * Quaternion.AngleAxis(cur.CrashTimer * TumbleDegPerSecond / 2f, Vector3.up);

            if (cur.SpinTimer > 0f)
                return Quaternion.AngleAxis(cur.SpinTimer * SpinOutDegPerSecond, Vector3.up);

            var trick = cur.Trick;
            if (trick.Performing && trick.Slot >= 0 && trick.Duration > 0f
                && trick.TrickIndex >= 0 && trick.TrickIndex < _tricks.All.Count)
            {
                var elapsed = trick.Elapsed;
                if (prev.Trick.Performing && prev.Trick.TrickIndex == trick.TrickIndex)
                    elapsed = Mathf.Lerp(prev.Trick.Elapsed, trick.Elapsed, t);
                var progress = Mathf.Clamp01(elapsed / trick.Duration);
                var turns = trick.IsBig ? 2f : 1f;

                switch (_tricks[trick.TrickIndex].Kind)
                {
                    case TrickKind.Spin:
                        return Quaternion.AngleAxis(360f * turns * progress, Vector3.up);
                    case TrickKind.Flip:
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
