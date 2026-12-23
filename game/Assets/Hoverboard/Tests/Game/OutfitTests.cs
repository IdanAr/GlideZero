using System.Collections.Generic;
using System.Linq;
using Hoverboard.Game.Art;
using Hoverboard.Simulation;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    /// <summary>The riders as imported: every outfit on one skeleton, so their pieces can be mixed.</summary>
    public class OutfitTests
    {
        static readonly string[] Pieces = { "Head", "Top", "Legs", "Shoes" };

        static IEnumerable<OutfitArt> Outfits() => ArtLibrary.Load().Outfits;

        static SkinnedMeshRenderer Piece(OutfitArt outfit, string piece) =>
            outfit.Model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(skin => skin.name == piece);

        static Transform Bone(GameObject model, string name) =>
            model.GetComponentsInChildren<Transform>().Single(bone => bone.name.EndsWith(name));

        [Test]
        public void ThreeOutfits_HaveNamesAndDifferentColours()
        {
            CollectionAssert.AreEqual(new[] { "outfit-orange", "outfit-blue", "outfit-green" },
                Outfits().Select(outfit => outfit.Id));
            foreach (var outfit in Outfits()) Assert.IsNotEmpty(outfit.DisplayName, outfit.Id);
            CollectionAssert.AllItemsAreUnique(Outfits().Select(outfit => outfit.DisplayName));
            CollectionAssert.AllItemsAreUnique(Outfits().Select(outfit => outfit.MainColor));
        }

        [Test]
        public void Outfit_HasFourPieces()
        {
            foreach (var outfit in Outfits())
                CollectionAssert.AreEquivalent(Pieces,
                    outfit.Model.GetComponentsInChildren<SkinnedMeshRenderer>().Select(skin => skin.name), outfit.Id);
        }

        [Test]
        public void Outfit_PiecesMix()
        {
            foreach (var piece in Pieces)
            {
                var first = Piece(Outfits().First(), piece);
                foreach (var outfit in Outfits())
                {
                    var skin = Piece(outfit, piece);
                    CollectionAssert.AllItemsAreNotNull(skin.bones, $"{outfit.Id} {piece}");
                    CollectionAssert.AreEqual(first.bones.Select(bone => bone.name), skin.bones.Select(bone => bone.name),
                        $"{outfit.Id} {piece}");
                    for (var i = 0; i < skin.bones.Length; i++)
                    {
                        var apart = first.sharedMesh.bindposes[i].inverse.MultiplyPoint(Vector3.zero)
                            - skin.sharedMesh.bindposes[i].inverse.MultiplyPoint(Vector3.zero);
                        Assert.Less(apart.magnitude, 0.001f, $"{outfit.Id} {piece} {skin.bones[i].name}");
                    }
                }
            }
        }

        [Test]
        public void AnyMixOfPieces_Binds()
        {
            var outfits = Outfits().ToArray();
            var mixes = 0;
            for (var mix = 0; mix < outfits.Length * outfits.Length * outfits.Length * outfits.Length; mix++, mixes++)
            {
                var bones = outfits[mix % outfits.Length].Model.GetComponentsInChildren<Transform>()
                    .Select(bone => bone.name).ToHashSet();
                for (int piece = 0, rest = mix; piece < Pieces.Length; piece++, rest /= outfits.Length)
                {
                    var skin = Piece(outfits[rest % outfits.Length], Pieces[piece]);
                    Assert.AreEqual(skin.sharedMesh.bindposes.Length, skin.bones.Length, $"mix {mix}");
                    foreach (var bone in skin.bones) Assert.IsTrue(bones.Contains(bone.name), $"mix {mix} {bone.name}");
                }
            }
            Assert.AreEqual(81, mixes);
        }

        [Test]
        public void Rider_StandsUprightFacingForward()
        {
            var library = ArtLibrary.Load();
            foreach (var model in Outfits().Select(outfit => outfit.Model).Append(library.RiderBase))
            {
                var hips = Bone(model, "Hips").position;
                Assert.Greater(Bone(model, ":Head").position.y, hips.y + 0.3f, model.name);
                Assert.Greater(Bone(model, "LeftToeBase").position.z, Bone(model, "LeftFoot").position.z + 0.05f, model.name);
                Assert.Less(Bone(model, "LeftHand").position.x, hips.x - 0.2f, model.name);
                Assert.Less(Bone(model, "Board").position.magnitude, 0.01f, model.name);
            }
        }

        [Test]
        public void EveryBoard_HasAModel()
        {
            foreach (var board in Boards.All)
                Assert.AreEqual("board-" + board.Id, ArtLibrary.Load().Board(board.Id)?.name, board.Id);
        }

        [Test]
        public void Rocket_PointsForward()
        {
            var board = ArtLibrary.Load().Board(Boards.Rocket.Id).GetComponentInChildren<MeshFilter>();
            var points = board.sharedMesh.vertices.Select(board.transform.TransformPoint).ToArray();
            var nose = points.OrderByDescending(point => point.z).First();
            var tail = points.OrderBy(point => point.z).First();
            Assert.Less(Mathf.Abs(nose.x), 0.05f, "one point in the middle at the front");
            Assert.Greater(Mathf.Abs(tail.x), 0.08f, "two prongs at the back");
        }

        [Test]
        public void Boards_DifferInOutline()
        {
            float LengthToWidth(BoardDefinition board)
            {
                var size = ArtLibrary.Load().Board(board.Id).GetComponentInChildren<Renderer>().bounds.size;
                return size.z / size.x;
            }
            Assert.Greater(LengthToWidth(Boards.Rocket), 1.25f * LengthToWidth(Boards.Allround));
            Assert.Less(LengthToWidth(Boards.Carver), 0.8f * LengthToWidth(Boards.Allround));
        }
    }
}
