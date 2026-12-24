using System;
using System.Collections.Generic;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Game.Race;
using GlideZero.Simulation;

namespace GlideZero.Game.Boot
{
    public enum GameScreen
    {
        MainMenu,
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
        const int BotCount = 5;
        const int PlayerRider = 0;

        /// <summary>
        /// Spin, Backflip, Corkscrew and Double Back: long tricks, so that a bot that picks one
        /// step too long can crash on the 25° jumps, and a short one for slow takeoffs.
        /// </summary>
        public static readonly IReadOnlyList<int> BotLoadout = Array.AsReadOnly(new[] { 1, 4, 6, 7 });

        readonly MedalStore _medals;
        /// <summary>One set of numbers for each kind of rules, in the order of RidingRules.</summary>
        readonly TuningSet[] _tunings =
            { TuningSet.For(RidingRules.Classic), TuningSet.For(RidingRules.Street) };

        /// <param name="medals">Where Time Attack records go; null to keep none.</param>
        /// <param name="equipped">What the player rides with; null for the starting set, kept nowhere.</param>
        public GameFlow(MedalStore medals = null, EquippedSet equipped = null)
        {
            _medals = medals;
            Equipped = equipped ?? EquippedSet.Load(null);
            // Those won before there were coins, too.
            if (medals != null)
                foreach (var track in TrackLibrary.All) Locker.PayMedals(track.RecordId, medals.BestMedal(track.RecordId));
        }

        public EquippedSet Equipped { get; }
        public Locker Locker => Equipped.Locker;

        /// <summary>Another track, mode or rival level was chosen.</summary>
        public event Action ChoiceChanged;

        public GameScreen Current { get; private set; } = GameScreen.MainMenu;
        public TrackDefinition Track { get; private set; }
        public RaceMode Mode { get; private set; }
        public BotDifficulty BotLevel { get; private set; } = BotDifficulty.Normal;

        public TrickCatalog Tricks { get; } = TrickCatalog.Default;

        /// <summary>
        /// What the player wears on the chosen track. The classic one keeps its old rider,
        /// always the first, until it is made anew.
        /// </summary>
        public RiderLook LookWorn => Rules == RidingRules.Street
            ? Equipped.Look
            : RiderLook.Whole(0);

        /// <summary>
        /// The stats the player has in the chosen race. Clothes count only against rivals on the
        /// street tracks, so that times in Time Attack stay comparable.
        /// </summary>
        public RiderStats StatsWorn => TestStats ?? (ClothesCount ? Equipped.Stats : default);
        bool ClothesCount => Rules == RidingRules.Street && Mode == RaceMode.Solo;

        // The debug panel's inputs. Each applies to the next config built, and such a race doesn't count.
        /// <summary>Instead of what is worn; null for what is worn.</summary>
        public RiderStats? TestStats { get; set; }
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
        /// <summary>The race runs on tuned physics or test stats, so it pays and records nothing.</summary>
        public bool NotCounted { get; private set; }
        /// <summary>The player's place in the last race, from 1; 0 if they didn't finish.</summary>
        public int Place { get; private set; }
        /// <summary>What the last race paid, for the place and for new medals.</summary>
        public (int race, int medals) CoinsEarned { get; private set; }

        /// <summary>What the next race will be. It stays chosen from race to race.</summary>
        public void Choose(TrackDefinition track, RaceMode mode, BotDifficulty level)
        {
            Require(GameScreen.MainMenu);
            Track = track ?? throw new ArgumentNullException(nameof(track));
            Mode = mode;
            BotLevel = level;
            ChoiceChanged?.Invoke();
        }

        /// <summary>The shipped numbers again, for every kind of rules.</summary>
        public void ResetTuning()
        {
            for (var i = 0; i < _tunings.Length; i++) _tunings[i] = TuningSet.For((RidingRules)i);
        }

        /// <summary>From the menu into the chosen race.</summary>
        public RaceConfig Start(uint seed)
        {
            Require(GameScreen.MainMenu);
            if (Track == null) throw new InvalidOperationException("Choose a race first.");
            if (!Equipped.Ready) throw new InvalidOperationException("Pick four different tricks first.");
            return StartRace(seed);
        }

        /// <summary>Does nothing outside a race.</summary>
        public void TogglePause()
        {
            if (Current == GameScreen.Racing) Current = GameScreen.Paused;
            else if (Current == GameScreen.Paused) Current = GameScreen.Racing;
        }

        /// <summary>
        /// The player is over the line in a race against rivals. Their place is sure, so it is
        /// paid now: nobody has to wait for the last rival to keep their coins.
        /// </summary>
        public void PlayerFinished(int place)
        {
            Require(GameScreen.Racing, GameScreen.Paused);
            if (Mode != RaceMode.Solo || Place > 0) return;
            Place = place;
            if (NotCounted) return;
            CoinsEarned = (Coins.ForPlace(place, BotLevel), 0);
            Locker.EarnRace(CoinsEarned.race);
        }

        public void RaceEnded(RaceResult r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            // Paused too: the race can end in the very frame the pause was pressed.
            Require(GameScreen.Racing, GameScreen.Paused);
            Result = r;
            for (var i = 0; i < r.Order.Count; i++)
                if (r.Order[i].Rider == PlayerRider && !r.Order[i].Dnf) Finished(i + 1, r.Order[i].Seconds);
            Current = GameScreen.Results;
        }

        /// <summary>The chosen race again, from any screen of a race.</summary>
        public RaceConfig Restart(uint seed)
        {
            if (Current == GameScreen.MainMenu)
                throw new InvalidOperationException($"No race to restart on the {Current} screen.");
            return StartRace(seed);
        }

        public void BackToMenu() => Current = GameScreen.MainMenu;

        void Finished(int place, float seconds)
        {
            if (Mode == RaceMode.Solo)
            {
                PlayerFinished(place);
                return;
            }
            Place = place;
            EarnedMedal = MedalRules.Evaluate(seconds, Track.MedalSeconds);
            if (NotCounted) return;
            NewBest = _medals != null && _medals.Record(Track.RecordId, seconds, EarnedMedal);
            CoinsEarned = (0, Locker.PayMedals(Track.RecordId, EarnedMedal));
        }

        RaceConfig StartRace(uint seed)
        {
            var street = Rules == RidingRules.Street;
            var riders = new List<RiderEntry>
            {
                new RiderEntry
                {
                    Name = "You",
                    Stats = StatsWorn,
                    Board = Equipped.Board,
                    Loadout = ToArray(Equipped.Tricks),
                    Look = LookWorn,
                },
            };
            var looks = StreetLooks.Rivals(Equipped.Look, Equipped.Heads.Count, seed, BotCount);
            if (Mode == RaceMode.Solo)
                for (var i = 1; i <= BotCount; i++)
                    riders.Add(new RiderEntry
                    {
                        Name = street ? $"Rival {i}" : $"Bot {i}",
                        Stats = BotsUseMyStats ? StatsWorn : ClothesCount ? Equipped.StatsOf(looks[i - 1]) : default,
                        Board = Boards.Allround,
                        Loadout = ToArray(BotLoadout),
                        IsBot = true,
                        Difficulty = BotLevel,
                        Look = street ? looks[i - 1] : RiderLook.Whole(i % 3),
                    });

            Result = null;
            EarnedMedal = Medal.None;
            NewBest = false;
            Place = 0;
            CoinsEarned = default;
            Current = GameScreen.Racing;
            // Settled now: the panel can change Tuning while this race runs.
            var tuning = Tuning.Clone();
            NotCounted = !tuning.EqualsDefaults(Rules) || TestStats != null || BotsUseMyStats;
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
