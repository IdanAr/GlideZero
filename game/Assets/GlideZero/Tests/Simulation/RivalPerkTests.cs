using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace GlideZero.Simulation.Tests
{
    /// <summary>What a street rival does with perks: when it uses each, which box it goes for, and which slick it goes round.</summary>
    public class RivalPerkTests
    {
        /// <summary>On the long straight of Back Alleys after its second bend, with 45 m of plain road ahead.</summary>
        const float Straight = 590f;
        const float Look = 0.1f;

        static readonly TrackDefinition Alleys = TrackLibrary.BackAlleys();
        static readonly TrackDefinition City = TrackLibrary.NeonCity();

        /// <summary>One that always does what it means to, at once.</summary>
        static RivalProfile Sure(float reaction = 0.1f, float box = 1f, float perk = 1f, float delay = 0f, float sight = 1f) =>
            new RivalProfile(reaction, 0f, 1f, 1f, 0f, 0f, box, perk, delay, sight);

        static RivalPerks Rival(TrackDefinition track, RivalProfile? profile = null, uint seed = 1) =>
            new RivalPerks(0, profile ?? Sure(), RouteOf(track), seed);

        static readonly Dictionary<TrackDefinition, RivalRoute> Routes = new Dictionary<TrackDefinition, RivalRoute>();

        /// <summary>Working out a route takes a while and it never changes, so each track's is worked out once.</summary>
        static RivalRoute RouteOf(TrackDefinition track)
        {
            if (!Routes.TryGetValue(track, out var route)) Routes[track] = route = new RivalRoute(track, TuningSet.Street());
            return route;
        }

        /// <summary>A race under way, the rival at s and the others so many metres from it.</summary>
        static RaceSimulation Scene(TrackDefinition track, float s, ItemType held, params (float along, float across)[] others)
        {
            var sim = new RaceSimulation(RaceHarness.Config(others.Length + 1, tuning: TuningSet.Street(), track: track));
            var inputs = Enumerable.Repeat(RiderInput.Neutral, others.Length + 1).ToArray();
            while (sim.Phase == RacePhase.Countdown) sim.Step(inputs);
            Place(sim, 0, s, 0f);
            for (var i = 0; i < others.Length; i++) Place(sim, i + 1, s + others[i].along, others[i].across);
            sim.Step(inputs);
            sim.EditRider(0).HeldItem = held;
            return sim;
        }

        static void Place(RaceSimulation sim, int i, float s, float lateral)
        {
            ref var r = ref sim.EditRider(i);
            r.S = s;
            r.Progress = s;
            r.Lateral = lateral;
            r.Speed = 20f;
        }

        static bool Uses(RaceSimulation sim, RivalPerks rival = null) =>
            (rival ?? Rival(sim.Config.Track)).Use(sim, in sim.Rider(0), Look);

        // Using

        [TestCase(7f, true)]
        [TestCase(-7f, true)]
        [TestCase(9f, false)]
        public void Shockwave_WhenSomebodyIsNear(float along, bool used) =>
            Assert.AreEqual(used, Uses(Scene(Alleys, Straight, ItemType.Shockwave, (along, 1f))));

        [Test]
        public void Shockwave_NotForThoseItCantHit()
        {
            var sim = Scene(Alleys, Straight, ItemType.Shockwave, (5f, 1f), (-5f, 1f), (4f, 3f));
            sim.EditRider(1).PerkProtection = 1f;
            sim.EditRider(2).Airborne = true;
            sim.EditRider(3).FallProtection = 1f;
            Assert.IsFalse(Uses(sim));
            sim.EditRider(3).FallProtection = 0f;
            Assert.IsTrue(Uses(sim));
        }

        [TestCase(-10f, true)]
        [TestCase(-19f, true)]
        [TestCase(-4f, false)]
        [TestCase(-23f, false)]
        [TestCase(10f, false)]
        public void Slick_WhenSomebodyFollows(float along, bool used) =>
            Assert.AreEqual(used, Uses(Scene(Alleys, Straight, ItemType.Slick, (along, 1f))));

        [TestCase(14f, true)]
        [TestCase(-14f, true)]
        [TestCase(18f, false)]
        public void Shield_WhenSomebodyIsAbout(float along, bool used) =>
            Assert.AreEqual(used, Uses(Scene(Alleys, Straight, ItemType.Shield, (along, 1f))));

        [Test]
        public void Shield_WhenABallIsOnItsWay()
        {
            var sim = Scene(Alleys, Straight, ItemType.Shield, (-60f, 0f));
            Assert.IsFalse(Uses(sim));
            sim.EditRider(1).HeldItem = ItemType.Lightning;
            var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            inputs[1].UseItem = true;
            sim.Step(inputs);
            Assert.AreEqual(1, sim.Items.Balls.Count);
            Assert.IsTrue(Uses(sim));
        }

        [Test]
        public void Lightning_WhenWhoIsAheadCanBeHit()
        {
            var sim = Scene(Alleys, Straight, ItemType.Lightning, (60f, 0f));
            Assert.IsTrue(Uses(sim));
            sim.EditRider(1).ShieldUp = true;
            Assert.IsFalse(Uses(sim));
            sim.EditRider(1).ShieldUp = false;
            sim.EditRider(1).PerkProtection = 1f;
            Assert.IsFalse(Uses(sim));
            Assert.IsFalse(Uses(Scene(Alleys, Straight, ItemType.Lightning, (-60f, 0f))), "nobody ahead");
        }

        [Test]
        public void Boost_OnPlainStraightRoad()
        {
            Assert.IsTrue(Uses(Scene(Alleys, Straight, ItemType.Boost, (-60f, 0f))));
            Assert.IsFalse(Uses(Scene(Alleys, 670f, ItemType.Boost, (-60f, 0f))), "a bend ahead");
            Assert.IsFalse(Uses(Scene(City, 490f, ItemType.Boost, (-60f, 0f))), "a barrier ahead");
            var boosting = Scene(Alleys, Straight, ItemType.Boost, (-60f, 0f));
            boosting.EditRider(0).BoostActiveTimer = 1f;
            Assert.IsFalse(Uses(boosting), "still boosting");
        }

        [Test]
        public void EmptyHands_UseNothing() => Assert.IsFalse(Uses(Scene(Alleys, Straight, ItemType.None, (2f, 1f))));

        [Test]
        public void NewPerk_IsHeldForTheDelay()
        {
            var sim = Scene(Alleys, Straight, ItemType.Shockwave, (5f, 1f));
            var rival = Rival(Alleys, Sure(delay: 1f));
            for (var i = 0; i < 9; i++) Assert.IsFalse(Uses(sim, rival), $"look {i}");
            Assert.IsTrue(Uses(sim, rival) || Uses(sim, rival));
        }

        [Test]
        public void Clumsy_HoldsItSixSeconds_ThenJustUsesIt()
        {
            var near = Scene(Alleys, Straight, ItemType.Shockwave, (5f, 1f));
            var far = Scene(Alleys, Straight, ItemType.Shockwave, (100f, 1f));
            var rival = Rival(Alleys, Sure(perk: 0f));
            for (var i = 0; i < 58; i++) Assert.IsFalse(Uses(near, rival), $"look {i}");
            Assert.IsTrue(Enumerable.Range(0, 4).Any(_ => Uses(far, rival)));
        }

        [Test]
        public void NoMomentComes_ItUsesItAfterFifteenSeconds()
        {
            var alone = Scene(Alleys, Straight, ItemType.Shockwave, (100f, 1f));
            var rival = Rival(Alleys);
            for (var i = 0; i < 148; i++) Assert.IsFalse(Uses(alone, rival), $"look {i}");
            Assert.IsTrue(Enumerable.Range(0, 4).Any(_ => Uses(alone, rival)));
        }

        // Boxes

        static TrackDefinition With(TrackDefinition c, IEnumerable<TrackObstacle> more) =>
            new TrackDefinition(c.Id, c.DisplayName, c.IsNight, c.Main, c.Laps, c.Ramps, c.BoostPads,
                c.ItemBoxes, c.Shortcuts, c.MedalSeconds, c.Obstacles.Concat(more).ToArray(), c.Rules);

        static float LineAt(TrackDefinition track, float from, float to) =>
            RouteOf(track).Ahead(0, from, to - from, -1).Lateral;

        [Test]
        public void EmptyHands_GoForTheNearestBox()
        {
            var row = Alleys.ItemBoxes.Last().S;
            var line = LineAt(Alleys, row - 30f, row);
            var nearest = Alleys.ItemBoxes.Where(b => b.S == row).OrderBy(b => MathF.Abs(b.Lateral - line)).First().Lateral;
            var sim = Scene(Alleys, row - 30f, ItemType.None, (-60f, 0f));
            var offset = 0f;
            Assert.IsTrue(Rival(Alleys).Fetch(sim, in sim.Rider(0), -1, ref offset));
            Assert.AreEqual(nearest, line + offset, 1f);
        }

        [Test]
        public void Boxes_AreLeft_WhenThereIsNoUse()
        {
            var row = Alleys.ItemBoxes.Last().S;
            bool Goes(RaceSimulation sim, RivalPerks rival = null, int taking = -1)
            {
                var offset = 0f;
                return (rival ?? Rival(sim.Config.Track)).Fetch(sim, in sim.Rider(0), taking, ref offset);
            }
            Assert.IsFalse(Goes(Scene(Alleys, row - 30f, ItemType.Slick, (-60f, 0f))), "hands full");
            Assert.IsFalse(Goes(Scene(Alleys, row - 45f, ItemType.None, (-60f, 0f))), "too far");
            Assert.IsFalse(Goes(Scene(Alleys, row + 5f, ItemType.None, (-60f, 0f))), "behind");
            Assert.IsFalse(Goes(Scene(Alleys, row - 30f, ItemType.None, (-60f, 0f)), Rival(Alleys, Sure(box: 0f))), "not minded to");
            var barred = With(Alleys, new[] { TrackObstacle.Slider(row - 10f, 0f, 3.5f, 6f, 0f) });
            Assert.IsFalse(Goes(Scene(barred, row - 30f, ItemType.None, (-60f, 0f))), "a barrier first");
        }

        [TestCase("alleys")]
        [TestCase("neon-city")]
        public void Boxes_AreNotFetchedThroughABarrel(string id)
        {
            var track = TrackLibrary.All.Single(t => t.Id == id);
            var keep = TuningSet.Street().RiderHalfWidth;
            var fetched = 0;
            foreach (var row in track.ItemBoxes.Select(b => b.S).Distinct())
                for (var from = row - 39f; from < row - 2f; from += 3f)
                {
                    var sim = Scene(track, from, ItemType.None, (-60f, 0f));
                    for (var lateral = -5f; lateral <= 5f; lateral += 1f)
                    {
                        Place(sim, 0, from, lateral);
                        var offset = 0f;
                        if (!Rival(track).Fetch(sim, in sim.Rider(0), -1, ref offset)) continue;
                        fetched++;
                        foreach (var o in track.Obstacles.Where(o => !o.IsTimed && !o.IsFlat && o.S > from && o.S < row))
                        {
                            var line = LineAt(track, from, o.S) + offset;
                            Assert.IsTrue(MathF.Max(lateral, line) < o.Lateral - o.HalfWidth - keep
                                || MathF.Min(lateral, line) > o.Lateral + o.HalfWidth + keep,
                                $"from {from}, {lateral} to {line}, past what stands at {o.S}, {o.Lateral}");
                        }
                    }
                }
            Assert.Greater(fetched, 50, "and it does still fetch them");
        }

        [Test]
        public void Boxes_AreDrawnForOnceARow()
        {
            var row = Alleys.ItemBoxes.Last().S;
            var sim = Scene(Alleys, row - 38f, ItemType.None, (-60f, 0f));
            var went = 0;
            for (uint seed = 1; seed <= 200; seed++)
            {
                var rival = Rival(Alleys, Sure(box: 0.5f), seed * 7919u);
                var answers = new HashSet<bool>();
                for (var look = 0; look < 10; look++)
                {
                    var offset = 0f;
                    answers.Add(rival.Fetch(sim, in sim.Rider(0), -1, ref offset));
                }
                Assert.AreEqual(1, answers.Count, "it doesn't change its mind");
                if (answers.Single()) went++;
            }
            Assert.That(went, Is.InRange(75, 125));
        }

        // Slicks

        /// <summary>A slick dropped at a place on the rival's line, so long ago.</summary>
        static RaceSimulation WithSlick(float at, float lateral, float seconds)
        {
            var sim = Scene(Alleys, Straight, ItemType.None, (-60f, 0f));
            Place(sim, 1, at + 2f, lateral);
            sim.EditRider(1).HeldItem = ItemType.Slick;
            var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            inputs[1].UseItem = true;
            sim.Step(inputs);
            inputs[1].UseItem = false;
            for (var t = 0f; t < seconds; t += SimConstants.Dt) sim.Step(inputs);
            Assert.AreEqual(1, sim.Items.Hazards.Count);
            Place(sim, 0, Straight, 0f);
            Place(sim, 1, Straight - 60f, 0f);
            return sim;
        }

        [Test]
        public void Slick_InTheWay_IsPassed()
        {
            var line = LineAt(Alleys, Straight, Straight + 20f);
            var sim = WithSlick(Straight + 20f, line, 0.5f);
            var slick = sim.Items.Hazards[0];
            var offset = 0f;
            Assert.IsTrue(Rival(Alleys).Avoid(sim, in sim.Rider(0), -1, ref offset));
            Assert.Greater(MathF.Abs(LineAt(Alleys, Straight, slick.S) + offset - slick.Lateral), TuningSet.Street().PickupRadius + 0.3f);
            Assert.Less(MathF.Abs(offset), 4f, "and no further than it must");
        }

        [Test]
        public void Slick_IsIgnored_WhenNewOrAsideOrUnseen()
        {
            bool Avoids(RaceSimulation sim, RivalProfile profile)
            {
                var offset = 0f;
                return Rival(Alleys, profile).Avoid(sim, in sim.Rider(0), -1, ref offset);
            }
            var line = LineAt(Alleys, Straight, Straight + 20f);
            Assert.IsFalse(Avoids(WithSlick(Straight + 20f, line, 0.1f), Sure(reaction: 0.3f)), "only just there");
            Assert.IsTrue(Avoids(WithSlick(Straight + 20f, line, 0.4f), Sure(reaction: 0.3f)));
            Assert.IsFalse(Avoids(WithSlick(Straight + 20f, line, 0.4f), Sure(sight: 0f)), "didn't see it");
            Assert.IsFalse(Avoids(WithSlick(Straight + 20f, line > 0f ? line - 5f : line + 5f, 0.4f), Sure()), "not in the way");
            Assert.IsFalse(Avoids(WithSlick(Straight + 34f, line, 0.4f), Sure()), "too far");
        }

        // The brain as a whole

        [Test]
        public void Brain_UsesAPerk_ButNotWhileDownOrBeforeOrAfterTheRace()
        {
            RivalBrain Brain() => new RivalBrain(0, Sure(), 1, RouteOf(Alleys));
            bool Presses(RaceSimulation sim)
            {
                var brain = Brain();
                for (var i = 0; i < 20; i++) if (brain.Think(sim).UseItem) return true;
                return false;
            }
            Assert.IsTrue(Presses(Scene(Alleys, Straight, ItemType.Shockwave, (5f, 1f))));

            var down = Scene(Alleys, Straight, ItemType.Shockwave, (5f, 1f));
            down.EditRider(0).CrashTimer = 1f;
            Assert.IsFalse(Presses(down));

            var finished = Scene(Alleys, Straight, ItemType.Shockwave, (5f, 1f));
            finished.EditRider(0).FinishTick = 1;
            Assert.IsFalse(Presses(finished));

            var waiting = new RaceSimulation(RaceHarness.Config(2, tuning: TuningSet.Street(), track: Alleys));
            waiting.EditRider(0).HeldItem = ItemType.Shield;
            Assert.IsFalse(Presses(waiting));
        }

        [TestCase("alleys", BotDifficulty.Hard, 6725)]
        [TestCase("alleys", BotDifficulty.Easy, 7792)]
        [TestCase("neon-city", BotDifficulty.Hard, 9569)]
        [TestCase("neon-city", BotDifficulty.Normal, 10122)]
        public void Alone_ItRidesAsItDidWithoutPerks(string id, BotDifficulty d, int finishTick)
        {
            // Unity's ticks: another runtime rounds a little differently.
            var track = TrackLibrary.All.Single(t => t.Id == id);
            var tuning = TuningSet.Street();
            var sim = new RaceSimulation(RaceHarness.Config(1, RaceMode.TimeAttack, track, 1, tuning));
            var brain = new RivalBrain(0, RivalProfile.For(d), 7919u, new RivalRoute(track, tuning));
            var inputs = new RiderInput[1];
            for (var i = 0; i < 60 * 300 && sim.Phase != RacePhase.Finished; i++)
            {
                inputs[0] = brain.Think(sim);
                sim.Step(inputs);
            }
            Assert.AreEqual(finishTick, sim.Rider(0).FinishTick);
        }

        [Test]
        public void Think_AllocatesNothing_WithPerksAbout()
        {
            var sim = WithSlick(Straight + 20f, LineAt(Alleys, Straight, Straight + 20f), 0.5f);
            sim.EditRider(0).HeldItem = ItemType.Shield;
            var brain = new RivalBrain(0, Sure(), 1, RouteOf(Alleys));
            TestDelegate think = () =>
            {
                for (var i = 0; i < 30; i++) brain.Think(sim);
            };
            think();
            Assert.That(think, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
