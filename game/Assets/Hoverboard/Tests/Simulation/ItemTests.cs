using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace Hoverboard.Simulation.Tests
{
    public class ItemTests
    {
        const float Dt = 1f / 60f;
        const float BoxS = 50f;

        TuningSet _t;
        TrackDefinition _oval;
        ItemSystem _items;
        SimRandom _rng;
        RiderState[] _riders;
        RiderInput[] _inputs;
        int[] _standings;
        List<(ItemHit hit, int rider, int other, ItemType item)> _events;

        [SetUp]
        public void SetUp()
        {
            _t = new TuningSet();
            _oval = TrackFixtures.TestOval(withShortcut: true, withItemBoxes: true);
            _items = new ItemSystem(_oval, _t, enabled: true);
            _rng = new SimRandom(1234);
            _events = new List<(ItemHit hit, int rider, int other, ItemType item)>();
        }

        static RiderState At(float s, float lateral = 0f, ItemType held = ItemType.None) => new RiderState
        {
            S = s,
            Lateral = lateral,
            Speed = 20f,
            HeldItem = held,
            FinishTick = -1,
            Trick = TrickAttempt.None,
        };

        void Riders(params RiderState[] riders)
        {
            _riders = riders;
            _inputs = new RiderInput[riders.Length];
            _standings = new int[riders.Length];
            for (var i = 0; i < riders.Length; i++)
            {
                _inputs[i] = RiderInput.Neutral;
                _standings[i] = i;
            }
        }

        /// <summary>One tick, with a new item press from each rider named.</summary>
        void Step(params int[] pressing)
        {
            for (var i = 0; i < _inputs.Length; i++) _inputs[i].UseItem = false;
            foreach (var i in pressing) _inputs[i].UseItem = true;
            _items.Step(_riders, _inputs, _standings, ref _rng, Dt, _events);
        }

        void Run(int ticks)
        {
            for (var i = 0; i < ticks; i++) Step();
        }

        static int[] Draw(int position, int riderCount, int draws)
        {
            var rng = new SimRandom(99);
            var counts = new int[5];
            for (var i = 0; i < draws; i++) counts[(int)ItemTable.Pick(position, riderCount, ref rng)]++;
            return counts;
        }

        [Test]
        public void ItemTable_Leader_NeverGetsBoost()
        {
            var counts = Draw(1, 6, 10000);

            Assert.AreEqual(0, counts[(int)ItemType.Boost]);
            Assert.AreEqual(0, counts[(int)ItemType.None]);
        }

        [Test]
        public void ItemTable_LastPlace_BoostIsMostCommon()
        {
            var counts = Draw(6, 6, 10000);
            var boost = counts[(int)ItemType.Boost];

            TestContext.WriteLine(string.Join(" ", counts));
            Assert.Greater(boost, counts[(int)ItemType.Shockwave]);
            Assert.Greater(boost, counts[(int)ItemType.Slick]);
            Assert.Greater(boost, counts[(int)ItemType.Shield]);
        }

        [TestCase(1, 20, 40, 40, 0)]
        [TestCase(3, 25, 25, 25, 25)]
        [TestCase(5, 35, 10, 10, 45)]
        public void ItemTable_DistributionMatchesWeights(int position, int shockwave, int slick,
            int shield, int boost)
        {
            const int draws = 20000;
            var counts = Draw(position, 6, draws);
            var weights = new[] { 0, shockwave, slick, shield, boost };

            for (var item = 1; item <= 4; item++)
            {
                var share = 100f * counts[item] / draws;
                TestContext.WriteLine($"position {position} {(ItemType)item}: {share:F2}% (weight {weights[item]})");
                Assert.AreEqual(weights[item], share, 2f, ((ItemType)item).ToString());
            }
        }

        [Test]
        public void ItemTable_SingleRider_UsesMiddleWeights()
        {
            CollectionAssert.AreEqual(Draw(3, 6, 2000), Draw(1, 1, 2000));
        }

        [Test]
        public void PassingBox_EmptySlot_PicksItem_BoxRespawnsAfter3s()
        {
            Riders(At(BoxS + 1f, 1f));
            Assert.IsTrue(_items.BoxActive(0));

            Step();

            var item = _riders[0].HeldItem;
            Assert.AreNotEqual(ItemType.None, item);
            CollectionAssert.AreEqual(new[] { (ItemHit.PickedUp, 0, -1, item) }, _events);
            Assert.IsFalse(_items.BoxActive(0), "tick 1");
            for (var tick = 2; tick <= 180; tick++)
            {
                Step();
                Assert.IsFalse(_items.BoxActive(0), $"tick {tick}");
            }
            Step();
            Assert.IsTrue(_items.BoxActive(0), "tick 181");
        }

        [Test]
        public void PassingBox_HoldingItem_KeepsItem_BoxStaysActive()
        {
            Riders(At(BoxS, held: ItemType.Shield));

            Step();

            Assert.AreEqual(ItemType.Shield, _riders[0].HeldItem);
            Assert.IsTrue(_items.BoxActive(0));
            Assert.IsEmpty(_events);
        }

        [Test]
        public void PassingBox_OutOfReach_TooHigh_OrOnAShortcut_PicksNothing()
        {
            var high = At(BoxS);
            high.Height = 2f;
            var shortcut = At(BoxS);
            shortcut.PathId = 1;
            Riders(At(BoxS + 1.6f), At(BoxS, 1.6f), high, shortcut);

            Step();

            Assert.IsTrue(_items.BoxActive(0));
            Assert.IsEmpty(_events);
        }

        [Test]
        public void Shockwave_HitsWithin12m_NotBeyond_NotSelf()
        {
            // The second target is behind the line, so its distance wraps.
            Riders(At(2f, held: ItemType.Shockwave), At(7f), At(_oval.LapLength - 9f), At(15f));

            Step(0);

            Assert.AreEqual(0.8f, _riders[1].WobbleTimer);
            Assert.AreEqual(0.8f, _riders[2].WobbleTimer);
            Assert.AreEqual(0f, _riders[3].WobbleTimer);
            Assert.AreEqual(0f, _riders[0].WobbleTimer);
            Assert.AreEqual(ItemType.None, _riders[0].HeldItem);
            CollectionAssert.AreEqual(new[]
            {
                (ItemHit.Used, 0, -1, ItemType.Shockwave),
                (ItemHit.Wobbled, 1, 0, ItemType.Shockwave),
                (ItemHit.Wobbled, 2, 0, ItemType.Shockwave),
            }, _events);
        }

        [Test]
        public void Shockwave_MeasuresLateralToo_AndReachesOtherPaths()
        {
            var onShortcut = At(0f);
            onShortcut.PathId = 1;
            Riders(At(220f, held: ItemType.Shockwave), At(231f, 6f), onShortcut);

            Step(0);

            Assert.AreEqual(0f, _riders[1].WobbleTimer, "11 m along and 6 m across is 12.5 m");
            Assert.AreEqual(0.8f, _riders[2].WobbleTimer, "the shortcut's mouth is at main S 220");
        }

        [Test]
        public void Shield_BlocksOneShockwave_ThenGone()
        {
            Riders(At(20f, held: ItemType.Shockwave), At(25f, held: ItemType.Shield));
            Step(1);
            Assert.IsTrue(_riders[1].ShieldUp);
            _events.Clear();

            Step(0);

            Assert.IsFalse(_riders[1].ShieldUp);
            Assert.AreEqual(0f, _riders[1].ShieldTimer);
            Assert.AreEqual(0f, _riders[1].WobbleTimer);
            CollectionAssert.Contains(_events, (ItemHit.ShieldBlocked, 1, 0, ItemType.Shockwave));

            _riders[0].HeldItem = ItemType.Shockwave;
            Step(0);
            Assert.AreEqual(0.8f, _riders[1].WobbleTimer);
        }

        [Test]
        public void Shield_ExpiresAfter15s()
        {
            Riders(At(20f, held: ItemType.Shield));
            Step(0);
            Assert.AreEqual(15f, _riders[0].ShieldTimer);

            Run(899);
            Assert.IsTrue(_riders[0].ShieldUp, "tick 899 of 900");
            Step();

            Assert.IsFalse(_riders[0].ShieldUp);
            Assert.AreEqual(0f, _riders[0].ShieldTimer);
        }

        [Test]
        public void Shield_UsedAgain_RefreshesTheTimer()
        {
            Riders(At(20f, held: ItemType.Shield));
            Step(0);
            Run(300);
            _riders[0].HeldItem = ItemType.Shield;

            Step(0);

            Assert.AreEqual(15f, _riders[0].ShieldTimer);
        }

        [Test]
        public void Slick_SpinsNextRiderThatHitsIt_AndDisappears()
        {
            Riders(At(30f, 2f, ItemType.Slick), At(10f));
            Step(0);
            Assert.AreEqual(1, _items.Hazards.Count);
            var hazard = _items.Hazards[0];
            Assert.AreEqual(0, hazard.PathId);
            Assert.AreEqual(28f, hazard.S);
            Assert.AreEqual(2f, hazard.Lateral);
            Assert.AreEqual(0, hazard.Owner);
            _events.Clear();
            _riders[1] = At(27f, 2f);

            Step();

            Assert.AreEqual(0.8f, _riders[1].SpinTimer);
            Assert.AreEqual(10f, _riders[1].Speed);
            Assert.IsEmpty(_items.Hazards);
            CollectionAssert.AreEqual(new[] { (ItemHit.SpunOut, 1, 0, ItemType.Slick) }, _events);
        }

        [Test]
        public void Slick_IgnoresAirborneRiders_AndAShieldBlocksIt()
        {
            var airborne = At(28f);
            airborne.Airborne = true;
            var shielded = At(28f);
            shielded.ShieldUp = true;
            shielded.ShieldTimer = 5f;
            Riders(At(30f, held: ItemType.Slick), airborne, shielded);

            Step(0);

            Assert.AreEqual(0f, _riders[1].SpinTimer);
            Assert.IsFalse(_riders[2].ShieldUp);
            Assert.AreEqual(0f, _riders[2].ShieldTimer);
            Assert.AreEqual(0f, _riders[2].SpinTimer);
            Assert.AreEqual(20f, _riders[2].Speed);
            Assert.IsEmpty(_items.Hazards);
            CollectionAssert.Contains(_events, (ItemHit.ShieldBlocked, 2, 0, ItemType.Slick));
        }

        [Test]
        public void Slick_IgnoresARespawningRider()
        {
            var fallen = At(28f);
            fallen.RespawnTimer = 0.5f;
            Riders(At(30f, held: ItemType.Slick), fallen);

            Step(0);

            Assert.AreEqual(0f, _riders[1].SpinTimer);
            Assert.AreEqual(20f, _riders[1].Speed);
            Assert.AreEqual(1, _items.Hazards.Count);
        }

        [Test]
        public void Slick_WrapsOnTheMainPath_AndClampsOnAShortcut()
        {
            var onShortcut = At(1f, held: ItemType.Slick);
            onShortcut.PathId = 1;
            Riders(At(1f, held: ItemType.Slick), onShortcut);

            Step(0, 1);

            Assert.AreEqual(_oval.LapLength - 1f, _items.Hazards[0].S, 1e-3f);
            Assert.AreEqual(1, _items.Hazards[1].PathId);
            Assert.AreEqual(0f, _items.Hazards[1].S);
        }

        [Test]
        public void Slick_DoesNotHitOwnerInFirstSecond()
        {
            Riders(At(30f, held: ItemType.Slick));
            Step(0);
            _riders[0].S = 28f;

            Run(59);
            Assert.AreEqual(0f, _riders[0].SpinTimer);
            Assert.AreEqual(1, _items.Hazards.Count);
            Step();

            Assert.AreEqual(0.8f, _riders[0].SpinTimer);
            Assert.IsEmpty(_items.Hazards);
        }

        [Test]
        public void Slick_ExpiresAfter20s()
        {
            Riders(At(30f, held: ItemType.Slick));
            Step(0);

            var ticks = 0;
            while (_items.Hazards.Count > 0 && ticks < 2000)
            {
                Step();
                ticks++;
            }

            TestContext.WriteLine($"expired on ageing tick {ticks} = {ticks * Dt} s");
            // Adding up float steps of Dt can leave it one tick late.
            Assert.That(ticks, Is.InRange(1200, 1201));
        }

        [Test]
        public void BoostItem_AddsOnePointFiveSecondsActive()
        {
            var rider = At(20f, held: ItemType.Boost);
            rider.BoostActiveTimer = 0.5f;
            Riders(rider);

            Step(0);

            Assert.AreEqual(2f, _riders[0].BoostActiveTimer);
            Assert.AreEqual(ItemType.None, _riders[0].HeldItem);
        }

        [Test]
        public void ItemUse_WhileIncapacitated_IsIgnored_AndTheItemKept()
        {
            var crashed = At(10f, held: ItemType.Boost);
            crashed.CrashTimer = 0.5f;
            var spun = At(20f, held: ItemType.Boost);
            spun.SpinTimer = 0.5f;
            var respawning = At(30f, held: ItemType.Boost);
            respawning.RespawnTimer = 0.5f;
            Riders(crashed, spun, respawning);

            Step(0, 1, 2);

            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(ItemType.Boost, _riders[i].HeldItem, $"rider {i}");
                Assert.AreEqual(0f, _riders[i].BoostActiveTimer, $"rider {i}");
            }
            Assert.IsEmpty(_events);
        }

        [Test]
        public void Disabled_NoBoxesActive_NoPickups()
        {
            _items = new ItemSystem(_oval, _t, enabled: false);
            Riders(At(BoxS), At(20f, held: ItemType.Boost));
            Assert.IsFalse(_items.BoxActive(0));

            Step(1);

            Assert.IsFalse(_items.BoxActive(0));
            Assert.AreEqual(ItemType.None, _riders[0].HeldItem);
            Assert.AreEqual(ItemType.Boost, _riders[1].HeldItem);
            Assert.IsEmpty(_events);
        }

        [Test]
        public void AddToHash_CoversBoxTimersAndHazards()
        {
            var untouched = Hash();
            Riders(At(BoxS));
            Step();
            Assert.AreNotEqual(untouched, Hash(), "a taken box");

            // No box is in reach of these, so only the hazards can tell the hashes apart.
            var none = HashAfterDrop(ItemType.None, 0f);
            var one = HashAfterDrop(ItemType.Slick, 0f);
            var aside = HashAfterDrop(ItemType.Slick, 2f);

            Assert.AreNotEqual(none, one, "hazard count");
            Assert.AreNotEqual(one, aside, "hazard lateral");
        }

        ulong HashAfterDrop(ItemType held, float lateral)
        {
            _items = new ItemSystem(_oval, _t, enabled: true);
            Riders(At(80f, lateral, held));
            Step(0);
            return Hash();
        }

        ulong Hash()
        {
            var hash = default(StateHash);
            _items.AddToHash(ref hash);
            return hash.Value;
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            Riders(At(BoxS), At(30f, held: ItemType.Slick), At(31f, held: ItemType.Shockwave));
            _events.Capacity = 64;
            // The first pass lets the runtime set itself up.
            Step(1, 2);
            _events.Clear();
            _riders[1].HeldItem = ItemType.Slick;
            _riders[2].HeldItem = ItemType.Shockwave;
            _inputs[1].UseItem = true;
            _inputs[2].UseItem = true;

            TestDelegate step = () => _items.Step(_riders, _inputs, _standings, ref _rng, Dt, _events);
            Assert.That(step, new NotConstraint(new AllocatingGCMemoryConstraint()));
        }
    }
}
