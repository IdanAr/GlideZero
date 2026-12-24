using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Editor;
using GlideZero.Game.Art;
using GlideZero.Game.Audio;
using GlideZero.Game.Views;
using GlideZero.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    public class ArtLibraryTests
    {
        const string Fixture = "Assets/GlideZero/Tests/Game/ArtFixtures/Props/test-ball.fbx";

        readonly ViewTestObjects _made = new ViewTestObjects();

        [TearDown]
        public void TearDown() => _made.DestroyAll();

        ArtLibrary Library(params string[] outfits)
        {
            var library = _made.Add(ScriptableObject.CreateInstance<ArtLibrary>());
            library.Outfits = outfits.Select(id => new OutfitArt { Id = id, Model = _made.Add(new GameObject(id)) }).ToArray();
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
        public void Missing_IsAnErrorThatNamesTheId()
        {
            var library = Library();
            void Names(string id, TestDelegate find) =>
                StringAssert.Contains(id, Assert.Throws<InvalidOperationException>(find, id).Message);
            Names("rider-base", () => _ = library.RiderBase);
            Names("outfit", () => library.Outfit(0));
            Names("board-allround", () => library.Board("allround"));
            Names("board-allround", () => library.Hold("allround"));
            Names("clip-lean-left", () => library.Clip(RiderClip.LeanLeft));
            Names("prop-bench", () => library.Prop("prop-bench"));
            Names("sound-boost", () => library.Sound("sound-boost"));
            Names("road-day", () => library.Texture("road-day"));
            Names("picture-neon", () => library.Picture("picture-neon"));
            Names("font-body", () => library.Font("font-body"));

            // Listed, but its file is gone.
            library.Props = new[] { new PropArt { Id = "prop-bench" } };
            Names("prop-bench", () => library.Prop("prop-bench"));
            library.Outfits = new[] { new OutfitArt { Id = "outfit-red" } };
            Names("outfit-red", () => library.Outfit(0));
        }

        /// <summary>Long and forward on every board, with something on it that can glow, and a place to hold it.</summary>
        [Test]
        public void EveryBoard_GlowsAndCanBeHeld()
        {
            var library = ArtLibrary.Load();
            foreach (var board in Boards.All)
            {
                var parts = library.Board(board.Id).GetComponentsInChildren<MeshFilter>();
                CollectionAssert.AreEquivalent(new[] { "board-" + board.Id, RiderModel.GlowPart }, parts.Select(part => part.name));
                var points = parts.SelectMany(part => part.sharedMesh.vertices.Select(part.transform.TransformPoint)).ToArray();
                var hold = library.Hold(board.Id);
                Assert.AreEqual(points.Where(p => Mathf.Abs(p.z - hold.z) < 0.05f).Max(p => p.x), hold.x, 0.01f, board.Id);
                Assert.That(hold.y, Is.InRange(points.Min(p => p.y), 0f), board.Id);
            }
            float Width(float from, float to) => library.Board("rocket").GetComponentsInChildren<MeshFilter>()
                .SelectMany(part => part.sharedMesh.vertices.Select(part.transform.TransformPoint))
                .Where(p => p.z >= from && p.z <= to).Max(p => Mathf.Abs(p.x));
            Assert.Less(Width(1.05f, 1.2f), 0.6f * Width(-1.2f, -1.05f), "the rocket's nose is at the front");
        }

        [Test]
        public void Library_IsComplete()
        {
            var library = ArtLibrary.Load();
            Assert.IsNotNull(library.RiderBase);
            Assert.AreEqual(3, library.Outfits.Count);
            for (var i = 0; i < library.Outfits.Count; i++) Assert.IsNotNull(library.Outfit(i).Model);
            foreach (var board in Boards.All) Assert.IsNotNull(library.Board(board.Id));
            foreach (RiderClip clip in Enum.GetValues(typeof(RiderClip))) Assert.IsNotNull(library.Clip(clip));
            foreach (var track in TrackLibrary.All)
            {
                foreach (var id in SceneryThemes.Of(track).PropIds) Assert.IsNotNull(library.Prop(id).Model);
                Assert.IsNotNull(library.Sound(GameSounds.MusicFor(track.Id)));
            }
            Assert.IsNotNull(library.Prop(ItemBoxView.ArtId).Model);
            foreach (SimEventType type in Enum.GetValues(typeof(SimEventType)))
                if (!GameSounds.Silent.Contains(type)) Assert.IsNotNull(library.Sound(GameSounds.SoundFor(type, 1)));
        }

        [TestCase("picture-")]
        [TestCase("backdrop-")]
        public void EveryTrack_HasPicturesOfItsOwn(string kind)
        {
            var library = ArtLibrary.Load();
            foreach (var track in TrackLibrary.All) Assert.IsNotNull(library.Picture(kind + track.Id), track.Id);
            var seen = new Dictionary<string, string>();
            foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "GlideZero/Art/Pictures"), kind + "*.png"))
            {
                var bytes = Convert.ToBase64String(File.ReadAllBytes(file));
                Assert.IsFalse(seen.TryGetValue(bytes, out var other), $"{file} is the same as {other}");
                seen[bytes] = file;
            }
        }

        [Test]
        public void EveryShippedFile_IsInTheManifest()
        {
            var ids = ArtManifest.Load().assets.SelectMany(entry => entry.Files).ToArray();
            // Written for this project, not made by a tool. The licence belongs to the fonts.
            var ours = new[] { ".meta", ".shader", ".hlsl", ".asset", ".txt" };
            var art = Path.Combine(Application.dataPath, "GlideZero/Art");
            var files = Directory.GetFiles(art, "*", SearchOption.AllDirectories)
                .Where(file => !Path.GetFileName(file).StartsWith(".") && !ours.Contains(Path.GetExtension(file)))
                .ToArray();
            Assert.Greater(files.Length, 100);
            foreach (var file in files) CollectionAssert.Contains(ids, Path.GetFileNameWithoutExtension(file), file);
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
            Assert.AreEqual("GlideZero/Toon", material.shader.name);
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
            ArtSetup.Fill(library, "Assets/GlideZero/Tests/Game/ArtFixtures", Manifest("test-ball"));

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
                ArtSetup.Fill(library, "Assets/GlideZero/Tests/Game/ArtFixtures", Manifest("no-such-prop")));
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
