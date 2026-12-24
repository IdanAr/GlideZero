using System;
using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace GlideZero.Game.Tests
{
    /// <summary>The rider's model with the real clips. Its place is the deck of the board.</summary>
    public class RiderModelTests
    {
        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        RiderModel Make(string board = "allround", ArtLibrary art = null, int outfit = 0) =>
            RiderModel.Create(_made.Add(new GameObject("Pose")).transform, art != null ? art : ArtLibrary.Load(), RiderLook.Whole(outfit), board);

        static RiderPose Loop(RiderClip clip) => new RiderPose(clip, 0f, 0f, true);

        static IEnumerable<Transform> Bones(RiderModel model) =>
            model.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(skin => skin.bones).Distinct().Append(model.Board);

        static Transform Bone(RiderModel model, string name) => Bones(model).Single(bone => bone.name.EndsWith(name));

        static void Settle(RiderModel model, RiderPose pose, float seconds = 0.5f)
        {
            for (var left = seconds; left > 0f; left -= 0.02f) model.Show(in pose, 0.02f);
        }

        [Test]
        public void EveryMove_HasAClip_ThatMovesTheseBones()
        {
            var art = ArtLibrary.Load();
            var rig = art.Outfit(0).Model.transform.Find(RiderModel.Rig);
            foreach (RiderClip clip in Enum.GetValues(typeof(RiderClip)))
            {
                var animation = art.Clip(clip);
                Assert.IsNotNull(animation, clip.ToString());
                var bindings = AnimationUtility.GetCurveBindings(animation);
                Assert.IsNotEmpty(bindings, clip.ToString());
                foreach (var path in bindings.Select(binding => binding.path).Distinct())
                    Assert.IsNotNull(rig.Find(path), $"{clip}: {path}");
            }
        }

        [Test]
        public void Create_WithoutTheArt_NamesWhatIsMissing()
        {
            var error = Assert.Throws<InvalidOperationException>(() => Make("no-such-board"));
            StringAssert.Contains("board-no-such-board", error.Message);
            Assert.Throws<InvalidOperationException>(() => Make(art: _made.Add(ScriptableObject.CreateInstance<ArtLibrary>())));
        }

        [Test]
        public void Ride_StandsSidewaysOnTheBoard()
        {
            var model = Make();
            Settle(model, Loop(RiderClip.Ride));
            Assert.Greater(Bone(model, "LeftShoulder").position.z, Bone(model, "RightShoulder").position.z + 0.05f);
            foreach (var side in new[] { "Left", "Right" })
            {
                var foot = Bone(model, side + "Foot").position;
                Assert.That(foot.y, Is.InRange(0.02f, 0.35f), side);
                Assert.Less(Mathf.Abs(foot.z), 0.8f, side);
                Assert.Less(Mathf.Abs(foot.x), 0.3f, side);
            }
            Assert.Greater(Bone(model, ":Head").position.y, 0.8f);
            Assert.Greater(model.Board.forward.z, 0.99f);
            Assert.Greater(model.Board.up.y, 0.99f);
        }

        [TestCase(RiderClip.LeanRight, 1f)]
        [TestCase(RiderClip.LeanLeft, -1f)]
        public void Lean_GoesIntoTheTurn(RiderClip clip, float side)
        {
            var model = Make();
            Settle(model, Loop(RiderClip.Ride));
            var upright = Bone(model, ":Head").position.x;
            Settle(model, new RiderPose(clip, 0f, 1f, true));
            var full = (Bone(model, ":Head").position.x - upright) * side;
            Settle(model, new RiderPose(clip, 0f, 0.5f, true));
            var half = (Bone(model, ":Head").position.x - upright) * side;
            Assert.Greater(full, 0.1f);
            Assert.That(half, Is.InRange(0.2f * full, 0.8f * full));
        }

        [Test]
        public void Show_CutShort_EndsInRide()
        {
            var cut = Make();
            Settle(cut, Loop(RiderClip.Ride), 0.1f);
            var flip = new RiderPose(RiderClip.Backflip, 0.4f, 0f, false);
            cut.Show(in flip, 0.02f);
            cut.Show(in flip, 0.02f);
            var ride = Loop(RiderClip.Ride);
            // For just as long, so that the two are at the same moment of the ride.
            var plain = Make();
            Settle(plain, ride, 0.1f);
            plain.Show(in ride, 0.02f);
            plain.Show(in ride, 0.02f);
            for (var i = 0; i < 10; i++)
            {
                cut.Show(in ride, 0.02f);
                plain.Show(in ride, 0.02f);
            }
            foreach (var (a, b) in Bones(cut).Zip(Bones(plain), (a, b) => (a, b)))
            {
                Assert.Less(Vector3.Distance(a.position, b.position), 1e-3f, a.name);
                Assert.Less(Quaternion.Angle(a.rotation, b.rotation), 0.2f, a.name);
            }
        }

        [Test]
        public void Show_CrashStartsAtOnce_OtherMovesFade()
        {
            var fading = Make();
            var crashed = Make();
            var settled = Make();
            Settle(fading, Loop(RiderClip.Ride));
            Settle(crashed, Loop(RiderClip.Ride));
            var crash = Loop(RiderClip.Crash);
            var air = Loop(RiderClip.Air);
            var from = Bone(fading, "LeftArm").rotation;
            fading.Show(in air, 0.02f);
            crashed.Show(in crash, 0.02f);
            Settle(settled, crash);
            settled.Show(in crash, 0.02f);
            Assert.Less(Quaternion.Angle(Bone(settled, "LeftArm").rotation, Bone(crashed, "LeftArm").rotation), 0.2f);

            var early = Quaternion.Angle(from, Bone(fading, "LeftArm").rotation);
            Settle(fading, air, 0.02f * 10);
            Assert.Greater(Quaternion.Angle(from, Bone(fading, "LeftArm").rotation), early * 2f);
        }

        [Test]
        public void Show_AfterBeingHidden_StillMoves()
        {
            var model = Make();
            Settle(model, Loop(RiderClip.Ride));
            var pose = model.transform.parent.gameObject;
            pose.SetActive(false);
            Settle(model, Loop(RiderClip.Ride), 0.1f);
            pose.SetActive(true);
            Settle(model, Loop(RiderClip.Ride));
            Assert.Greater(Bone(model, "LeftShoulder").position.z, Bone(model, "RightShoulder").position.z + 0.05f);
        }

        [Test]
        public void Kickflip_TurnsTheBoardRightRound()
        {
            var model = Make();
            var lowest = 1f;
            for (var i = 0; i <= 20; i++)
            {
                var pose = new RiderPose(RiderClip.Kickflip, i / 20f, 0f, false);
                Settle(model, pose, 0.2f);
                lowest = Mathf.Min(lowest, model.Board.up.y);
            }
            Assert.Less(lowest, -0.8f, "upside down on the way");
            Assert.Greater(model.Board.up.y, 0.98f, "the right way up for landing");
        }

        [Test]
        public void Tricks_StartAndEndNearTheRidingPose()
        {
            var model = Make();
            Settle(model, Loop(RiderClip.Ride));
            var hips = Bone(model, "Hips").position;
            for (var clip = RiderClip.Grab; clip <= RiderClip.DoubleBack; clip++)
                foreach (var time in new[] { 0f, 1f })
                {
                    Settle(model, new RiderPose(clip, time, 0f, false), 0.2f);
                    Assert.Less(Vector3.Distance(hips, Bone(model, "Hips").position), 0.25f, $"{clip} at {time}");
                    Assert.Greater(model.Board.up.y, 0.95f, $"{clip} at {time}");
                }
        }

        [Test]
        public void Show_DoesNotAllocate()
        {
            var model = Make();
            var ride = Loop(RiderClip.Ride);
            var flip = new RiderPose(RiderClip.Backflip, 0.4f, 0f, false);
            model.Show(in ride, 0.02f);
            model.Show(in flip, 0.02f);
            Assert.That(() =>
            {
                model.Show(in ride, 0.02f);
                model.Show(in flip, 0.02f);
            }, Is.Not.AllocatingGCMemory());
        }
    }
}
