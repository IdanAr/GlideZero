using Hoverboard.Game.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class BoostStreaksTests
    {
        GameObject _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_camera);

        [Test]
        public void Clear_TakesEveryStreakOffTheScreen()
        {
            var streaks = BoostStreaks.Attach(_camera.transform);
            streaks.Show(1f, 0.5f);
            Assert.Greater(streaks.Particles.particleCount, 0, "streaks to clear");

            streaks.Clear();

            Assert.AreEqual(0, streaks.Particles.particleCount);
            Assert.AreEqual(0f, streaks.Intensity);
        }

        [Test]
        public void Clear_BeforeAnyStreak_IsHarmless()
        {
            var streaks = BoostStreaks.Attach(_camera.transform);
            Assert.DoesNotThrow(() => streaks.Clear());
            Assert.AreEqual(0, streaks.Particles.particleCount);
        }
    }
}
