using System.Collections.Generic;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>A rider standing with the board at their side: every rider, set of colours and board.</summary>
    public class BoardHoldTests
    {
        const int Moments = 10;
        const float StandSeconds = 6f;

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        public static IEnumerable<object[]> Everyone() =>
            from outfit in Enumerable.Range(0, 4)
            from colours in Enumerable.Range(0, 2)
            from board in Boards.All
            select new object[] { outfit, colours, board.Id };

        RiderModel Make(int outfit, string board, int colours = 0)
        {
            var model = RiderModel.Create(_made.Add(new GameObject("Stage")).transform, ArtLibrary.Load(), RiderLook.Whole(outfit, colours), board, RidingRules.Street);
            model.Hold(1f);
            return model;
        }

        static void Stand(RiderModel model, float seconds)
        {
            var pose = new RiderPose(RiderClip.Stand, 0f, 0f, true);
            model.Show(in pose, seconds);
        }

        static Transform Bone(RiderModel model, string name) =>
            model.GetComponentsInChildren<Transform>().Single(bone => bone.name.EndsWith(":" + name));

        /// <summary>The rider's points as they are drawn, by the bone that moves each the most.</summary>
        static Dictionary<string, List<Vector3>> Body(RiderModel model)
        {
            var points = new Dictionary<string, List<Vector3>>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var drawn = new Mesh();
                skin.BakeMesh(drawn, true);
                var places = drawn.vertices;
                var weights = skin.sharedMesh.boneWeights;
                for (var i = 0; i < places.Length; i++)
                {
                    var bone = skin.bones[weights[i].boneIndex0].name.Split(':').Last();
                    if (!points.TryGetValue(bone, out var list)) points[bone] = list = new List<Vector3>();
                    list.Add(skin.transform.TransformPoint(places[i]));
                }
                UnityEngine.Object.DestroyImmediate(drawn);
            }
            return points;
        }

        static Vector3[] PointsOf(Transform board) => board.GetComponentsInChildren<MeshFilter>()
            .SelectMany(part => part.sharedMesh.vertices.Select(part.transform.TransformPoint)).ToArray();

        /// <summary>How far a point is inside the board, from its faces and its outline. Below zero is outside.</summary>
        sealed class Solid
        {
            const float Slice = 0.02f;
            readonly Transform _board;
            readonly float _low, _high, _scale;
            readonly Dictionary<int, float> _halfWidths = new Dictionary<int, float>();

            public Solid(Transform board)
            {
                _board = board;
                _scale = board.lossyScale.x;
                var points = PointsOf(board).Select(board.InverseTransformPoint).ToArray();
                _low = points.Min(p => p.y);
                _high = points.Max(p => p.y);
                foreach (var p in points)
                {
                    var slice = Mathf.RoundToInt(p.z / Slice);
                    _halfWidths.TryGetValue(slice, out var width);
                    _halfWidths[slice] = Mathf.Max(width, Mathf.Abs(p.x));
                }
            }

            public float Depth(Vector3 world)
            {
                var p = _board.InverseTransformPoint(world);
                return _halfWidths.TryGetValue(Mathf.RoundToInt(p.z / Slice), out var width)
                    ? _scale * Mathf.Min(width - Mathf.Abs(p.x), Mathf.Min(p.y - _low, _high - p.y))
                    : -1f;
            }
        }

        [TestCaseSource(nameof(Everyone))]
        public void HandIsOnTheBoard_AndNothingGoesThroughIt(int outfit, int colours, string boardId)
        {
            var model = Make(outfit, boardId, colours);
            var hold = ArtLibrary.Load().Hold(boardId);
            Vector3? left = null, right = null;
            for (var moment = 0; moment < Moments; moment++)
            {
                Stand(model, moment == 0 ? 0f : StandSeconds / Moments);
                var place = $"{boardId} at {moment}";
                var body = Body(model);
                var solid = new Solid(model.Board);

                var grip = model.Board.TransformPoint(hold);
                Assert.Less(body["RightHand"].Min(p => Vector3.Distance(p, grip)), 0.03f, place + ": the palm is on the edge");
                Assert.Less(body.Where(part => part.Key.StartsWith("RightHand")).SelectMany(part => part.Value).Average(p => Mathf.Max(solid.Depth(p), 0f)), 0.01f,
                    place + ": the hand is on it, not in it");
                foreach (var bone in body.Keys.Where(bone => !bone.StartsWith("RightHand")))
                    Assert.Less(body[bone].Max(solid.Depth), 0.005f, $"{place}: {bone} is inside the board");

                Assert.That(PointsOf(model.Board).Min(p => p.y), Is.InRange(0f, 0.02f), place + ": the tail is on the floor");
                Assert.AreEqual(0.8f, model.Board.lossyScale.x, 1e-3f);

                var shoulder = Bone(model, "RightArm").position;
                var elbow = Bone(model, "RightForeArm").position;
                var wrist = Bone(model, "RightHand").position;
                Assert.Less((elbow - Vector3.Lerp(shoulder, wrist, 0.5f)).z, 0f, place + ": the elbow bends to the back");
                Assert.That(Vector3.Angle(elbow - shoulder, wrist - elbow), Is.InRange(5f, 90f), place);

                var leftFoot = Bone(model, "LeftFoot").position;
                var rightFoot = Bone(model, "RightFoot").position;
                left ??= leftFoot;
                right ??= rightFoot;
                Assert.Less(Vector3.Distance(left.Value, leftFoot), 0.01f, place);
                Assert.Less(Vector3.Distance(right.Value, rightFoot), 0.01f, place);
                Assert.That(body["LeftFoot"].Concat(body["LeftToeBase"]).Min(p => p.y), Is.InRange(-0.02f, 0.02f), place);
            }
        }

        [Test]
        public void Rider_FacesTheFront_AndTheLoopHasNoSeam()
        {
            var model = Make(0, "allround");
            Stand(model, 0f);
            var start = model.GetComponentsInChildren<Transform>().Where(bone => !bone.name.StartsWith("Loose_"))
                .ToDictionary(bone => bone, bone => bone.position);
            Assert.Greater(Bone(model, "RightArm").position.x, Bone(model, "LeftArm").position.x + 0.3f);
            Assert.Greater(Bone(model, "LeftToeBase").position.z, Bone(model, "LeftFoot").position.z + 0.05f);
            Assert.Greater(Vector3.Dot(model.Board.up, Vector3.forward), 0.95f, "its deck is to the front");
            Assert.Greater(Vector3.Dot(model.Board.forward, Vector3.up), 0.95f, "and its nose is up");

            var moved = 0f;
            for (var i = 0; i < 10; i++)
            {
                Stand(model, StandSeconds / 10f);
                moved = Mathf.Max(moved, start.Max(was => Vector3.Distance(was.Key.position, was.Value)));
            }
            Assert.That(moved, Is.InRange(0.008f, 0.08f), "breathes, and no more than that");
            foreach (var was in start) Assert.Less(Vector3.Distance(was.Key.position, was.Value), 0.004f, was.Key.name);
        }

        [Test]
        public void PutDown_TheBoardIsUnderTheFeet_AtFullSize([Values("allround", "rocket", "carver")] string boardId)
        {
            var model = Make(1, boardId);
            Stand(model, 0f);
            model.Hold(0f);
            var ride = new RiderPose(RiderClip.Ride, 0f, 0f, true);
            for (var i = 0; i < 20; i++) model.Show(in ride, 0.05f);

            var never = RiderModel.Create(_made.Add(new GameObject("Other")).transform, ArtLibrary.Load(), RiderLook.Whole(1), boardId, RidingRules.Street);
            for (var i = 0; i < 21; i++) never.Show(in ride, i == 0 ? 0f : 0.05f);
            Assert.AreEqual(1f, model.Board.lossyScale.x, 1e-3f);
            Assert.Less(Vector3.Distance(model.Board.position, never.Board.position), 0.002f);
            Assert.Less(Quaternion.Angle(model.Board.rotation, never.Board.rotation), 0.2f);
        }

        [Test]
        public void TheOldRider_StandsOnTheBoard_AndHoldsNothing()
        {
            var model = RiderModel.Create(_made.Add(new GameObject("Stage")).transform, ArtLibrary.Load(), RiderLook.Whole(0), "allround");
            Assert.IsFalse(model.CanHold);
            model.Hold(1f);
            Stand(model, 0f);
            Assert.AreEqual(1f, model.Board.lossyScale.x, 1e-3f);
            Assert.Greater(Vector3.Dot(model.Board.up, Vector3.up), 0.9f);
        }
    }
}
