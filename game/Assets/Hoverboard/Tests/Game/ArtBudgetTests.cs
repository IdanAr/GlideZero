using System.Collections.Generic;
using System.Linq;
using Hoverboard.Editor;
using Hoverboard.Game.Art;
using NUnit.Framework;
using UnityEngine;

namespace Hoverboard.Game.Tests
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
            foreach (var board in library.Boards) yield return (board.Id, board.Model);
            foreach (var prop in library.Props) yield return (prop.Id, prop.Model);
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
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                    Assert.AreEqual(1, renderer.sharedMaterials.Length, $"{id}: materials of {renderer.name}");
                    var material = renderer.sharedMaterial;
                    Assert.AreEqual("Hoverboard/Toon", material.shader.name, id);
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
                if (entry.IsModel) CollectionAssert.Contains(inLibrary, entry.id, "run Hoverboard > Rebuild Art Library");
        }
    }
}
