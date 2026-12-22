using Hoverboard.Game.Cameras;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class ChaseCameraMathTests
    {
        static void AreClose(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        {
            Assert.Less(Vector3.Distance(expected, actual), tolerance, $"expected {expected}, got {actual}");
        }

        [Test]
        public void Default_MatchesTheGlobalCamera()
        {
            var s = ChaseSettings.Default;
            Assert.AreEqual(17f, s.Back);
            Assert.AreEqual(15f, s.Up);
            Assert.AreEqual(9f, s.LookAhead);
            Assert.AreEqual(60f, s.FovDeg);
            Assert.AreEqual(0.06f, s.HeadingLerpPer60Hz);
        }

        [Test]
        public void Straight_CameraIs17BackAnd15Up_Looks9Ahead()
        {
            var rider = new Vector3(3f, 1f, 40f);
            var heading = 0f;
            var s = ChaseSettings.Default;

            var (position, rotation) = ChaseCameraMath.Compute(rider, Vector3.forward, ref heading, 1f / 60f, in s);

            AreClose(rider + new Vector3(0f, 15f, -17f), position);
            var lookAt = rider + new Vector3(0f, 0f, 9f);
            AreClose((lookAt - position).normalized, rotation * Vector3.forward);
            Assert.AreEqual(0f, heading, 1e-4f);
        }

        [Test]
        public void Heading_SettledOnATurn_SitsBehindTheNewForward()
        {
            var rider = Vector3.zero;
            var heading = 0f;
            var s = ChaseSettings.Default;
            (Vector3 position, Quaternion rotation) pose = default;
            for (var i = 0; i < 600; i++)
                pose = ChaseCameraMath.Compute(rider, Vector3.right, ref heading, 1f / 60f, in s);

            Assert.AreEqual(90f, heading, 1e-2f);
            AreClose(new Vector3(-17f, 15f, 0f), pose.position, 1e-2f);
        }

        [Test]
        public void HeadingLerp_IsFrameRateIndependent()
        {
            var s = ChaseSettings.Default;
            var forward = Quaternion.Euler(0f, 70f, 0f) * Vector3.forward;

            var once = 10f;
            ChaseCameraMath.Compute(Vector3.zero, forward, ref once, 1f / 30f, in s);

            var twice = 10f;
            ChaseCameraMath.Compute(Vector3.zero, forward, ref twice, 1f / 60f, in s);
            ChaseCameraMath.Compute(Vector3.zero, forward, ref twice, 1f / 60f, in s);

            Assert.AreNotEqual(10f, once);
            Assert.AreEqual(twice, once, 1e-4f);
        }

        [Test]
        public void HeadingLerp_TakesTheShortWayRound()
        {
            var s = ChaseSettings.Default;
            var heading = 170f;
            var forward = Quaternion.Euler(0f, -170f, 0f) * Vector3.forward;
            ChaseCameraMath.Compute(Vector3.zero, forward, ref heading, 1f / 60f, in s);
            // 20 degrees the short way, so it moves past 180, not back through 0.
            Assert.AreEqual(170f + 20f * 0.06f, Mathf.Repeat(heading, 360f), 1e-3f);
        }

        [Test]
        public void Boost_EasesInOverAbout0_15s_AndOutOverAbout0_4s()
        {
            var b = BoostLook.Default;
            const float dt = 1f / 60f;
            var blend = 0f;

            for (var i = 0; i < 4; i++) blend = ChaseCameraMath.BoostBlend(blend, true, dt, in b);
            Assert.That(blend, Is.InRange(0.2f, 0.8f), "partway in after 1/15 s");
            for (var i = 0; i < 5; i++) blend = ChaseCameraMath.BoostBlend(blend, true, dt, in b);
            Assert.AreEqual(1f, blend, "all the way in after 0.15 s");

            for (var i = 0; i < 12; i++) blend = ChaseCameraMath.BoostBlend(blend, false, dt, in b);
            Assert.That(blend, Is.InRange(0.3f, 0.7f), "halfway out after 0.2 s");
            for (var i = 0; i < 12; i++) blend = ChaseCameraMath.BoostBlend(blend, false, dt, in b);
            Assert.AreEqual(0f, blend, 1e-5f, "all the way out after 0.4 s");
        }

        [Test]
        public void Boost_IsFrameRateIndependent()
        {
            var b = BoostLook.Default;
            var once = ChaseCameraMath.BoostBlend(0f, true, 1f / 30f, in b);
            var twice = ChaseCameraMath.BoostBlend(ChaseCameraMath.BoostBlend(0f, true, 1f / 60f, in b), true, 1f / 60f, in b);
            Assert.AreEqual(twice, once, 1e-5f);
        }

        [Test]
        public void Boost_FullyIn_Widens12Degrees_AndPullsBack()
        {
            var s = ChaseSettings.Default;
            var b = BoostLook.Default;

            var full = ChaseCameraMath.WithBoost(in s, 1f, in b);
            var none = ChaseCameraMath.WithBoost(in s, 0f, in b);
            var half = ChaseCameraMath.WithBoost(in s, 0.5f, in b);

            Assert.AreEqual(s.FovDeg + 12f, full.FovDeg, 1e-4f);
            Assert.Greater(full.Back, s.Back);
            Assert.Greater(full.Up, s.Up);
            Assert.AreEqual(s.LookAhead, full.LookAhead);
            Assert.AreEqual(s.FovDeg, none.FovDeg);
            Assert.AreEqual(s.Back, none.Back);
            Assert.AreEqual(s.FovDeg + 6f, half.FovDeg, 1e-4f, "eased symmetrically about halfway");
        }

        [Test]
        public void Boost_Ease_StartsAndEndsFlat()
        {
            Assert.Less(ChaseCameraMath.Ease(0.1f), 0.1f);
            Assert.Greater(ChaseCameraMath.Ease(0.9f), 0.9f);
            Assert.AreEqual(0f, ChaseCameraMath.Ease(-1f));
            Assert.AreEqual(1f, ChaseCameraMath.Ease(2f));
        }

        [Test]
        public void ZeroDt_HeadingHolds()
        {
            var s = ChaseSettings.Default;
            var heading = 5f;
            ChaseCameraMath.Compute(Vector3.zero, Vector3.right, ref heading, 0f, in s);
            Assert.AreEqual(5f, heading);
        }
    }
}
