using Hoverboard.Game.Boot;
using Hoverboard.Game.UI;
using Hoverboard.Simulation;
using NUnit.Framework;

namespace Hoverboard.Game.Tests
{
    public class StatDebugPanelTests
    {
        [Test]
        public void ResetToDefaults_RestoresTuningStatsAndBots()
        {
            var flow = new GameFlow { PlayerStats = RiderStats.Full, BotsUseMyStats = true };
            flow.Tuning.Gravity = 31f;

            StatDebugPanel.ResetToDefaults(flow);

            Assert.IsTrue(flow.Tuning.EqualsDefaults());
            Assert.AreEqual(default(RiderStats), flow.PlayerStats);
            Assert.IsFalse(flow.BotsUseMyStats);
        }
    }
}
