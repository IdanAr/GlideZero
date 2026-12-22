using Hoverboard.Game.Inputs;
using NUnit.Framework;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Hoverboard.Game.Tests
{
    public class InputLatchTests
    {
        [Test]
        public void Press_BetweenTicks_DeliveredOnce()
        {
            var latch = new InputLatch();
            latch.PressTrick(0);

            var first = latch.Consume();
            Assert.AreEqual(0, first.TrickSlot);
            Assert.AreEqual(1, first.TrickTaps);

            var second = latch.Consume();
            Assert.AreEqual(-1, second.TrickSlot);
            Assert.AreEqual(0, second.TrickTaps);
        }

        [Test]
        public void TwoPressesSameSlot_BeforeTick_TapsTwo()
        {
            var latch = new InputLatch();
            latch.PressTrick(2);
            latch.PressTrick(2);

            var input = latch.Consume();
            Assert.AreEqual(2, input.TrickSlot);
            Assert.AreEqual(2, input.TrickTaps);
        }

        [Test]
        public void OtherSlotAfterFirst_Ignored()
        {
            var latch = new InputLatch();
            latch.PressTrick(1);
            latch.PressTrick(3);
            latch.PressTrick(1);

            var input = latch.Consume();
            Assert.AreEqual(1, input.TrickSlot);
            Assert.AreEqual(2, input.TrickTaps);
        }

        [Test]
        public void AxesPersist_PressesClear()
        {
            var latch = new InputLatch();
            latch.SetAxes(-0.5f, 1f, 0.25f);
            latch.PressBoost();
            latch.PressItem();

            var first = latch.Consume();
            Assert.AreEqual(-0.5f, first.Steer);
            Assert.AreEqual(1f, first.Throttle);
            Assert.AreEqual(0.25f, first.Brake);
            Assert.IsTrue(first.Boost);
            Assert.IsTrue(first.UseItem);

            var second = latch.Consume();
            Assert.AreEqual(-0.5f, second.Steer);
            Assert.AreEqual(1f, second.Throttle);
            Assert.AreEqual(0.25f, second.Brake);
            Assert.IsFalse(second.Boost);
            Assert.IsFalse(second.UseItem);
            Assert.AreEqual(-1, second.TrickSlot);
        }

        [Test]
        public void NewLatch_IsNeutral()
        {
            var input = new InputLatch().Consume();
            Assert.AreEqual(0f, input.Steer);
            Assert.AreEqual(0f, input.Throttle);
            Assert.AreEqual(0f, input.Brake);
            Assert.AreEqual(-1, input.TrickSlot);
            Assert.IsFalse(input.Boost);
            Assert.IsFalse(input.UseItem);
        }

        [Test]
        public void PressAndConsume_AllocateNothing()
        {
            var latch = new InputLatch();
            Assert.That(() =>
            {
                latch.SetAxes(1f, 1f, 0f);
                latch.PressTrick(1);
                latch.PressBoost();
                latch.PressItem();
                latch.Consume();
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void OutOfRangeSlot_Ignored()
        {
            var latch = new InputLatch();
            latch.PressTrick(4);
            latch.PressTrick(-1);
            Assert.AreEqual(-1, latch.Consume().TrickSlot);
        }
    }
}
