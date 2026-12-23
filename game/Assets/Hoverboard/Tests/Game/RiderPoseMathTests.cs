using System.Linq;
using Hoverboard.Game.Art;
using Hoverboard.Game.Views;
using Hoverboard.Simulation;
using NUnit.Framework;

namespace Hoverboard.Game.Tests
{
    public class RiderPoseMathTests
    {
        static readonly TrackDefinition Track = TrackLibrary.SkyPark();

        /// <summary>Riding along well away from every ramp.</summary>
        static RiderState Riding()
        {
            var s = 0f;
            while (Track.Ramps.Any(ramp => s > ramp.SStart - 40f && s < ramp.SLip + 5f)) s += 1f;
            return new RiderState { S = s, Speed = 20f, FinishTick = -1, Trick = TrickAttempt.None };
        }

        static RiderState Performing(int trick, float elapsed = 0.2f, float duration = 0.8f)
        {
            var r = Riding();
            r.Airborne = true;
            r.Trick = new TrickAttempt
            {
                Slot = 0, Performing = true, TrickIndex = trick, Elapsed = elapsed, Duration = duration
            };
            return r;
        }

        static RiderPose Pick(RiderState prev, RiderState cur, float t = 1f) =>
            RiderPoseMath.Pick(in prev, in cur, t, TrickCatalog.Default, Track);

        static RiderPose Pick(RiderState r) => Pick(r, r);

        [Test]
        public void Pick_NothingGoingOn_IsRide()
        {
            var pose = Pick(Riding());
            Assert.AreEqual(RiderClip.Ride, pose.Clip);
            Assert.IsTrue(pose.Loops);
        }

        [Test]
        public void Pick_EachTrick_HasItsOwnClip()
        {
            var clips = Enumerable.Range(0, TrickCatalog.Default.All.Count).Select(i => Pick(Performing(i)).Clip).ToArray();
            Assert.AreEqual(8, clips.Length);
            CollectionAssert.AllItemsAreUnique(clips);
            for (var i = 0; i < clips.Length; i++)
                Assert.AreEqual(TrickCatalog.Default[i].Id, clips[i].ToString().ToLowerInvariant());
        }

        [Test]
        public void Pick_TrickTime_FollowsElapsed()
        {
            var pose = Pick(Performing(2, 0.4f, 0.8f));
            Assert.AreEqual(0.5f, pose.Time01, 1e-5f);
            Assert.IsFalse(pose.Loops);
        }

        [Test]
        public void Pick_TrickTime_IsBlendedBetweenTicks() =>
            Assert.AreEqual(0.375f, Pick(Performing(2, 0.2f), Performing(2, 0.4f), 0.5f).Time01, 1e-5f);

        [Test]
        public void Pick_CrashDuringATrick_IsCrash()
        {
            var r = Performing(4);
            r.CrashTimer = 0.5f;
            Assert.AreEqual(RiderClip.Crash, Pick(r).Clip);
        }

        [Test]
        public void Pick_AfterRespawn_IsRide()
        {
            var before = Performing(4);
            before.CrashTimer = 0.1f;
            Assert.AreEqual(RiderClip.Ride, Pick(before, Riding(), 0.5f).Clip);
        }

        [Test]
        public void Pick_HitsComeBeforeRiding()
        {
            var r = Riding();
            r.Airborne = true;
            Assert.AreEqual(RiderClip.Air, Pick(r).Clip);
            r.WobbleTimer = 0.4f;
            Assert.AreEqual(RiderClip.Wobble, Pick(r).Clip);
            r.SpinTimer = 0.4f;
            Assert.AreEqual(RiderClip.SpinOut, Pick(r).Clip);
        }

        [TestCase(1f, RiderClip.LeanRight)]
        [TestCase(-1f, RiderClip.LeanLeft)]
        public void Pick_Lean_FollowsTheTurn(float yawRate, RiderClip expected)
        {
            var r = Riding();
            r.YawRate = yawRate;
            var pose = Pick(r);
            Assert.AreEqual(expected, pose.Clip);
            Assert.That(pose.Lean, Is.InRange(0.1f, 1f));

            r.YawRate = yawRate * 100f;
            Assert.AreEqual(1f, Pick(r).Lean);
            r.YawRate = yawRate * 0.001f;
            Assert.AreEqual(RiderClip.Ride, Pick(r).Clip);
        }

        [Test]
        public void Pick_BoostAndBrake()
        {
            var fast = Riding();
            var slower = fast;
            slower.Speed -= new TuningSet().BrakeDecel * SimConstants.Dt;
            Assert.AreEqual(RiderClip.Brake, Pick(fast, slower).Clip);

            var coasting = fast;
            coasting.Speed -= new TuningSet().CoastDecel * SimConstants.Dt;
            Assert.AreEqual(RiderClip.Ride, Pick(fast, coasting).Clip);

            slower.BoostActiveTimer = 1f;
            Assert.AreEqual(RiderClip.Boost, Pick(fast, slower).Clip);
        }

        [Test]
        public void Pick_BeforeARamp_CrouchesDeeperAndDeeper()
        {
            var r = Riding();
            var lip = Track.Ramps[0].SLip;
            r.S = Track.Ramps[0].SStart - RiderPoseMath.CrouchMetres - 1f;
            Assert.AreEqual(RiderClip.Ride, Pick(r).Clip);

            r.S = Track.Ramps[0].SStart - RiderPoseMath.CrouchMetres / 2f;
            var early = Pick(r);
            r.S = lip - 0.5f;
            var late = Pick(r);
            Assert.AreEqual(RiderClip.Crouch, early.Clip);
            Assert.AreEqual(RiderClip.Crouch, late.Clip);
            Assert.Greater(late.Time01, early.Time01);

            // A shortcut has no ramps, whatever its distance says.
            r.PathId = 1;
            Assert.AreEqual(RiderClip.Ride, Pick(r).Clip);
        }
    }
}
