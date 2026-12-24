using System.Collections.Generic;
using System.Linq;
using GlideZero.Editor;
using GlideZero.Game.Art;
using NUnit.Framework;
using UnityEngine;

namespace GlideZero.Game.Tests
{
    /// <summary>
    /// Every model in the library against its manifest entry. That an entry's own numbers are
    /// within the game's limits is checked by tools/test.sh art.
    /// </summary>
    public class ArtBudgetTests
    {
        static IEnumerable<(string id, GameObject model)> Models()
        {
            var library = ArtLibrary.Load();
            if (library.RiderBase != null) yield return (library.RiderBase.name, library.RiderBase);
            foreach (var outfit in library.Outfits) yield return (outfit.Id, outfit.Model);
            foreach (var outfit in library.StreetOutfits) yield return (outfit.Id, outfit.Model);
            foreach (var board in library.Boards) yield return (board.Id, board.Model);
            foreach (var prop in library.Props) yield return (prop.Id, prop.Model);
        }

        /// <summary>A skinned renderer's own bounds follow a tilted bone, and so are too large.</summary>
        static Bounds BoundsOf(Renderer renderer)
        {
            if (!(renderer is SkinnedMeshRenderer skin)) return renderer.bounds;
            var toWorld = skin.bones[0].localToWorldMatrix * skin.sharedMesh.bindposes[0];
            var vertices = skin.sharedMesh.vertices;
            var bounds = new Bounds(toWorld.MultiplyPoint(vertices[0]), Vector3.zero);
            foreach (var vertex in vertices) bounds.Encapsulate(toWorld.MultiplyPoint(vertex));
            return bounds;
        }

        [Test]
        public void EveryModel_IsWithinItsBudget()
        {
            var entries = ArtManifest.Load().assets.ToDictionary(entry => entry.id);
            foreach (var (id, model) in Models())
            {
                Assert.IsTrue(entries.TryGetValue(id, out var entry), $"{id} is not in the manifest");
                Assert.IsNotNull(model, id);

                var meshes = model.GetComponentsInChildren<MeshFilter>().Select(m => m.sharedMesh)
                    .Concat(model.GetComponentsInChildren<SkinnedMeshRenderer>().Select(m => m.sharedMesh)).ToArray();
                var triangles = meshes.Sum(mesh =>
                    Enumerable.Range(0, mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i)) / 3);
                Assert.LessOrEqual(triangles, entry.triangles, id);

                var renderers = model.GetComponentsInChildren<Renderer>();
                var bounds = BoundsOf(renderers[0]);
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(BoundsOf(renderer));
                    // A street rider's skin is apart from the cloth, so that hands can match another face.
                    var materials = entry.Rig == ArtLibrary.StreetRig && (renderer.name == "Head" || renderer.name == "Top") ? 2 : 1;
                    Assert.AreEqual(materials, renderer.sharedMaterials.Length, $"{id}: materials of {renderer.name}");
                    var material = renderer.sharedMaterial;
                    Assert.AreEqual("GlideZero/Toon", material.shader.name, id);
                    Assert.IsNotNull(material.mainTexture, $"{id}: texture");
                    Assert.LessOrEqual(Mathf.Max(material.mainTexture.width, material.mainTexture.height),
                        entry.texturePixels, id);
                }

                if (entry.kind == "board") Assert.AreEqual(entry.lengthMetres, bounds.size.z, 0.02f * entry.lengthMetres, id);
                else Assert.AreEqual(entry.heightMetres, bounds.size.y, 0.02f * entry.heightMetres, id);
            }
        }

        [Test]
        public void EveryModelInTheManifest_IsInTheLibrary()
        {
            var inLibrary = Models().Select(model => model.id).ToArray();
            foreach (var entry in ArtManifest.Load().assets)
                if (entry.IsModel) CollectionAssert.Contains(inLibrary, entry.id, "run GlideZero > Rebuild Art Library");
        }

        [Test]
        public void EveryTextureInTheManifest_IsInTheLibrary_AndRepeats()
        {
            var library = ArtLibrary.Load();
            var textures = ArtManifest.Load().assets.Where(entry => entry.kind == "texture").ToArray();
            Assert.IsNotEmpty(textures);
            foreach (var entry in textures)
            {
                var texture = library.Texture(entry.id);
                Assert.IsNotNull(texture, $"{entry.id}: run GlideZero > Rebuild Art Library");
                Assert.AreEqual(TextureWrapMode.Repeat, texture.wrapMode, entry.id);
                Assert.LessOrEqual(Mathf.Max(texture.width, texture.height), 1024, entry.id);
            }
        }
    }
}
