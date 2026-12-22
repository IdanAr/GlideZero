using System.Collections.Generic;
using Hoverboard.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Stand-in feedback for what happens in a race: a rider swells briefly on a boost, an
    /// item or a hit, and each slick on the track has a marker. No sound in 1a.
    /// </summary>
    public sealed class RaceEffects : MonoBehaviour
    {
        const float PulseSeconds = 0.25f;
        const float BoostPulse = 0.3f;
        const float ItemPulse = 0.15f;
        const float HitPulse = 0.35f;
        const float MarkerLift = 0.05f;
        const float MarkerDiameter = 3f;
        const float MarkerThickness = 0.03f;
        const float NightMarkerGlow = 1.5f;

        readonly List<Transform> _markers = new List<Transform>();
        TrackDefinition _track;
        RiderView[] _views;
        float[] _pulseLeft;
        float[] _pulseSize;
        GeneratedAssets _assets;
        Material _markerMaterial;

        /// <summary>Markers showing now, one per live hazard.</summary>
        public int VisibleHazardMarkers { get; private set; }

        public void Init(TrackDefinition track, IReadOnlyList<RiderView> views, bool night)
        {
            _track = track;
            _views = new RiderView[views.Count];
            for (var i = 0; i < _views.Length; i++) _views[i] = views[i];
            _pulseLeft = new float[_views.Length];
            _pulseSize = new float[_views.Length];
            _assets = gameObject.AddComponent<GeneratedAssets>();
            var slick = ViewMaterials.Hex(night ? "#B026FF" : "#3A2352");
            _markerMaterial = _assets.Own(ViewMaterials.Lit("Slick", slick, night ? NightMarkerGlow : 0f));
        }

        /// <summary>Reacts to one tick's events. It reads them now and keeps nothing of the list.</summary>
        public void OnEvents(IReadOnlyList<SimEvent> events)
        {
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                switch (e.Type)
                {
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
            }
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

            var hazards = items.Hazards;
            while (_markers.Count < hazards.Count) _markers.Add(NewMarker());
            for (var i = 0; i < _markers.Count; i++)
            {
                var marker = _markers[i];
                var live = i < hazards.Count;
                if (marker.gameObject.activeSelf != live) marker.gameObject.SetActive(live);
                if (!live) continue;

                var hazard = hazards[i];
                var frame = _track.SampleRider(hazard.PathId, hazard.S);
                var up = SimToUnity.ToUnity(frame.Up);
                marker.SetPositionAndRotation(
                    SimToUnity.ToUnity(frame.Position) + SimToUnity.ToUnity(frame.Right) * hazard.Lateral
                    + up * (_track.GroundHeight(hazard.PathId, hazard.S) + MarkerLift),
                    Quaternion.LookRotation(SimToUnity.ToUnity(frame.Forward), up));
            }
            VisibleHazardMarkers = hazards.Count;
        }

        void Pulse(int rider, float size)
        {
            if (rider < 0 || rider >= _views.Length) return;
            // A bigger pulse still under way isn't cut short by a smaller one.
            if (_pulseLeft[rider] > 0f && _pulseSize[rider] > size) return;
            _pulseLeft[rider] = PulseSeconds;
            _pulseSize[rider] = size;
        }

        Transform NewMarker()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = $"Hazard {_markers.Count}";
            ViewMaterials.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            // A unit cylinder is 2 high.
            go.transform.localScale = new Vector3(MarkerDiameter, MarkerThickness / 2f, MarkerDiameter);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = _markerMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
