using System;
using System.Collections.Generic;
using GlideZero.Game.Art;
using GlideZero.Game.Boot;
using GlideZero.Game.Race;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Audio
{
    /// <summary>
    /// Everything heard: an effect for each event, the hum of the player's board, the
    /// countdown, and the track's music. It is made once and outlives the races.
    /// </summary>
    public sealed class GameSounds : MonoBehaviour
    {
        internal const string Hum = "sound-hum";
        internal const string Slide = "sound-slide";
        internal const string Scrape = "sound-scrape";
        internal const string Count = "sound-count";
        const string VolumeSample = "sound-pickup";

        const int Voices = 12;
        const float HearingMetres = 60f;
        const float OthersLoudness = 0.45f;
        const float HumLoudness = 0.22f;
        const float SlideMost = 0.5f;
        /// <summary>Radians sideways at which a slide is first heard, and is at its loudest.</summary>
        const float QuietSlip = 0.12f;
        const float LoudSlip = 0.5f;
        const float SlideSpeed = 20f;
        const float PausedMusic = 0.35f;
        /// <summary>Metres per second at which the hum is highest: a boost.</summary>
        const float FastestHum = 40f;
        const int TicksPerCount = 60;

        /// <summary>The events that make no sound: the first can be seen, the last comes with the results.</summary>
        internal static readonly IReadOnlyList<SimEventType> Silent =
            new[]
            {
                SimEventType.EnteredShortcut, SimEventType.RaceOver,
                // The slide is heard for as long as it lasts.
                SimEventType.DriftStarted,
                SimEventType.LightningMissed,
            };

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly AudioSource[] _voices = new AudioSource[Voices];
        ArtLibrary _art;
        RaceRunner _runner;
        AudioSource _hum;
        AudioSource _slide;
        string _track;
        float _effects;
        bool _paused;
        int _next;
        RaceSimulation _counted;
        int _count;

        public SoundSettings Settings { get; private set; }

        internal AudioSource Music { get; private set; }
        internal AudioSource Last { get; private set; }
        internal bool Humming { get; private set; }

        /// <summary>The runner may be null: then what needs it isn't heard.</summary>
        internal static GameSounds Create(Transform parent, RaceRunner runner, SoundSettings settings, ArtLibrary art)
        {
            var holder = new GameObject("Sounds");
            holder.transform.SetParent(parent, false);
            var sounds = holder.AddComponent<GameSounds>();
            sounds.Init(runner, settings, art);
            return sounds;
        }

        void Init(RaceRunner runner, SoundSettings settings, ArtLibrary art)
        {
            _runner = runner;
            _art = art;
            Settings = settings;
            _effects = settings.Effects;
            // Nothing has a place in the world, so where the listener is doesn't matter.
            gameObject.AddComponent<AudioListener>();
            for (var i = 0; i < Voices; i++) _voices[i] = Source(false);
            Music = Source(true);
            _hum = Source(true);
            _hum.clip = Clip(Hum);
            _slide = Source(true);
            _slide.clip = Clip(Slide);
            _slide.volume = 0f;
            settings.Changed += OnSettingsChanged;
        }

        void OnDestroy()
        {
            if (Settings != null) Settings.Changed -= OnSettingsChanged;
        }

        AudioSource Source(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        /// <summary>The value is the event's: the item, when one is used. Null for a silent event.</summary>
        internal static string SoundFor(SimEventType type, int value)
        {
            switch (type)
            {
                case SimEventType.Go: return "sound-go";
                case SimEventType.Launched: return "sound-jump";
                case SimEventType.TrickLanded: return "sound-land";
                case SimEventType.Crashed: return "sound-crash";
                case SimEventType.WallHit: return "sound-wall";
                case SimEventType.ObstacleHit: return "sound-wall";
                case SimEventType.Stumbled: return "sound-stumble";
                case SimEventType.Fell: return "sound-fall";
                case SimEventType.Shoved: return "sound-shove";
                case SimEventType.DriftCharged: return value > 1 ? "sound-charge-2" : "sound-charge-1";
                case SimEventType.DriftEnded: return value > 0 ? "sound-drift-boost" : null;
                case SimEventType.FellOff: return "sound-splash";
                case SimEventType.HitWater: return "sound-puddle";
                case SimEventType.SlidOnIce: return "sound-ice";
                case SimEventType.Respawned: return "sound-respawn";
                case SimEventType.BoostStarted: return "sound-boost";
                case SimEventType.ItemPicked: return "sound-pickup";
                case SimEventType.ItemUsed:
                    if (value == (int)ItemType.Lightning) return "sound-lightning";
                    return value == (int)ItemType.Shockwave ? "sound-shockwave" : "sound-use";
                case SimEventType.ShieldBlocked: return "sound-shield";
                case SimEventType.Wobbled: return "sound-wobble";
                case SimEventType.SpunOut: return "sound-spin";
                case SimEventType.ShockwaveFired: return "sound-shockwave";
                case SimEventType.LightningHit: return "sound-lightning-hit";
                case SimEventType.LapCompleted: return "sound-lap";
                case SimEventType.Finished: return "sound-finish";
                default: return null;
            }
        }

        /// <summary>
        /// With the track, an obstacle that is hit sounds like what it is, and a shockwave on the
        /// street is heard coming before it goes off.
        /// </summary>
        internal static string SoundFor(SimEventType type, int value, TrackDefinition track)
        {
            if (track != null && track.Rules == RidingRules.Street && type == SimEventType.ItemUsed && value == (int)ItemType.Shockwave)
                return "sound-shockwave-warning";
            if (type != SimEventType.ObstacleHit || track == null) return SoundFor(type, value);
            switch (track.Obstacles[value].Kind)
            {
                case ObstacleKind.Barrel: return "sound-barrel";
                case ObstacleKind.TyreStack: return "sound-tyres";
                case ObstacleKind.Laser: return "sound-laser";
                default: return SoundFor(type, value);
            }
        }

        /// <summary>The scrub of a board going sideways, 0 to 1: none in the air or on the straight.</summary>
        internal static float SlideLoudness(in RiderState r)
        {
            if (r.Airborne || r.CrashTimer > 0f || r.RespawnTimer > 0f) return 0f;
            var sideways = Mathf.InverseLerp(QuietSlip, LoudSlip, Mathf.Abs(r.Slip));
            return sideways * Mathf.Clamp01(Mathf.Abs(r.Speed) / SlideSpeed);
        }

        internal static string MusicFor(string trackId) => "music-" + trackId;

        /// <summary>News for the rider it happened to, and noise to everyone else.</summary>
        static bool OnlyForOwn(SimEventType type) => type == SimEventType.LapCompleted
            || type == SimEventType.Finished || type == SimEventType.ItemPicked || type == SimEventType.Respawned;

        /// <summary>A lightning ball coming for this rider, or one of theirs that hit: heard from any distance.</summary>
        static bool IsBallOf(in SimEvent e, int rider) => e.Other == rider && rider >= 0
            && (e.Type == SimEventType.LightningHit || e.Type == SimEventType.ItemUsed && e.Value == (int)ItemType.Lightning);

        internal static float Loudness(bool own, float metres) =>
            own ? 1f : OthersLoudness * Mathf.Clamp01(1f - metres / HearingMetres);

        internal static float HumPitch(float speed) =>
            Mathf.Lerp(0.75f, 1.9f, Mathf.Clamp01(Mathf.Abs(speed) / FastestHum));

        /// <summary>One tick's events. It reads them now and keeps nothing of the list.</summary>
        public void OnEvents(IReadOnlyList<SimEvent> events, int localRider)
        {
            var track = _runner != null && _runner.Sim != null ? _runner.Sim.Config.Track : null;
            var street = track != null && track.Rules == RidingRules.Street;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                var id = street && HitEvents.IsScrape(events, i) ? Scrape : SoundFor(e.Type, e.Value, track);
                if (id == null || HitEvents.IsDriftBoost(events, i)) continue;
                // An event of the whole race is the player's too.
                var own = e.Rider < 0 || e.Rider == localRider || IsBallOf(in e, localRider);
                if (!own && OnlyForOwn(e.Type)) continue;
                Play(id, Loudness(own, own ? 0f : MetresBetween(localRider, e.Rider)));
            }
        }

        float MetresBetween(int localRider, int other)
        {
            if (_runner == null || _runner.Sim == null || localRider < 0) return float.MaxValue;
            return Vector3.Distance(_runner.View(localRider).transform.position, _runner.View(other).transform.position);
        }

        void Play(string id, float loudness)
        {
            var clip = Clip(id);
            var volume = loudness * Settings.Effects;
            if (volume <= 0f) return;
            // In turn, so the one cut short is the one that has played longest.
            Last = _voices[_next];
            _next = (_next + 1) % Voices;
            Last.clip = clip;
            Last.volume = volume;
            Last.Play();
        }

        AudioClip Clip(string id)
        {
            if (_clips.TryGetValue(id, out var clip)) return clip;
            clip = _art.Sound(id);
            _clips.Add(id, clip);
            return clip;
        }

        /// <summary>Call every frame with the screen that is up and its track.</summary>
        public void Show(GameScreen screen, string trackId)
        {
            _paused = screen == GameScreen.Paused;
            if (trackId != _track)
            {
                _track = trackId;
                Music.clip = Clip(MusicFor(trackId));
                Music.Play();
            }
            SetMusicVolume();

            var racing = screen == GameScreen.Racing;
            if (racing == Humming) return;
            Humming = racing;
            if (racing)
            {
                _hum.Play();
                _slide.Play();
                return;
            }
            _hum.Pause();
            _slide.Pause();
        }

        void SetMusicVolume() => Music.volume = Settings.Music * (_paused ? PausedMusic : 1f);

        void OnSettingsChanged()
        {
            SetMusicVolume();
            // So that the player hears what they have chosen.
            if (_effects != Settings.Effects) Play(VolumeSample, 1f);
            _effects = Settings.Effects;
        }

        void LateUpdate() => Refresh();

        internal void Refresh()
        {
            _hum.volume = HumLoudness * Settings.Effects;
            var sim = _runner != null ? _runner.Sim : null;
            if (sim == null || _runner.LocalRider < 0) return;
            ref readonly var own = ref sim.Rider(_runner.LocalRider);
            _hum.pitch = HumPitch(own.Speed);
            _slide.volume = SlideMost * Settings.Effects * SlideLoudness(in own);

            if (sim != _counted)
            {
                _counted = sim;
                _count = int.MaxValue;
            }
            var left = Mathf.RoundToInt(sim.Config.Tuning.CountdownSeconds * SimConstants.TickRate) - sim.Tick;
            var count = (left + TicksPerCount - 1) / TicksPerCount;
            // The go has its own sound.
            if (count < _count && count > 0) Play(Count, 1f);
            _count = count;
        }
    }
}
