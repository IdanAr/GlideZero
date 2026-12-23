using System;
using System.Linq;
using Hoverboard.Editor;
using Hoverboard.Game.Art;
using Hoverboard.Game.Views;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hoverboard.Game.Tests
{
    public class ArtLibraryTests
    {
        const string Fixture = "Assets/Hoverboard/Tests/Game/ArtFixtures/Props/test-ball.fbx";

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        ArtLibrary Library(params string[] outfits)
        {
            var library = _made.Add(ScriptableObject.CreateInstance<ArtLibrary>());
            library.Outfits = outfits.Select(id => new OutfitArt { Id = id }).ToArray();
            return library;
        }

        [Test]
        public void Library_Loads() => Assert.IsNotNull(ArtLibrary.Load());

        [TestCase(0, "a")]
        [TestCase(2, "c")]
        [TestCase(4, "b")]
        [TestCase(-1, "c")]
        public void Outfit_WrapsAround(int index, string expected) =>
            Assert.AreEqual(expected, Library("a", "b", "c").Outfit(index).Id);

        [Test]
        public void Missing_ReturnsNull()
        {
            var library = Library();
            Assert.IsNull(library.RiderBase);
            Assert.IsNull(library.Outfit(0));
            Assert.IsNull(library.Board("allround"));
            Assert.IsNull(library.Clip(RiderClip.Ride));
            Assert.IsNull(library.Prop("bench"));
            Assert.IsNull(library.Sound("boost"));
            Assert.IsNull(library.Texture("road-day"));
        }

        [Test]
        public void EveryClip_HasItsOwnFileName()
        {
            var ids = Enum.GetValues(typeof(RiderClip)).Cast<RiderClip>().Select(ArtLibrary.ClipId).ToArray();
            CollectionAssert.AllItemsAreUnique(ids);
            CollectionAssert.Contains(ids, "clip-lean-left");
            CollectionAssert.Contains(ids, "clip-ride");
        }

        [Test]
        public void ImportedModel_IsToonWithItsTexture()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<GameObject>(Fixture).GetComponentInChildren<MeshRenderer>();
            Assert.AreEqual(1, renderer.sharedMaterials.Length);
            var material = renderer.sharedMaterial;
            Assert.AreEqual("Hoverboard/Toon", material.shader.name);
            Assert.IsNotNull(material.mainTexture);
            Assert.AreEqual("test-ball", material.mainTexture.name);
            Assert.IsTrue(ViewMaterials.OutlineEnabled(material));
            Assert.AreEqual(1f, material.GetFloat("_OutlinePixels"));
        }

        [Test]
        public void ImportedModel_StandsUprightAtItsSize_WithoutATransform()
        {
            var filter = AssetDatabase.LoadAssetAtPath<GameObject>(Fixture).GetComponentInChildren<MeshFilter>();
            Assert.Less(Quaternion.Angle(Quaternion.identity, filter.transform.rotation), 0.01f);
            Assert.Less(Vector3.Distance(Vector3.one, filter.transform.lossyScale), 1e-4f);

            var bounds = filter.sharedMesh.bounds;
            Assert.AreEqual(1.5f, bounds.size.y, 0.015f);
            Assert.AreEqual(0f, bounds.min.y, 0.001f);
            Assert.AreEqual(0f, bounds.center.x, 0.001f);
        }

        static ArtManifest Manifest(string id) => new ArtManifest
        {
            assets = new[] { new ArtManifest.Entry { id = id, kind = "prop" } }
        };

        [Test]
        public void Fill_FindsAndMeasuresAProp()
        {
            var library = Library();
            ArtSetup.Fill(library, "Assets/Hoverboard/Tests/Game/ArtFixtures", Manifest("test-ball"));

            var prop = library.Prop("test-ball");
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<GameObject>(Fixture), prop.Model);
            Assert.AreEqual(1.5f, prop.Height, 0.015f);
            // 1.51 m wide and 1.72 m long, so the farthest point is at the nose.
            Assert.That(prop.Radius, Is.InRange(0.85f, 1f));
        }

        [Test]
        public void Fill_StopsAtAMissingFile_AndKeepsTheLibrary()
        {
            var library = Library("a");
            var error = Assert.Throws<InvalidOperationException>(() =>
                ArtSetup.Fill(library, "Assets/Hoverboard/Tests/Game/ArtFixtures", Manifest("no-such-prop")));
            StringAssert.Contains("no-such-prop", error.Message);
            Assert.AreEqual("a", library.Outfit(0).Id);
        }

        // The test model is a ball with a flat square nose, which faces the front of the raw file.
        [Test]
        public void ImportedModel_FacesForward()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(Fixture).GetComponentInChildren<MeshFilter>().sharedMesh;
            // Unity stores a point again for each hard edge and texture seam it is on.
            var points = mesh.vertices.Distinct().ToArray();
            var ahead = points.Count(v => v.z > mesh.bounds.max.z - 0.001f);
            var behind = points.Count(v => v.z < mesh.bounds.min.z + 0.001f);
            Assert.GreaterOrEqual(ahead, 4, "the corners of the nose");
            Assert.Less(behind, 4);
        }

        [Test]
        public void ImportedModel_HasSmoothedNormalsForTheOutline()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<GameObject>(Fixture).GetComponentInChildren<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var tangents = mesh.tangents;
            Assert.AreEqual(vertices.Length, tangents.Length);
            foreach (var place in Enumerable.Range(0, vertices.Length).GroupBy(i => vertices[i]))
                Assert.AreEqual(1, place.Select(i => tangents[i]).Distinct().Count(), $"one direction at {place.Key}");
        }
    }
}
