using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// What happens in a race, made visible: a burst for every event, a puddle for each slick,
    /// and a ring under the player's own rider. All of it is made in Init and used again.
    /// </summary>
    public sealed class RaceEffects : MonoBehaviour
    {
        const float PulseSeconds = 0.25f;
        const float BoostPulse = 0.3f;
        const float ItemPulse = 0.15f;
        const float HitPulse = 0.35f;
        const int BurstsPerRider = 3;
        const float SplashOut = 2f;
        /// <summary>More than a race has shown at once. Any past them are made when needed.</summary>
        const int Puddles = 12;

        readonly List<SlickPuddle> _puddles = new List<SlickPuddle>();
        TrackDefinition _track;
        RiderView[] _views;
        Burst[] _bursts;
        DriftSparks[] _sparks;
        float[] _pulseLeft;
        float[] _pulseSize;
        SlickPuddle.Look _slickLook;
        OwnRiderRing _ring;
        float _waterLevel;

        /// <summary>Puddles showing now, one per live hazard.</summary>
        public int VisibleHazardMarkers { get; private set; }

        /// <summary>Null when nobody plays, as in a smoke run.</summary>
        internal Transform OwnRing => _ring?.Root;

        internal int LiveBursts
        {
            get
            {
                var live = 0;
                foreach (var burst in _bursts) if (burst.Live) live++;
                return live;
            }
        }

        /// <summary>LocalRider is the player's own rider, or -1.</summary>
        public void Init(TrackDefinition track, IReadOnlyList<RiderView> views, bool night, int localRider = -1)
        {
            _track = track;
            _views = new RiderView[views.Count];
            for (var i = 0; i < _views.Length; i++) _views[i] = views[i];
            _pulseLeft = new float[_views.Length];
            _pulseSize = new float[_views.Length];
            _waterLevel = GroundBuilder.WaterLevel(track);

            var assets = gameObject.AddComponent<GeneratedAssets>();
            var mesh = assets.Own(Burst.MakeMesh());
            _bursts = new Burst[_views.Length * BurstsPerRider];
            for (var i = 0; i < _bursts.Length; i++) _bursts[i] = new Burst(transform, assets, mesh, night, track.Rules == RidingRules.Street);
            _sparks = new DriftSparks[_views.Length];
            for (var i = 0; i < _sparks.Length; i++) _sparks[i] = new DriftSparks(transform, assets, _views[i], night);
            _slickLook = new SlickPuddle.Look(assets, night);
            for (var i = 0; i < Puddles; i++) _puddles.Add(new SlickPuddle(transform, _slickLook, i));
            if (localRider >= 0) _ring = new OwnRiderRing(transform, assets, _views[localRider], night);
        }

        /// <summary>What an event looks like, or null for one that shows nothing.</summary>
        internal static BurstKind? BurstFor(SimEventType type)
        {
            switch (type)
            {
                case SimEventType.BoostStarted: return BurstKind.Boost;
                case SimEventType.ItemPicked: return BurstKind.Pickup;
                case SimEventType.ItemUsed: return BurstKind.Use;
                case SimEventType.ShieldBlocked: return BurstKind.Block;
                case SimEventType.Wobbled: return BurstKind.Wobble;
                case SimEventType.SpunOut: return BurstKind.Spin;
                case SimEventType.Crashed: return BurstKind.Crash;
                case SimEventType.TrickLanded: return BurstKind.SmallTrick;
                case SimEventType.WallHit: return BurstKind.Wall;
                case SimEventType.ObstacleHit: return BurstKind.Wall;
                case SimEventType.Stumbled: return BurstKind.Wobble;
                case SimEventType.Fell: return BurstKind.Crash;
                case SimEventType.FellOff: return BurstKind.Splash;
                case SimEventType.HitWater: return BurstKind.Puddle;
                case SimEventType.SlidOnIce: return BurstKind.Ice;
                default: return null;
            }
        }

        internal RiderView ViewAt(int rider) => _views[rider];
        internal DriftSparks Sparks(int rider) => _sparks[rider];

        /// <summary>Reacts to one tick's events. It reads them now and keeps nothing of the list.</summary>
        public void OnEvents(IReadOnlyList<SimEvent> events)
        {
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Rider < 0 || e.Rider >= _views.Length) continue;
                switch (e.Type)
                {
                    case SimEventType.Shoved:
                        if (e.Other >= 0 && e.Other < _views.Length) _views[e.Other].ShoveAt(_views[e.Rider]);
                        break;
                    case SimEventType.DriftStarted:
                    case SimEventType.DriftEnded:
                        _sparks[e.Rider].SetLevel(0);
                        break;
                    case SimEventType.DriftCharged:
                        _sparks[e.Rider].SetLevel(e.Value);
                        break;
                    case SimEventType.BoostStarted:
                        Pulse(e.Rider, BoostPulse);
                        break;
                    case SimEventType.ItemPicked:
                    case SimEventType.ItemUsed:
                        Pulse(e.Rider, ItemPulse);
                        break;
                    case SimEventType.Wobbled:
                    case SimEventType.SpunOut:
                    case SimEventType.ShieldBlocked:
                    case SimEventType.Crashed:
                        Pulse(e.Rider, HitPulse);
                        break;
                }

                var kind = BurstFor(e.Type);
                if (kind.HasValue) Play(kind.Value, in e);
            }
        }

        void Play(BurstKind kind, in SimEvent e)
        {
            // The view is still where it was last drawn, so a fall is where the rider left the road.
            var view = _views[e.Rider];
            var at = view.RoadPoint;
            var up = view.RoadFacing * Vector3.up;
            if (kind == BurstKind.SmallTrick && view.LastTrickWasBig) kind = BurstKind.BigTrick;
            if (kind == BurstKind.Use && e.Value == (int)ItemType.Shockwave) kind = BurstKind.Shockwave;
            if (kind == BurstKind.Splash)
            {
                // Out from under the planks.
                at += view.RoadOutwards * SplashOut;
                at.y = Mathf.Min(at.y, _waterLevel);
                up = Vector3.up;
            }

            // A free one of the rider's, or else the one nearest its end.
            var first = e.Rider * BurstsPerRider;
            var burst = _bursts[first];
            for (var i = first + 1; i < first + BurstsPerRider; i++)
                if (_bursts[i].Left < burst.Left) burst = _bursts[i];
            burst.Play(kind, view, at + up * 0.05f, up);
        }

        /// <summary>Call after the riders have been drawn for the frame.</summary>
        public void Render(ItemSystem items, float deltaTime)
        {
            for (var i = 0; i < _views.Length; i++)
            {
                if (_pulseLeft[i] > 0f) _pulseLeft[i] = Mathf.Max(0f, _pulseLeft[i] - deltaTime);
                var scale = 1f + _pulseSize[i] * (_pulseLeft[i] / PulseSeconds);
                var pose = _views[i].Pose;
                if (pose != null) pose.localScale = new Vector3(scale, scale, scale);
            }
            for (var i = 0; i < _bursts.Length; i++) _bursts[i].Step(deltaTime);
            for (var i = 0; i < _sparks.Length; i++) _sparks[i].Step(deltaTime);
            _ring?.Follow();

            var hazards = items.Hazards;
            while (_puddles.Count < hazards.Count) _puddles.Add(new SlickPuddle(transform, _slickLook, _puddles.Count));
            for (var i = 0; i < _puddles.Count; i++)
            {
                if (i >= hazards.Count)
                {
                    _puddles[i].Hide();
                    continue;
                }
                var hazard = hazards[i];
                var frame = _track.SampleRider(hazard.PathId, hazard.S);
                var up = SimToUnity.ToUnity(frame.Up);
                _puddles[i].Show(
                    SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * hazard.Lateral
                    + up * _track.GroundHeight(hazard.PathId, hazard.S),
                    Quaternion.LookRotation(SimToUnity.ToUnity(frame.Forward), up), hazard.Age);
            }
            VisibleHazardMarkers = hazards.Count;
        }

        void Pulse(int rider, float size)
        {
            // A bigger pulse still under way isn't cut short by a smaller one.
            if (_pulseLeft[rider] > 0f && _pulseSize[rider] > size) return;
            _pulseLeft[rider] = PulseSeconds;
            _pulseSize[rider] = size;
        }
    }
}
