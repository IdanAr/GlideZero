using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Equipment;
using GlideZero.Game.Persistence;
using GlideZero.Simulation;
using NUnit.Framework;

namespace GlideZero.Game.Tests
{
    /// <summary>
    /// Whole player lives, with the game's own coins, prices and locker: how soon there is
    /// something new, how long that lasts, and whether the right rivals are the ones that pay.
    /// The places and medals are what PlayerPlacesTests measured over 200 races on each street
    /// track, in percent. Sky Park was not measured and is taken to be like Back Alleys.
    /// </summary>
    public class EconomyTests
    {
        const int Lives = 500;
        /// <summary>Nobody needs this many; a life that does is a bug.</summary>
        const int LongestLife = 400;
        /// <summary>Every fifth run, while it lasts, is a Time Attack: two tries on each track.</summary>
        const int ClockEvery = 5;
        const int ClockTries = 6;

        sealed class Player
        {
            public string Name;
            public BotDifficulty Level;
            /// <summary>For each level, the share of each place on Back Alleys and on Neon city.</summary>
            public Dictionary<BotDifficulty, (double[] alleys, double[] neon)> Places;
            /// <summary>The share of no medal, bronze, silver and gold.</summary>
            public double[] AlleysMedals, NeonMedals;
        }

        static readonly double[] Last = { 0, 0, 0, 0, 0, 100 };
        static readonly double[] First = { 100, 0, 0, 0, 0, 0 };

        static readonly Player Beginner = new Player
        {
            Name = "Beginner", Level = BotDifficulty.Easy,
            Places = new Dictionary<BotDifficulty, (double[], double[])>
            {
                [BotDifficulty.Easy] = (new double[] { 13, 10, 13, 12, 16, 37 }, new double[] { 3, 5, 9, 11, 16, 58 }),
                [BotDifficulty.Normal] = (new double[] { 0, 0, 0, 1, 1, 99 }, Last),
                [BotDifficulty.Hard] = (Last, Last),
            },
            AlleysMedals = new double[] { 50, 50, 0, 0 }, NeonMedals = new double[] { 100, 0, 0, 0 },
        };

        static readonly Player Average = new Player
        {
            Name = "Average", Level = BotDifficulty.Normal,
            Places = new Dictionary<BotDifficulty, (double[], double[])>
            {
                [BotDifficulty.Easy] = (new double[] { 94, 5, 2, 0, 0, 0 }, First),
                [BotDifficulty.Normal] = (new double[] { 9, 11, 11, 16, 16, 38 }, new double[] { 0, 5, 3, 8, 23, 61 }),
                [BotDifficulty.Hard] = (new double[] { 1, 1, 2, 3, 14, 82 }, new double[] { 0, 0, 0, 0, 1, 99 }),
            },
            AlleysMedals = new double[] { 0, 15, 84, 0 }, NeonMedals = new double[] { 0, 79, 20, 0 },
        };

        static readonly Player Expert = new Player
        {
            Name = "Expert", Level = BotDifficulty.Hard,
            Places = new Dictionary<BotDifficulty, (double[], double[])>
            {
                [BotDifficulty.Easy] = (First, First),
                [BotDifficulty.Normal] = (new double[] { 69, 16, 6, 3, 5, 2 }, new double[] { 90, 5, 4, 2, 1, 0 }),
                [BotDifficulty.Hard] = (new double[] { 25, 19, 14, 15, 16, 13 }, new double[] { 41, 17, 14, 13, 6, 12 }),
            },
            AlleysMedals = new double[] { 0, 0, 0, 100 }, NeonMedals = new double[] { 0, 0, 0, 100 },
        };

        static readonly Player[] Players = { Beginner, Average, Expert };

        static int Pick(double[] shares, Random random)
        {
            var at = random.NextDouble() * shares.Sum();
            for (var i = 0; i < shares.Length; i++)
                if ((at -= shares[i]) < 0) return i;
            return shares.Length - 1;
        }

        sealed class Life
        {
            /// <summary>Races until there are coins for the cheapest piece.</summary>
            public int FirstChance;
            /// <summary>The most races between two purchases, or before the first.</summary>
            public int LongestWait;
            /// <summary>Races against rivals, and those with every Time Attack added.</summary>
            public int Races, Runs;
        }

        /// <summary>From the free set until everything is owned. The player always saves for one piece they want.</summary>
        static Life Live(Player player, int seed)
        {
            var random = new Random(seed);
            var pieces = PieceCatalog.Default;
            var locker = new Locker(null, pieces);
            var wishes = new Queue<Piece>(pieces.All.Where(piece => !locker.Owns(piece)).OrderBy(_ => random.Next()));
            var life = new Life();
            int since = 0, tries = 0;
            while (wishes.Count > 0)
            {
                Assert.Less(life.Runs++, LongestLife, player.Name);
                if (life.Runs % ClockEvery == 0 && tries < ClockTries)
                {
                    var track = tries++ % 3;
                    locker.PayMedals($"track-{track}", (Medal)Pick(track == 2 ? player.NeonMedals : player.AlleysMedals, random));
                }
                else
                {
                    var (alleys, neon) = player.Places[player.Level];
                    locker.EarnRace(Coins.ForPlace(1 + Pick(random.Next(2) == 0 ? alleys : neon, random), player.Level));
                    since++;
                    life.Races++;
                }
                if (life.FirstChance == 0 && locker.Coins >= pieces.All.Min(piece => piece.Price)) life.FirstChance = life.Races;
                while (wishes.Count > 0 && locker.TryBuy(wishes.Peek()))
                {
                    wishes.Dequeue();
                    life.LongestWait = Math.Max(life.LongestWait, since);
                    since = 0;
                }
            }
            return life;
        }

        static readonly Dictionary<string, Life[]> Lived = new Dictionary<string, Life[]>();

        static Life[] LivesOf(Player player) => Lived.TryGetValue(player.Name, out var lives) ? lives
            : Lived[player.Name] = Enumerable.Range(1, Lives).Select(seed => Live(player, seed)).ToArray();

        /// <summary>Coins a race, on the average of both tracks.</summary>
        static double Pays(Player player, BotDifficulty level)
        {
            double Of(double[] shares) => shares.Select((share, i) => share * Coins.ForPlace(i + 1, level)).Sum() / shares.Sum();
            return (Of(player.Places[level].alleys) + Of(player.Places[level].neon)) / 2;
        }

        [Test, Explicit("Prints the table in the plan")]
        public void Table()
        {
            foreach (var player in Players)
            {
                var lives = LivesOf(player);
                string Of(Func<Life, int> what) =>
                    $"{lives.Min(what)} / {lives.Average(what):0.0} / {lives.Max(what)}";
                TestContext.WriteLine($"| {player.Name}, {player.Level} | {Of(l => l.FirstChance)} | {Of(l => l.LongestWait)} | {Of(l => l.Runs)} | "
                    + string.Join(" / ", Enum.GetValues(typeof(BotDifficulty)).Cast<BotDifficulty>().Select(l => Pays(player, l).ToString("0"))) + " |");
            }
        }

        [Test]
        public void SomethingCanBeBought_AfterTwoToSixRaces()
        {
            foreach (var player in Players)
                foreach (var life in LivesOf(player)) Assert.That(life.FirstChance, Is.InRange(2, 6), player.Name);
        }

        [Test]
        public void NobodyWaitsMoreThanEightRaces_ForSomethingNew()
        {
            foreach (var player in Players) Assert.LessOrEqual(LivesOf(player).Max(life => life.LongestWait), 8, player.Name);
        }

        [Test]
        public void EverythingIsOwned_AfterTwentyToSixtyRuns()
        {
            foreach (var player in Players)
            {
                Assert.That(LivesOf(player).Average(life => life.Runs), Is.InRange(20, 60), player.Name);
                Assert.That(LivesOf(player).Max(life => life.Runs), Is.LessThanOrEqualTo(65), player.Name);
            }
        }

        [Test]
        public void AnExpert_IsAtMostTwoAndAHalfTimesAsFast() =>
            Assert.LessOrEqual(LivesOf(Beginner).Average(life => life.Runs) / LivesOf(Expert).Average(life => life.Runs), 2.5);

        /// <summary>Third place against harder rivals pays at least what winning against easier ones does.</summary>
        [Test]
        public void HoldingYourOwn_AgainstHarderRivals_PaysAtLeastAsMuch()
        {
            foreach (var level in new[] { BotDifficulty.Easy, BotDifficulty.Normal })
                Assert.GreaterOrEqual(Coins.ForPlace(3, level + 1), Coins.ForPlace(1, level), level.ToString());
        }

        /// <summary>Nor does it pay to be beaten by rivals who are much too good.</summary>
        [Test]
        public void ThePlayersOwnLevel_PaysThemBest()
        {
            foreach (var player in new[] { Beginner, Expert })
                foreach (BotDifficulty level in Enum.GetValues(typeof(BotDifficulty)))
                    Assert.GreaterOrEqual(Pays(player, player.Level), Pays(player, level), $"{player.Name} on {level}");
            Assert.Greater(Pays(Average, BotDifficulty.Normal), Pays(Average, BotDifficulty.Hard));
        }
    }
}
