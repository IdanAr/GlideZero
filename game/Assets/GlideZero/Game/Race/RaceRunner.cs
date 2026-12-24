using System;
using System.Collections.Generic;
using GlideZero.Game.Inputs;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Race
{
    /// <summary>
    /// Plays a race in the scene: runs the simulation at its fixed tick from frame time,
    /// feeds it the local player's latched input and the bots', and draws the riders
    /// between the last two ticks. Pausing is Time.timeScale = 0.
    /// </summary>
    public sealed class RaceRunner : MonoBehaviour
    {
        TickClock _clock;
        BotController _bots;
        TrackView _trackView;
        RiderInput[] _inputs;
        RiderState[] _previous;
        float _previousSeconds;
        RiderView[] _views;
        GameObject _ridersRoot;
        RaceEffects _effects;
        bool _finishRaised;
        RiderInput _local;

        /// <summary>Null until Begin.</summary>
        public RaceSimulation Sim { get; private set; }

        /// <summary>Raised once per race, on the first frame it has a result.</summary>
        public event Action<RaceResult> RaceFinished;

        /// <summary>Raised after each tick with its events: read them then, the next tick overwrites them.</summary>
        public event Action<IReadOnlyList<SimEvent>> Ticked;

        /// <summary>
        /// How far the frame is between the last tick and the next, as drawn. Once the race is
        /// over nothing moves, so the last tick is drawn as it is.
        /// </summary>
        public float InterpolationAlpha => Sim == null ? 0f : Sim.Result != null ? 1f : _clock.Alpha;

        /// <summary>Where the local player's controls come from: set it to a PlayerInputReader's latch.</summary>
        public InputLatch Latch { get; set; } = new InputLatch();

        /// <summary>The rider the player controls, or -1 when spectating.</summary>
        public int LocalRider { get; private set; } = -1;

        /// <summary>
        /// Starts a race, replacing any before it. The track view stays the caller's; the
        /// runner only shows and hides its item boxes and moves its barrels, gates and barriers.
        /// </summary>
        public void Begin(RaceConfig config, int localRider, TrackView trackView)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var sim = new RaceSimulation(config);
            if (localRider < -1 || localRider >= sim.RiderCount)
                throw new ArgumentOutOfRangeException(nameof(localRider));
            if (localRider >= 0 && config.Riders[localRider].IsBot)
                throw new ArgumentException($"Rider {localRider} is a bot.", nameof(localRider));

            TearDown();

            Sim = sim;
            LocalRider = localRider;
            _trackView = trackView;
            _bots = new BotController(config);
            _clock = new TickClock();
            _finishRaised = false;
            _local = RiderInput.Neutral;

            var count = sim.RiderCount;
            _inputs = new RiderInput[count];
            _previous = new RiderState[count];
            for (var i = 0; i < count; i++) _previous[i] = sim.Rider(i);
            _previousSeconds = sim.RaceSeconds;

            _ridersRoot = new GameObject("Riders");
            _ridersRoot.transform.SetParent(transform, false);
            _views = new RiderView[count];
            var night = config.Track.IsNight;
            for (var i = 0; i < count; i++)
            {
                var riderObject = new GameObject($"Rider {i}");
                riderObject.transform.SetParent(_ridersRoot.transform, false);
                _views[i] = riderObject.AddComponent<RiderView>();
                _views[i].Init(config.Track, config.Riders[i], i, night, config.Tricks);
            }

            var effectsObject = new GameObject("RaceEffects");
            effectsObject.transform.SetParent(_ridersRoot.transform, false);
            _effects = effectsObject.AddComponent<RaceEffects>();
            _effects.Init(config.Track, _views, night, localRider, config.Tuning);

            UpdateTrack();
            Render(0f);
        }

        /// <summary>Takes the race off the track, leaving no Sim until the next Begin.</summary>
        public void End() => TearDown();

        /// <summary>The rider's state before the last tick.</summary>
        public RiderState PreviousState(int i) => _previous[i];

        public RiderView View(int i) => _views[i];

        void Update()
        {
            if (Sim == null) return;

            if (Sim.Result == null)
            {
                var ticks = _clock.Advance(Time.deltaTime);
                for (var t = 0; t < ticks && Sim.Result == null; t++) Tick(t == 0);
            }

            Render(Time.deltaTime);

            if (!_finishRaised && Sim.Result != null)
            {
                _finishRaised = true;
                RaceFinished?.Invoke(Sim.Result);
            }
        }

        void Tick(bool firstOfFrame)
        {
            _previousSeconds = Sim.RaceSeconds;
            var count = Sim.RiderCount;
            for (var i = 0; i < count; i++)
            {
                _previous[i] = Sim.Rider(i);
                _inputs[i] = RiderInput.Neutral;
            }

            if (LocalRider >= 0)
            {
                if (firstOfFrame)
                {
                    _local = Latch.Consume();
                }
                else
                {
                    // The frame's presses went with its first tick; the rest hold only the axes.
                    _local.TrickSlot = -1;
                    _local.TrickTaps = 0;
                    _local.Boost = false;
                    _local.UseItem = false;
                }
                _inputs[LocalRider] = _local;
            }

            _bots.FillInputs(Sim, _inputs);
            Sim.Step(_inputs);

            // A live view that the next step overwrites: read it now.
            _effects.OnEvents(Sim.EventsThisTick);
            Ticked?.Invoke(Sim.EventsThisTick);
            UpdateTrack();
        }

        void UpdateTrack()
        {
            if (_trackView == null) return;
            var slots = Sim.Config.Track.ItemBoxes.Count;
            for (var slot = 0; slot < slots; slot++) _trackView.SetBoxActive(slot, Sim.Items.BoxActive(slot));
            var obstacles = Sim.Config.Track.Obstacles.Count;
            for (var i = 0; i < obstacles; i++) _trackView.SetTipped(i, Sim.Obstacles.IsTipped(i));
        }

        void Render(float deltaTime)
        {
            var alpha = InterpolationAlpha;
            for (var i = 0; i < _views.Length; i++) _views[i].Render(in _previous[i], in Sim.Rider(i), alpha, deltaTime);
            _effects.Render(Sim.Items, deltaTime, (1f - alpha) * SimConstants.Dt);
            if (_trackView == null) return;
            _trackView.Animate(deltaTime);
            // At the same moment as the riders, so that what is drawn is what is hit.
            _trackView.ShowHazards(Mathf.Lerp(_previousSeconds, Sim.RaceSeconds, alpha));
        }

        void TearDown()
        {
            ViewMaterials.Destroy(_ridersRoot);
            _ridersRoot = null;
            _views = null;
            _effects = null;
            Sim = null;
        }

        // The riders are children, so they go with the runner.
        void OnDestroy()
        {
            _ridersRoot = null;
            _views = null;
            _effects = null;
            Sim = null;
        }
    }
}
