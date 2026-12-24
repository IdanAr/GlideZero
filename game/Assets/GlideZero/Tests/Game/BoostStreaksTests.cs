using GlideZero.Game.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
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

        /// <summary>A camera with a narrow view sees the same picture of them: further off, and as much faster.</summary>
        [Test]
        public void ANarrowView_HasThemAtItsOwnEdges()
        {
            ParticleSystem.Particle First(float reach)
            {
                var streaks = BoostStreaks.Attach(_camera.transform);
                streaks.Show(1f, 0.01f, reach);
                var all = new ParticleSystem.Particle[4];
                Assert.Greater(streaks.Particles.GetParticles(all), 0);
                return all[0];
            }
            var near = First(1f);
            var far = First(3f);
            Assert.AreEqual(near.position.x, far.position.x, 1e-3f);
            Assert.AreEqual(3f * near.position.z, far.position.z, 1e-3f);
            Assert.AreEqual(3f * near.velocity.z, far.velocity.z, 1e-3f);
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
