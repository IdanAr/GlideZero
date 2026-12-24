using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using GlideZero.Game.UI;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>Any street rider's head with anybody's clothes.</summary>
    public class MixedRiderTests
    {
        static readonly string[] Pieces = { "Head", "Top", "Legs", "Shoes" };
        static readonly RiderLook Mixed = new RiderLook(0, new Worn(1, 1), new Worn(2, 0), new Worn(3, 1));

        readonly ViewTestObjects _made = new ViewTestObjects();
        ArtLibrary _art;

        [SetUp]
        public void SetUp() => _art = ArtLibrary.Load();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        RiderModel Make(RiderLook look) =>
            RiderModel.Create(_made.Add(new GameObject("Place")).transform, _art, look, "allround", RidingRules.Street);

        RiderView Race(RiderLook look, bool night)
        {
            var view = _made.Add(new GameObject("Rider")).AddComponent<RiderView>();
            view.Init(TrackLibrary.BackAlleys(), new RiderEntry
            {
                Name = "rider", Board = Boards.Allround, Loadout = new[] { 0, 1, 2, 3 }, Look = look
            }, 0, night);
            return view;
        }

        static SkinnedMeshRenderer Piece(Component model, string piece) =>
            model.GetComponentsInChildren<SkinnedMeshRenderer>().Single(skin => skin.name == piece);

        SkinnedMeshRenderer Original(int outfit, string piece) => Piece(_art.StreetOutfits[outfit].Model.transform, piece);

        static IEnumerable<RiderLook> EveryMix()
        {
            for (var i = 0; i < 256; i++)
                yield return new RiderLook(i % 4, new Worn(i / 4 % 4, 0), new Worn(i / 16 % 4, 0), new Worn(i / 64, 0));
        }

        [Test]
        public void EveryStreetRider_IsCutIntoTheSameFourPieces()
        {
            foreach (var outfit in _art.StreetOutfits)
                CollectionAssert.AreEquivalent(Pieces,
                    outfit.Model.GetComponentsInChildren<SkinnedMeshRenderer>().Select(skin => skin.name), outfit.Id);
        }

        [Test]
        public void Mix_ShowsEachPieceFromItsOwnRider()
        {
            var model = Make(Mixed);
            Assert.AreEqual(4, model.GetComponentsInChildren<SkinnedMeshRenderer>().Length);
            foreach (var (piece, outfit, colours) in new[] { ("Head", 0, 0), ("Top", 1, 1), ("Legs", 2, 0), ("Shoes", 3, 1) })
            {
                var skin = Piece(model, piece);
                Assert.AreSame(Original(outfit, piece).sharedMesh, skin.sharedMesh, piece);
                Assert.AreEqual(skin.sharedMesh.subMeshCount, skin.sharedMaterials.Length, piece);
                foreach (var material in skin.sharedMaterials)
                    Assert.AreSame(_art.StreetOutfits[outfit].Colours[colours].Picture, material.mainTexture, piece);
            }
        }

        /// <summary>The clothes come in other colours, and faces don't.</summary>
        [Test]
        public void Head_KeepsItsFirstColours([Values(0, 1, 2, 3)] int head)
        {
            foreach (var material in Piece(Make(RiderLook.Whole(head, 1)), "Head").sharedMaterials)
                Assert.AreSame(_art.StreetOutfits[head].Colours[0].Picture, material.mainTexture);
        }

        [Test]
        public void AnyMix_BindsToOneSkeleton()
        {
            foreach (var look in EveryMix())
            {
                var model = Make(look);
                var own = new HashSet<Transform>(model.GetComponentsInChildren<Transform>());
                foreach (var (piece, outfit) in new[] { ("Head", look.Head), ("Top", look.Top.Outfit), ("Legs", look.Legs.Outfit), ("Shoes", look.Shoes.Outfit) })
                {
                    var skin = Piece(model, piece);
                    var original = Original(outfit, piece);
                    Assert.AreSame(original.sharedMesh, skin.sharedMesh, $"{look}: {piece}");
                    CollectionAssert.AreEqual(original.bones.Select(bone => bone.name), skin.bones.Select(bone => bone.name), $"{look}: {piece}");
                    Assert.IsTrue(skin.bones.All(own.Contains) && own.Contains(skin.rootBone), $"{look}: {piece}");
                }
                UnityEngine.Object.DestroyImmediate(model.gameObject);
            }
        }

        /// <summary>Clothes on somebody else are where they are on their own rider, in every move.</summary>
        [Test]
        public void Mix_MovesInEveryClip()
        {
            var mixed = Make(Mixed);
            var owners = new[] { 0, 1, 2, 3 }.Select(i => Make(RiderLook.Whole(i))).ToArray();
            var baked = _made.Add(new Mesh());
            Vector3[] Points(SkinnedMeshRenderer skin)
            {
                skin.BakeMesh(baked);
                return baked.vertices.Where((_, i) => i % 50 == 0).Select(skin.transform.TransformPoint).ToArray();
            }
            foreach (RiderClip clip in Enum.GetValues(typeof(RiderClip)))
            {
                var pose = new RiderPose(clip, 0.4f, 1f, false);
                foreach (var model in owners.Append(mixed))
                    for (var i = 0; i < 12; i++) model.Show(in pose, 0.05f);
                for (var i = 0; i < 4; i++)
                {
                    var expected = Points(Piece(owners[i], Pieces[i]));
                    var points = Points(Piece(mixed, Pieces[i]));
                    Assert.Greater(points.Length, 10);
                    for (var p = 0; p < points.Length; p++)
                        Assert.Less(Vector3.Distance(expected[p], points[p]), 0.002f, $"{clip} {Pieces[i]}");
                }
            }
        }

        [Test]
        public void Hands_HaveTheColourOfTheHead([Values] bool night)
        {
            for (var head = 0; head < 4; head++)
            for (var top = 0; top < 4; top++)
            {
                var skins = Piece(Race(new RiderLook(head, new Worn(top, 1), new Worn(top, 0), new Worn(0, 0)), night), "Top").sharedMaterials;
                Assert.AreEqual(2, skins.Length);
                Assert.AreEqual(Color.white, skins[0].color, "cloth stays as it is");
                var painted = _art.StreetOutfits[top].SkinColour;
                var expected = _art.StreetOutfits[head].SkinColour;
                var light = skins[1].GetColor("_EmissionColor");
                for (var channel = 0; channel < 3; channel++)
                {
                    Assert.AreEqual(expected[channel], painted[channel] * skins[1].color[channel], 0.01f, $"head {head}, top {top}");
                    if (night) Assert.AreEqual(skins[1].color.linear[channel] * RiderView.ModelNightGlow, light[channel], 0.01f, "at night too");
                }
            }
        }

        [Test]
        public void SkinColours_AreThoseOfTheFaces()
        {
            CollectionAssert.AllItemsAreUnique(_art.StreetOutfits.Select(outfit => outfit.SkinColour));
            foreach (var outfit in _art.StreetOutfits)
            {
                Color.RGBToHSV(outfit.SkinColour, out var hue, out _, out var bright);
                Assert.That(hue, Is.InRange(0.02f, 0.12f), outfit.Id);
                Assert.Greater(bright, 0.8f, outfit.Id);
            }
        }

        /// <summary>The second material of a top is on its hands, and not on its cloth.</summary>
        [Test]
        public void TheSecondMaterialOfATop_IsItsSkin([Values(0, 1, 2)] int outfit)
        {
            var art = _art.StreetOutfits[outfit];
            var picture = _made.Add(new Texture2D(2, 2));
            picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(art.Colours[0].Picture)));
            var mesh = Original(outfit, "Top").sharedMesh;
            float ShareOfSkin(int submesh)
            {
                var corners = mesh.GetTriangles(submesh);
                var count = 0;
                for (var i = 0; i < corners.Length; i += 3)
                {
                    var at = (mesh.uv[corners[i]] + mesh.uv[corners[i + 1]] + mesh.uv[corners[i + 2]]) / 3f;
                    var paint = picture.GetPixelBilinear(at.x, at.y);
                    if (Mathf.Abs(paint.r - art.SkinColour.r) + Mathf.Abs(paint.g - art.SkinColour.g) + Mathf.Abs(paint.b - art.SkinColour.b) < 0.35f) count++;
                }
                return count / (corners.Length / 3f);
            }
            Assert.AreEqual(2, mesh.subMeshCount);
            Assert.Greater(ShareOfSkin(1), 0.8f);
            Assert.Less(ShareOfSkin(0), 0.1f);
        }

        [Test]
        public void Board_GlowsLikeTheTop()
        {
            var view = Race(new RiderLook(0, new Worn(2, 0), new Worn(1, 0), new Worn(1, 0)), false);
            Assert.AreEqual(_art.StreetOutfits[2].MainColor, view.BodyColor);
            var glow = view.Model.Board.GetComponentsInChildren<Renderer>().Single(part => part.name == RiderModel.GlowPart);
            for (var channel = 0; channel < 3; channel++)
                Assert.AreEqual(view.BodyColor[channel], glow.sharedMaterial.color[channel], 0.005f);
        }

        [Test]
        public void Whole_LooksLikeTheRiderBefore([Values(0, 1, 2, 3)] int outfit)
        {
            var model = Make(RiderLook.Whole(outfit));
            foreach (var piece in Pieces)
            {
                Assert.AreSame(Original(outfit, piece).sharedMesh, Piece(model, piece).sharedMesh);
                CollectionAssert.AreEqual(Original(outfit, piece).sharedMaterials, Piece(model, piece).sharedMaterials);
            }
        }

        [Test]
        public void SkyPark_KeepsItsOldRiders([Values(0, 1, 2)] int outfit)
        {
            var model = RiderModel.Create(_made.Add(new GameObject("Place")).transform, _art, RiderLook.Whole(outfit), "allround");
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var original = Piece(_art.Outfits[outfit].Model.transform, skin.name);
                Assert.AreSame(original.sharedMesh, skin.sharedMesh);
                CollectionAssert.AreEqual(original.sharedMaterials, skin.sharedMaterials);
            }
        }

        [Test]
        public void Mix_LeavesNothingBehind()
        {
            var stage = MenuStage.Create(_made.Add(new GameObject("Menu")).transform, _art, TrickCatalog.Default, null);
            stage.gameObject.SetActive(true);
            static int Count() => Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length;
            void Wear(int i) => stage.Wear("allround",
                new RiderLook(i % 4, new Worn((i + 1) % 4, 1), new Worn((i + 2) % 4, 1), new Worn((i + 3) % 4, 1)), RidingRules.Street);
            // Everything of the art has been loaded once.
            for (var i = 0; i < 4; i++) Wear(i);
            var before = Count();
            for (var i = 0; i < 100; i++) Wear(i);
            Assert.AreEqual(before, Count());
            Assert.AreEqual(1, stage.GetComponentsInChildren<RiderModel>(true).Length);
        }
    }
}
