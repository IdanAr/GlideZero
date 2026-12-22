using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    public class CoreTests
    {
        static uint[] Take(uint seed, int count)
        {
            var rng = new SimRandom(seed);
            var values = new uint[count];
            for (var i = 0; i < count; i++) values[i] = rng.NextUInt();
            return values;
        }

        [Test]
        public void SimRandom_SameSeed_SameSequence()
        {
            CollectionAssert.AreEqual(Take(42, 1000), Take(42, 1000));
        }

        [Test]
        public void SimRandom_DifferentSeeds_Differ()
        {
            CollectionAssert.AreNotEqual(Take(1, 10), Take(2, 10));
        }

        [Test]
        public void SimRandom_ZeroSeed_DoesNotStick()
        {
            Assert.IsTrue(Take(0, 10).Any(v => v != 0));
        }

        [Test]
        public void SimRandom_NextFloat_InUnitRange()
        {
            var rng = new SimRandom(7);
            for (var i = 0; i < 10000; i++)
            {
                var v = rng.NextFloat();
                Assert.GreaterOrEqual(v, 0f);
                Assert.Less(v, 1f);
            }
        }

        [Test]
        public void SimRandom_IntRange_IsInclusiveExclusive()
        {
            var rng = new SimRandom(7);
            var seen = new HashSet<int>();
            for (var i = 0; i < 10000; i++) seen.Add(rng.Range(0, 4));
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, seen);
        }

        [Test]
        public void RiderInput_Sanitized_ClampsAndRejectsNaN()
        {
            var input = RiderInput.Neutral;
            input.Steer = float.NaN;
            Assert.AreEqual(0f, input.Sanitized().Steer);

            input.Steer = 3f;
            input.Throttle = -1f;
            input.Brake = 2f;
            input.TrickSlot = 7;
            input.TrickTaps = 2;
            var clean = input.Sanitized();
            Assert.AreEqual(1f, clean.Steer);
            Assert.AreEqual(0f, clean.Throttle);
            Assert.AreEqual(1f, clean.Brake);
            Assert.AreEqual(-1, clean.TrickSlot);
            Assert.AreEqual(0, clean.TrickTaps);
        }

        [Test]
        public void StateHash_SameValues_SameHash()
        {
            var a = new StateHash();
            var b = new StateHash();
            a.Add(1.5f); a.Add(-3); a.Add(7u); a.Add(true);
            b.Add(1.5f); b.Add(-3); b.Add(7u); b.Add(true);
            Assert.AreEqual(a.Value, b.Value);
        }

        [Test]
        public void StateHash_DifferentValue_DifferentHash()
        {
            var a = new StateHash();
            var b = new StateHash();
            a.Add(1f);
            b.Add(1.0000001f);
            Assert.AreNotEqual(a.Value, b.Value);
        }

        [Test]
        public void StateHash_OrderMatters()
        {
            var a = new StateHash();
            var b = new StateHash();
            a.Add(1); a.Add(2);
            b.Add(2); b.Add(1);
            Assert.AreNotEqual(a.Value, b.Value);
        }
    }
}
