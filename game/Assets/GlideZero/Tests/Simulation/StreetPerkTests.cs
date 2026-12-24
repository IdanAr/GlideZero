using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The five perks by the street rules: they shove and unbalance, and never throw anyone off by themselves.</summary>
    public class StreetPerkTests
    {
        const float S = 60f;
        const float Windup = 0.5f;

        readonly List<SimEvent> _seen = new List<SimEvent>();
        RiderInput[] _inputs;
        TuningSet _t;

        [SetUp]
        public void SetUp()
        {
            _seen.Clear();
            _t = TuningSet.Street();
        }

        /// <summary>Riders on the oval's first straight, each so many metres past S and across, the first with a perk in hand.</summary>
        RaceSimulation Race(ItemType held, params (float along, float across)[] at)
        {
            var sim = new RaceSimulation(RaceHarness.Config(at.Length, tuning: _t, track: TrackFixtures.TestOval(withShortcut: true)));
            _inputs = new RiderInput[at.Length];
            for (var i = 0; i < at.Length; i++) _inputs[i] = RiderInput.Neutral;
            while (sim.Phase == RacePhase.Countdown) sim.Step(_inputs);
            for (var i = 0; i < at.Length; i++) Place(sim, i, S + at[i].along, at[i].across);
            sim.EditRider(0).HeldItem = held;
            // The order they are in counts from the end of a tick.
            Step(sim);
            _seen.Clear();
            return sim;
        }

        static void Place(RaceSimulation sim, int i, float s, float lateral)
        {
            ref var r = ref sim.EditRider(i);
            r.S = s;
            r.Progress = s;
            r.Lateral = lateral;
            r.Speed = 20f;
            r.Heading = 0f;
            r.LateralVelocity = 0f;
        }

        void Step(RaceSimulation sim, params int[] pressing)
        {
            for (var i = 0; i < _inputs.Length; i++) _inputs[i].UseItem = pressing.Contains(i);
            sim.Step(_inputs);
            _seen.AddRange(sim.EventsThisTick);
        }

        void Run(RaceSimulation sim, float seconds)
        {
            var ticks = (int)MathF.Round(seconds * SimConstants.TickRate);
            for (var i = 0; i < ticks; i++) Step(sim);
        }

        /// <summary>Until this event, or a failure after so many seconds.</summary>
        void RunUntil(RaceSimulation sim, SimEventType type, float seconds = 3f)
        {
            for (var i = 0; i < seconds * 60f; i++)
            {
                Step(sim);
                if (_seen.Any(e => e.Type == type)) return;
            }
            Assert.Fail($"no {type}: {string.Join(", ", _seen.Select(e => $"{e.Type} {e.Rider}"))}");
        }

        int Count(SimEventType type, int rider) => _seen.Count(e => e.Type == type && e.Rider == rider);
        bool Hit(int rider) => _seen.Any(e => e.Type == SimEventType.Stumbled && e.Rider == rider && e.Value == (int)ItemType.Shockwave);

        /// <summary>The tests that ask what a hit does want one.</summary>
        void AlwaysHits() => _t.LightningHitChance = 1f;

        // Old Sky Park. The ticks are Unity's: another runtime rounds a little differently.

        [TestCase(1u, new[] { 7314, 7458, 7428, 7400, 7518, 7366 })]
        [TestCase(2u, new[] { 7284, 7348, 7382, 7367, 7353, 7446 })]
        [TestCase(3u, new[] { 7456, 7471, 7393, 7418, 7416, 7262 })]
        public void SkyPark_RacesAsBefore(uint seed, int[] ticks)
        {
            var config = RaceHarness.Config(6, track: TrackLibrary.SkyPark(), seed: seed);
            foreach (var rider in config.Riders) rider.IsBot = true;
            var sim = new RaceSimulation(config);
            var bots = new BotController(config);
            var inputs = new RiderInput[6];
            while (sim.Phase != RacePhase.Finished)
            {
                bots.FillInputs(sim, inputs);
                sim.Step(inputs);
            }
            CollectionAssert.AreEqual(ticks, Enumerable.Range(0, 6).Select(i => sim.Rider(i).FinishTick).ToArray(),
                string.Join(", ", Enumerable.Range(0, 6).Select(i => sim.Rider(i).FinishTick)));
        }

        // Shockwave

        [Test]
        public void Shockwave_GivesHalfASecondOfWarning_AndGoesOffWhereItsUserIsThen()
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 3f));
            var used = sim.Rider(0).S;
            Step(sim, 0);
            Assert.AreEqual(1, Count(SimEventType.ItemUsed, 0));
            Assert.AreEqual(ItemType.None, sim.Rider(0).HeldItem);
            Run(sim, Windup - 2f / 60f);
            Assert.Greater(sim.Rider(0).ShockwaveTimer, 0f);
            Assert.Zero(Count(SimEventType.ShockwaveFired, 0));
            Run(sim, 3f / 60f);
            Assert.AreEqual(1, Count(SimEventType.ShockwaveFired, 0));
            Assert.Zero(sim.Rider(0).ShockwaveTimer);
            Assert.IsTrue(Hit(1));
            Assert.Greater(sim.Rider(0).S, used + 8f, "it moved on meanwhile");
        }

        [TestCase(9f, 0.9f, true)]
        [TestCase(-9f, 0.9f, true)]
        [TestCase(11f, 0.9f, false)]
        [TestCase(-11f, 0.9f, false)]
        [TestCase(0f, 6f, true)]
        public void Shockwave_ReachesTenMetres(float along, float across, bool reached)
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (along, across));
            Step(sim, 0);
            RunUntil(sim, SimEventType.ShockwaveFired);
            Assert.AreEqual(reached, Hit(1));
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void Shockwave_ShovesAwayFromItsUser(float side)
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 3f * side));
            Step(sim, 0);
            RunUntil(sim, SimEventType.ShockwaveFired);
            var r = sim.Rider(1);
            Assert.AreEqual(0.4f, r.StumbleTimer, 0.02f);
            Assert.AreEqual(0.6f, r.ShovedTimer, 0.02f);
            Assert.AreEqual(5f * side, r.LateralVelocity, 0.05f);
            Assert.AreEqual(2f, r.PerkProtection, 0.02f);
            Assert.AreEqual(20f, sim.Rider(0).Speed, 4f, "its user rides on");
            Assert.IsFalse(Hit(0));
        }

        [TestCase(4f)]
        [TestCase(-4f)]
        public void Shockwave_RiderRightAhead_GoesWhereThereIsRoom(float lane)
        {
            var sim = Race(ItemType.Shockwave, (0f, lane), (6f, lane));
            Step(sim, 0);
            RunUntil(sim, SimEventType.ShockwaveFired);
            Assert.Less(sim.Rider(1).LateralVelocity * lane, 0f);
        }

        [Test]
        public void Shockwave_FellsNobodyInTheMiddle_ButAWallMay()
        {
            var middle = Race(ItemType.Shockwave, (0f, -2f), (4f, 0f));
            Step(middle, 0);
            Run(middle, 2f);
            Assert.IsTrue(Hit(1));
            Assert.Zero(Count(SimEventType.Fell, 1));

            _seen.Clear();
            var wall = Race(ItemType.Shockwave, (0f, 2f), (4f, 6f));
            Step(wall, 0);
            Run(wall, 2f);
            Assert.AreEqual(1, Count(SimEventType.Fell, 1));
        }

        [Test]
        public void Shockwave_IsLost_WhenItsUserFallsFirst()
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 3f));
            Step(sim, 0);
            sim.EditRider(0).CrashTimer = 1f;
            Run(sim, 1f);
            Assert.Zero(Count(SimEventType.ShockwaveFired, 0));
            Assert.Zero(sim.Rider(0).ShockwaveTimer);
            Assert.IsFalse(Hit(1));
        }

        delegate void Change(ref RiderState r);

        static readonly Dictionary<string, Change> Safe = new Dictionary<string, Change>
        {
            ["just up again"] = (ref RiderState r) => r.FallProtection = 1.5f,
            ["hit by a perk"] = (ref RiderState r) => r.PerkProtection = 1.5f,
            ["down"] = (ref RiderState r) => r.CrashTimer = 0.9f,
            ["respawning"] = (ref RiderState r) => r.RespawnTimer = 0.9f,
            ["finished"] = (ref RiderState r) => r.FinishTick = 1,
        };

        static IEnumerable<string> SafeOnes => Safe.Keys;

        static readonly string[] Busy = { "in the air", "shoved", "on another road" };

        static void MakeBusy(ref RiderState r, string how)
        {
            switch (how)
            {
                case "in the air":
                    r.Airborne = true;
                    r.Height = 6f;
                    break;
                case "shoved":
                    r.ShovedTimer = 0.9f;
                    break;
                case "on another road":
                    r.PathId = 1;
                    r.S = 5f;
                    break;
            }
        }

        [TestCaseSource(nameof(SafeOnes))]
        public void Shockwave_LeavesAlone(string who)
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 3f));
            Step(sim, 0);
            Safe[who](ref sim.EditRider(1));
            Run(sim, Windup + 0.05f);
            Assert.AreEqual(1, Count(SimEventType.ShockwaveFired, 0));
            Assert.IsFalse(Hit(1));
        }

        /// <summary>Every way of going down, not only a hit: none may be struck the moment they are up.</summary>
        [TestCase(SimEventType.Crashed)]
        [TestCase(SimEventType.FellOff)]
        public void JustUpAgain_PerksKeepOff(SimEventType how)
        {
            var sim = Race(ItemType.None, (0f, 0f), (40f, 0f));
            ref var r = ref sim.EditRider(1);
            if (how == SimEventType.Crashed)
            {
                r.Airborne = true;
                r.Height += 1f;
                r.Trick = new TrickAttempt { Slot = 0, Duration = 9f };
            }
            else OntoTheShortcut(sim, 1, 0.3f, 9f);
            RunUntil(sim, how);
            while (sim.Rider(1).IsIncapacitated) Step(sim);
            Assert.IsTrue(sim.Rider(1).IsSafeFromPerks, "up again");
            Run(sim, 1.4f);
            Assert.IsTrue(sim.Rider(1).IsSafeFromPerks, "1.4 s later");
            Run(sim, 0.2f);
            Assert.IsFalse(sim.Rider(1).IsSafeFromPerks, "1.6 s later");
        }

        static void OntoTheShortcut(RaceSimulation sim, int rider, float share, float lateral)
        {
            var track = sim.Config.Track;
            ref var r = ref sim.EditRider(rider);
            r.PathId = 1;
            r.S = share * track.Shortcuts[0].Path.Length;
            r.Lateral = lateral;
            r.Height = track.GroundHeight(1, r.S);
        }

        /// <summary>There is no wall there to do the rest: over the edge would be the wave's own doing.</summary>
        [Test]
        public void Shockwave_OnAnOpenShortcut_ShakesButPushesNobodyOff()
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 0f));
            var edge = sim.Config.Track.Shortcuts[0].Path.Sample(0.3f * sim.Config.Track.Shortcuts[0].Path.Length).HalfWidth;
            OntoTheShortcut(sim, 0, 0.25f, 0f);
            OntoTheShortcut(sim, 1, 0.3f, edge - 1f);
            Step(sim, 0);
            Run(sim, Windup + 1f);
            Assert.IsTrue(Hit(1), "shaken");
            Assert.Zero(Count(SimEventType.FellOff, 1));
        }

        [TestCaseSource(nameof(Busy))]
        public void Shockwave_LeavesAloneWhoIs(string how)
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 3f));
            Step(sim, 0);
            MakeBusy(ref sim.EditRider(1), how);
            Run(sim, Windup + 0.05f);
            Assert.AreEqual(1, Count(SimEventType.ShockwaveFired, 0));
            Assert.IsFalse(Hit(1));
        }

        [Test]
        public void Shockwave_EndsADrift_AndSaysSo()
        {
            var sim = Race(ItemType.Shockwave, (0f, 0f), (4f, 3f));
            Step(sim, 0);
            Run(sim, Windup - 3f / 60f);
            ref var r = ref sim.EditRider(1);
            r.DriftSide = 1;
            _inputs[1].Steer = 1f;
            RunUntil(sim, SimEventType.ShockwaveFired);
            Assert.Zero(sim.Rider(1).DriftSide);
            Assert.AreEqual(1, Count(SimEventType.DriftEnded, 1));
        }

        [Test]
        public void TwoShockwavesAtOnce_ShoveOnce()
        {
            var sim = Race(ItemType.Shockwave, (0f, -3f), (4f, 0f), (0f, 3f));
            sim.EditRider(2).HeldItem = ItemType.Shockwave;
            Step(sim, 0, 2);
            Run(sim, 1f);
            Assert.AreEqual(1, _seen.Count(e => e.Type == SimEventType.Stumbled && e.Rider == 1));
        }

        // Slick

        [Test]
        public void Slick_SlowsAndUnbalances_ButFellsNobody()
        {
            var sim = Race(ItemType.Slick, (0f, 0f), (-18f, 0f));
            Step(sim, 0);
            var before = 0f;
            for (var i = 0; i < 180 && Count(SimEventType.SpunOut, 1) == 0; i++)
            {
                before = sim.Rider(1).Speed;
                Step(sim);
            }
            Assert.AreEqual(1, Count(SimEventType.SpunOut, 1));
            var r = sim.Rider(1);
            Assert.AreEqual(before * 0.65f, r.Speed, 0.3f);
            Assert.AreEqual(0.4f, r.StumbleTimer, 0.02f);
            Assert.Zero(r.SpinTimer);
            Assert.AreEqual(2f, r.PerkProtection, 0.02f);
            Assert.IsEmpty(sim.Items.Hazards);
            Run(sim, 1.5f);
            Assert.Zero(Count(SimEventType.Fell, 1));
        }

        [Test]
        public void Slick_IsHarmlessAtFirst()
        {
            // Four metres behind: over it long before 0.6 s are gone.
            var sim = Race(ItemType.Slick, (0f, 0f), (-6f, 0f));
            Step(sim, 0);
            Run(sim, 1f);
            Assert.Zero(Count(SimEventType.SpunOut, 1));
            Assert.AreEqual(1, sim.Items.Hazards.Count, "and it still lies there");
        }

        [TestCaseSource(nameof(SafeOnes))]
        public void Slick_LeavesAlone(string who)
        {
            var sim = Race(ItemType.Slick, (0f, 0f), (-40f, 0f));
            Step(sim, 0);
            Run(sim, 0.7f);
            ref var r = ref sim.EditRider(1);
            r.S = sim.Items.Hazards[0].S;
            Safe[who](ref r);
            Step(sim);
            Assert.Zero(Count(SimEventType.SpunOut, 1));
            Assert.AreEqual(1, sim.Items.Hazards.Count);
        }

        [Test]
        public void Slick_UnderAShovedRider_DoesNothing()
        {
            var sim = Race(ItemType.Slick, (0f, 0f), (-40f, 0f));
            Step(sim, 0);
            Run(sim, 0.7f);
            ref var r = ref sim.EditRider(1);
            r.S = sim.Items.Hazards[0].S;
            r.ShovedTimer = 0.5f;
            Step(sim);
            Assert.Zero(Count(SimEventType.SpunOut, 1));
        }

        // Shield and boost

        [Test]
        public void Shield_LastsEightSeconds()
        {
            var sim = Race(ItemType.Shield, (0f, 0f), (-30f, 0f));
            Step(sim, 0);
            Assert.IsTrue(sim.Rider(0).ShieldUp);
            Assert.AreEqual(8f, sim.Rider(0).ShieldTimer, 0.02f);
        }

        [Test]
        public void Shield_StopsOnePerk_AndKeepsOthersOffForAWhile()
        {
            var sim = Race(ItemType.Shockwave, (0f, -3f), (4f, 0f), (0f, 3f));
            sim.EditRider(2).HeldItem = ItemType.Shockwave;
            ref var r = ref sim.EditRider(1);
            r.ShieldUp = true;
            r.ShieldTimer = 5f;
            Step(sim, 0, 2);
            Run(sim, 1f);
            Assert.AreEqual(1, Count(SimEventType.ShieldBlocked, 1));
            Assert.IsFalse(sim.Rider(1).ShieldUp);
            Assert.IsFalse(Hit(1));
            Assert.AreEqual(1.5f, sim.Rider(1).PerkProtection, 0.1f);
        }

        [Test]
        public void Boost_LastsTwoSeconds()
        {
            var sim = Race(ItemType.Boost, (0f, 0f), (-30f, 0f));
            Step(sim, 0);
            Assert.AreEqual(2f, sim.Rider(0).BoostActiveTimer, 0.02f);
            Assert.AreEqual(1.5f, new TuningSet().BoostItemSeconds, "Sky Park keeps its own");
        }

        // Lightning ball

        [Test]
        public void Lightning_GoesForTheRiderOnePlaceAhead()
        {
            AlwaysHits();
            // Rider 0 is fifth of six, rider 3 is fourth.
            var sim = Race(ItemType.Lightning, (0f, 0f), (30f, 0f), (24f, 4f), (12f, -4f), (18f, 4f), (-10f, 0f));
            Step(sim, 0);
            Assert.AreEqual(1, sim.Items.Balls.Count);
            Assert.AreEqual(3, sim.Items.Balls[0].Target);
            RunUntil(sim, SimEventType.LightningHit);
            Assert.AreEqual(1, Count(SimEventType.LightningHit, 3));
            Assert.AreEqual(0, _seen.Single(e => e.Type == SimEventType.LightningHit).Other);
            Assert.IsEmpty(sim.Items.Balls);
        }

        [TestCase(10f, 0.5f)]
        [TestCase(80f, 1f)]
        [TestCase(400f, 1.5f)]
        public void Lightning_TakesLongerFromFurther(float metres, float seconds)
        {
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f));
            sim.EditRider(1).Progress = sim.Rider(0).Progress + metres;
            Step(sim, 0);
            Assert.AreEqual(seconds, sim.Items.Balls[0].Flight, 0.02f);
        }

        [Test]
        public void Lightning_HalvesTheSpeed_ButFellsNobody()
        {
            AlwaysHits();
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f));
            Step(sim, 0);
            var before = 0f;
            for (var i = 0; i < 180 && Count(SimEventType.LightningHit, 1) == 0; i++)
            {
                before = sim.Rider(1).Speed;
                Step(sim);
            }
            Assert.AreEqual(1, Count(SimEventType.LightningHit, 1));
            var r = sim.Rider(1);
            Assert.AreEqual(before * 0.5f, r.Speed, 0.3f);
            Assert.AreEqual(0.4f, r.StumbleTimer, 0.02f);
            Assert.AreEqual(2f, r.PerkProtection, 0.02f);
            Run(sim, 2f);
            Assert.Zero(Count(SimEventType.Fell, 1));
        }

        [Test]
        public void Lightning_HitsThreeTimesOutOfFour()
        {
            const int throws = 4000;
            var perks = new ItemSystem(TrackFixtures.TestOval(), _t, true);
            var rng = new SimRandom(5);
            var events = new List<(ItemHit hit, int rider, int other, ItemType item)>();
            var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            var hits = 0;
            for (var i = 0; i < throws; i++)
            {
                events.Clear();
                var riders = new[]
                {
                    new RiderState { S = 40f, Progress = 40f, Speed = 20f, FinishTick = -1, Trick = TrickAttempt.None },
                    new RiderState { S = 20f, Progress = 20f, Speed = 20f, FinishTick = -1, Trick = TrickAttempt.None, HeldItem = ItemType.Lightning },
                };
                inputs[1].UseItem = true;
                for (var n = 0; n < 60; n++)
                {
                    perks.Step(riders, inputs, new[] { 0, 1 }, ref rng, SimConstants.Dt, events);
                    inputs[1].UseItem = false;
                }
                var hit = events.Count(e => e.hit == ItemHit.LightningHit);
                Assert.AreEqual(1, hit + events.Count(e => e.hit == ItemHit.LightningMissed));
                Assert.AreEqual(hit == 1, riders[0].Speed < 11f, "a miss changes nothing");
                Assert.AreEqual(hit == 1, riders[0].PerkProtection > 0f);
                hits += hit;
            }
            Assert.That(hits / (float)throws, Is.InRange(0.73f, 0.77f));
        }

        [Test]
        public void Lightning_StaysInTheLeadersHand()
        {
            var sim = Race(ItemType.Lightning, (0f, 0f), (-20f, 0f));
            Step(sim, 0);
            Assert.AreEqual(ItemType.Lightning, sim.Rider(0).HeldItem);
            Assert.IsEmpty(sim.Items.Balls);
            Assert.Zero(Count(SimEventType.ItemUsed, 0));
        }

        [Test]
        public void Lightning_StaysInHand_WhenAllAheadHaveFinished()
        {
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f));
            sim.EditRider(1).FinishTick = 1;
            Step(sim);
            Step(sim, 0);
            Assert.AreEqual(ItemType.Lightning, sim.Rider(0).HeldItem);
        }

        [Test]
        public void Lightning_AShieldStopsIt()
        {
            AlwaysHits();
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f));
            Step(sim, 0);
            ref var r = ref sim.EditRider(1);
            r.ShieldUp = true;
            r.ShieldTimer = 5f;
            RunUntil(sim, SimEventType.ShieldBlocked);
            Assert.IsFalse(sim.Rider(1).ShieldUp);
            Assert.Zero(Count(SimEventType.LightningHit, 1));
            Assert.Zero(sim.Rider(1).StumbleTimer);
        }

        [TestCaseSource(nameof(SafeOnes))]
        public void Lightning_DoesNothingTo(string who)
        {
            AlwaysHits();
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f));
            Step(sim, 0);
            Safe[who](ref sim.EditRider(1));
            RunUntil(sim, SimEventType.LightningMissed);
            Assert.Zero(Count(SimEventType.LightningHit, 1));
            Assert.IsEmpty(sim.Items.Balls);
        }

        [TestCase("in the air")]
        [TestCase("shoved")]
        public void Lightning_WaitsForWhoeverIs(string how)
        {
            AlwaysHits();
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f));
            Step(sim, 0);
            MakeBusy(ref sim.EditRider(1), how);
            Run(sim, 0.7f);
            Assert.AreEqual(1, sim.Items.Balls.Count, "it hangs over them");
            Assert.Zero(Count(SimEventType.LightningHit, 1));
            RunUntil(sim, SimEventType.LightningHit);
            Assert.IsFalse(sim.Rider(1).Airborne);
        }

        [Test]
        public void Lightning_FollowsOntoAnotherRoad_AndIgnoresWhoOvertakes()
        {
            AlwaysHits();
            var sim = Race(ItemType.Lightning, (0f, 0f), (20f, 0f), (-10f, 4f));
            Step(sim, 0);
            MakeBusy(ref sim.EditRider(1), "on another road");
            // Its user falls behind and somebody else passes both: it still knows its target.
            sim.EditRider(0).CrashTimer = 1f;
            sim.EditRider(2).Progress += 200f;
            RunUntil(sim, SimEventType.LightningHit);
            Assert.AreEqual(1, Count(SimEventType.LightningHit, 1));
        }

        // Who gets what

        [TestCase(1, 20, 40, 40, 0, 0)]
        [TestCase(2, 20, 35, 30, 0, 15)]
        [TestCase(3, 20, 20, 20, 20, 20)]
        [TestCase(4, 20, 20, 20, 20, 20)]
        [TestCase(5, 25, 10, 10, 30, 25)]
        [TestCase(6, 25, 10, 10, 30, 25)]
        public void Street_ChancesFollowThePlace(int place, int shockwave, int slick, int shield, int boost, int lightning)
        {
            const int draws = 10000;
            var expected = new[] { 0, shockwave, slick, shield, boost, lightning };
            var counts = new int[6];
            var rng = new SimRandom(99);
            for (var i = 0; i < draws; i++) counts[(int)ItemTable.PickStreet(place, 6, ref rng)]++;
            for (var i = 0; i < 6; i++) Assert.AreEqual(expected[i], counts[i] * 100f / draws, expected[i] == 0 ? 0f : 2f, ((ItemType)i).ToString());
        }

        [Test]
        public void SkyParkBoxes_NeverGiveLightning()
        {
            var rng = new SimRandom(3);
            for (var i = 0; i < 6000; i++) Assert.AreNotEqual(ItemType.Lightning, ItemTable.Pick(1 + i % 6, 6, ref rng));
        }

        // The button

        [Test]
        public void Button_WithEmptyHandsOrDown_ChangesNothing()
        {
            var sim = Race(ItemType.None, (0f, 0f), (20f, 0f));
            Step(sim, 0);
            Assert.IsEmpty(_seen);

            sim.EditRider(0).HeldItem = ItemType.Boost;
            sim.EditRider(0).CrashTimer = 0.5f;
            Step(sim, 0);
            Assert.AreEqual(ItemType.Boost, sim.Rider(0).HeldItem, "kept for later");
        }

        [TestCase(ItemType.Shockwave)]
        [TestCase(ItemType.Slick)]
        [TestCase(ItemType.Lightning)]
        public void Button_AfterTheFinish_DoesNothing(ItemType held)
        {
            var sim = Race(held, (0f, 0f), (20f, 0f));
            sim.EditRider(0).FinishTick = 1;
            Step(sim, 0);
            Assert.Zero(Count(SimEventType.ItemUsed, 0));
        }

        [Test]
        public void Button_InTheTickOfAPickup_LosesNothing()
        {
            var track = TrackFixtures.TestOval(withItemBoxes: true);
            var sim = new RaceSimulation(RaceHarness.Config(2, tuning: _t, track: track));
            _inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            while (sim.Phase == RacePhase.Countdown) sim.Step(_inputs);
            Place(sim, 0, 45f, 0f);
            var picked = false;
            for (var i = 0; i < 60 && !picked; i++)
            {
                Step(sim, 0);
                picked = Count(SimEventType.ItemPicked, 0) == 1;
            }
            Assert.IsTrue(picked);
            Assert.AreNotEqual(ItemType.None, sim.Rider(0).HeldItem);
        }

        [Test]
        public void FinishedRiders_TakeNoBoxes()
        {
            var sim = new RaceSimulation(RaceHarness.Config(2, tuning: _t, track: TrackFixtures.TestOval(withItemBoxes: true)));
            _inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
            while (sim.Phase == RacePhase.Countdown) sim.Step(_inputs);
            Place(sim, 0, 45f, 0f);
            sim.EditRider(0).FinishTick = 1;
            Run(sim, 0.5f);
            Assert.Zero(Count(SimEventType.ItemPicked, 0));
        }

        // Replays and memory

        [Test]
        public void Hash_KnowsTheNewNumbers()
        {
            ulong With(Change change)
            {
                var sim = Race(ItemType.None, (0f, 0f), (20f, 0f));
                change(ref sim.EditRider(0));
                return sim.ComputeHash();
            }
            var plain = With((ref RiderState r) => { });
            Assert.AreNotEqual(plain, With((ref RiderState r) => r.ShockwaveTimer = 0.3f));
            Assert.AreNotEqual(plain, With((ref RiderState r) => r.PerkProtection = 0.3f));

            ulong Balls(float metres)
            {
                var items = new ItemSystem(TrackFixtures.TestOval(), _t, true);
                var riders = new[]
                {
                    new RiderState { S = 40f, Progress = metres, FinishTick = -1, Trick = TrickAttempt.None },
                    new RiderState { S = 20f, FinishTick = -1, Trick = TrickAttempt.None, HeldItem = metres > 0f ? ItemType.Lightning : ItemType.None },
                };
                var inputs = new[] { RiderInput.Neutral, RiderInput.Neutral };
                inputs[1].UseItem = true;
                var rng = new SimRandom(1);
                items.Step(riders, inputs, new[] { 0, 1 }, ref rng, SimConstants.Dt, new List<(ItemHit, int, int, ItemType)>());
                var hash = default(StateHash);
                items.AddToHash(ref hash);
                return hash.Value;
            }
            Assert.AreNotEqual(Balls(0f), Balls(20f), "a ball in the air");
            Assert.AreNotEqual(Balls(20f), Balls(100f), "how far it has to go");
        }

        [Test]
        public void AllFive_AllocateNothing()
        {
            AlwaysHits();
            var items = new ItemSystem(TrackFixtures.TestOval(), _t, true);
            var riders = new RiderState[6];
            var inputs = new RiderInput[6];
            var rng = new SimRandom(1);
            var events = new List<(ItemHit hit, int rider, int other, ItemType item)>(256);
            var standings = new[] { 0, 1, 2, 3, 4, 5 };
            void Deal()
            {
                for (var i = 0; i < 6; i++)
                {
                    riders[i] = new RiderState
                    {
                        S = 80f - i * 3f, Progress = 80f - i * 3f, Lateral = i - 3f, Speed = 20f, FinishTick = -1,
                        Trick = TrickAttempt.None, HeldItem = i == 0 ? ItemType.Slick : (ItemType)i,
                    };
                    inputs[i] = RiderInput.Neutral;
                    inputs[i].UseItem = true;
                }
            }
            void Play()
            {
                for (var n = 0; n < 60; n++)
                {
                    items.Step(riders, inputs, standings, ref rng, SimConstants.Dt, events);
                    for (var i = 0; i < 6; i++) inputs[i].UseItem = false;
                }
            }
            // The first pass lets the runtime set itself up.
            Deal();
            Play();
            Assert.IsTrue(events.Any(e => e.hit == ItemHit.LightningHit || e.hit == ItemHit.LightningMissed)
                && events.Any(e => e.hit == ItemHit.ShockwaveFired));
            events.Clear();
            Deal();
            TestDelegate play = Play;
            Assert.That(play, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
