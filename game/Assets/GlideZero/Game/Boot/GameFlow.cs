using System;
using System.Collections.Generic;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Simulation;

namespace GlideZero.Game.Boot
{
    public enum GameScreen
    {
        MainMenu,
        Loadout,
        Racing,
        Paused,
        Results,
    }

    /// <summary>
    /// Which screen the game is on, what was chosen, and the race config those choices
    /// make. It touches no scene, and no files but through the medal store it is given.
    /// </summary>
    public sealed class GameFlow
    {
        const int LoadoutSize = 4;
        const int BotCount = 5;
        const int PlayerRider = 0;

        static readonly int[] DefaultLoadout = { 0, 1, 2, 4 };

        /// <summary>
        /// Spin, Backflip, Corkscrew and Double Back: long tricks, so that a bot that picks one
        /// step too long can crash on the 25° jumps, and a short one for slow takeoffs.
        /// </summary>
        public static readonly IReadOnlyList<int> BotLoadout = Array.AsReadOnly(new[] { 1, 4, 6, 7 });

        readonly MedalStore _medals;
        readonly int _streetCharacters;
        /// <summary>One set of numbers for each kind of rules, in the order of RidingRules.</summary>
        readonly TuningSet[] _tunings =
            { TuningSet.For(RidingRules.Classic), TuningSet.For(RidingRules.Street) };
        readonly List<int> _picks = new List<int>(DefaultLoadout);

        /// <param name="medals">Where Time Attack records go; null to keep none.</param>
        /// <param name="streetCharacters">How many riders the street tracks have.</param>
        public GameFlow(MedalStore medals = null, int streetCharacters = StreetLooks.Characters)
        {
            _medals = medals;
            _streetCharacters = streetCharacters;
        }

        public GameScreen Current { get; private set; } = GameScreen.MainMenu;
        public TrackDefinition Track { get; private set; }
        public RaceMode Mode { get; private set; }
        public BotDifficulty BotLevel { get; private set; } = BotDifficulty.Normal;

        public TrickCatalog Tricks { get; } = TrickCatalog.Default;

        /// <summary>A copy of the picked tricks, in trick key order.</summary>
        public int[] Loadout => _picks.ToArray();
        public BoardDefinition Board { get; set; } = Boards.Allround;
        /// <summary>0 to 2, for the classic tracks. Street tracks have riders of their own.</summary>
        public int Outfit { get; set; }
        /// <summary>Who the player is on the street tracks, and in which of their two colours.</summary>
        public int StreetOutfit { get; set; }
        public int StreetColours { get; set; }
        /// <summary>What the player wears on the chosen track.</summary>
        public int OutfitWorn => Rules == RidingRules.Street ? StreetOutfit : Outfit;
        public int ColoursWorn => Rules == RidingRules.Street ? StreetColours : 0;
        public bool CanConfirmLoadout => Tricks.ValidateLoadout(Loadout);

        // The debug panel's inputs. Each applies to the next config built.
        public RiderStats PlayerStats { get; set; }
        public bool BotsUseMyStats { get; set; }
        /// <summary>The numbers of the chosen track's rules; the classic ones before a choice.</summary>
        public TuningSet Tuning
        {
            get => _tunings[(int)Rules];
            set => _tunings[(int)Rules] = value ?? throw new ArgumentNullException(nameof(value));
        }

        public RidingRules Rules => Track?.Rules ?? RidingRules.Classic;

        /// <summary>How the last race ended; null while one is on.</summary>
        public RaceResult Result { get; private set; }
        /// <summary>The medal the last race earned: Time Attack only.</summary>
        public Medal EarnedMedal { get; private set; }
        /// <summary>The last race set a new best time.</summary>
        public bool NewBest { get; private set; }
        /// <summary>The race runs on tuned physics, so no record or medal of it is kept.</summary>
        public bool MedalNotSaved { get; private set; }

        public void ChooseRace(TrackDefinition t, RaceMode m, BotDifficulty level)
        {
            Require(GameScreen.MainMenu);
            Track = t ?? throw new ArgumentNullException(nameof(t));
            Mode = m;
            BotLevel = level;
            Current = GameScreen.Loadout;
        }

        /// <summary>The shipped numbers again, for every kind of rules.</summary>
        public void ResetTuning()
        {
            for (var i = 0; i < _tunings.Length; i++) _tunings[i] = TuningSet.For((RidingRules)i);
        }

        /// <summary>Drops a picked trick, or picks it for the next free key.</summary>
        public void ToggleTrick(int catalogIndex)
        {
            Require(GameScreen.Loadout);
            if (catalogIndex < 0 || catalogIndex >= Tricks.All.Count)
                throw new ArgumentOutOfRangeException(nameof(catalogIndex));
            if (!_picks.Remove(catalogIndex) && _picks.Count < LoadoutSize) _picks.Add(catalogIndex);
        }

        public RaceConfig ConfirmLoadout(uint seed)
        {
            Require(GameScreen.Loadout);
            if (!CanConfirmLoadout)
                throw new InvalidOperationException("Pick four different tricks first.");
            return StartRace(seed);
        }

        /// <summary>Does nothing outside a race.</summary>
        public void TogglePause()
        {
            if (Current == GameScreen.Racing) Current = GameScreen.Paused;
            else if (Current == GameScreen.Paused) Current = GameScreen.Racing;
        }

        public void RaceEnded(RaceResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            // Paused too: the race can end in the very frame the pause was pressed.
            Require(GameScreen.Racing, GameScreen.Paused);
            Result = r;
            Current = GameScreen.Results;
            if (Mode == RaceMode.TimeAttack) Record(r);
        }

        /// <summary>The chosen race again, from any screen of a race.</summary>
        public RaceConfig Restart(uint seed)
        {
            if (Current == GameScreen.MainMenu || Current == GameScreen.Loadout)
                throw new InvalidOperationException($"No race to restart on the {Current} screen.");
            return StartRace(seed);
        }

        public void BackToMenu() => Current = GameScreen.MainMenu;

        void Record(RaceResult result)
        {
            foreach (var row in result.Order)
            {
                if (row.Rider != PlayerRider || row.Dnf) continue;
                EarnedMedal = MedalRules.Evaluate(row.Seconds, Track.MedalSeconds);
                NewBest = !MedalNotSaved && _medals != null && _medals.Record(Track.RecordId, row.Seconds, EarnedMedal);
            }
        }

        RaceConfig StartRace(uint seed)
        {
            var street = Rules == RidingRules.Street;
            var riders = new List<RiderEntry>
            {
                new RiderEntry
                {
                    Name = "You",
                    Stats = PlayerStats,
                    Board = Board,
                    Loadout = Loadout,
                    Outfit = OutfitWorn,
                    Colours = ColoursWorn,
                },
            };
            var looks = StreetLooks.Rivals(StreetOutfit, StreetColours, _streetCharacters, BotCount);
            if (Mode == RaceMode.Solo)
                for (var i = 1; i <= BotCount; i++)
                    riders.Add(new RiderEntry
                    {
                        Name = street ? $"Rival {i}" : $"Bot {i}",
                        Stats = BotsUseMyStats ? PlayerStats : default,
                        Board = Boards.Allround,
                        Loadout = ToArray(BotLoadout),
                        IsBot = true,
                        Difficulty = BotLevel,
                        Outfit = street ? looks[i - 1].outfit : i % 3,
                        Colours = street ? looks[i - 1].colours : 0,
                    });

            Result = null;
            EarnedMedal = Medal.None;
            NewBest = false;
            Current = GameScreen.Racing;
            // Settled now: the panel can change Tuning while this race runs.
            var tuning = Tuning.Clone();
            MedalNotSaved = !tuning.EqualsDefaults(Rules);
            return new RaceConfig
            {
                Track = Track,
                Mode = Mode,
                Riders = riders,
                Seed = seed,
                Tuning = tuning,
                Tricks = Tricks,
            };
        }

        static int[] ToArray(IReadOnlyList<int> list)
        {
            var array = new int[list.Count];
            for (var i = 0; i < array.Length; i++) array[i] = list[i];
            return array;
        }

        void Require(GameScreen screen, GameScreen? or = null)
        {
            if (Current != screen && Current != or)
                throw new InvalidOperationException($"Not possible on the {Current} screen.");
        }
    }
}
