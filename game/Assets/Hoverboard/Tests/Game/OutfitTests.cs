using System.Collections.Generic;
using System.Linq;
using Hoverboard.Game.Art;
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
        public void ThereAreOutfits() => Assert.GreaterOrEqual(Outfits().Count(), 2);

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
        public void Board_IsFoundByTheSimulationsId() =>
            Assert.AreEqual("board-allround", ArtLibrary.Load().Board("allround").name);
    }
}
