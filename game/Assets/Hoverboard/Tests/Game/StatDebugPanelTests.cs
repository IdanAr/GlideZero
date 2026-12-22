using Hoverboard.Game.Boot;
using Hoverboard.Game.Inputs;
using Hoverboard.Game.UI;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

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

        [Test]
        public void ResetToDefaults_RestoresTheKeyRiseTime()
        {
            var go = new GameObject("Input");
            try
            {
                var reader = go.AddComponent<PlayerInputReader>();
                reader.KeyRiseSeconds = 0.2f;

                StatDebugPanel.ResetToDefaults(new GameFlow(), reader);

                Assert.AreEqual(KeySteerRamp.DefaultRiseSeconds, reader.KeyRiseSeconds);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
