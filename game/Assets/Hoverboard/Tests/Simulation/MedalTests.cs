using NUnit.Framework;

namespace Hoverboard.Simulation.Tests
{
    public class MedalTests
    {
        [TestCase(99f, Medal.Gold)]
        [TestCase(100f, Medal.Gold)]
        [TestCase(105f, Medal.Silver)]
        [TestCase(110f, Medal.Silver)]
        [TestCase(119f, Medal.Bronze)]
        [TestCase(120f, Medal.Bronze)]
        [TestCase(121f, Medal.None)]
        public void Medal_Evaluate_Thresholds(float seconds, Medal medal) =>
            Assert.AreEqual(medal, MedalRules.Evaluate(seconds, new[] { 100f, 110f, 120f }));
    }
}
