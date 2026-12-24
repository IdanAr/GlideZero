using System.IO;
using System.Linq;
using GlideZero.Game.Views;
using UnityEditor;
using UnityEngine;

namespace GlideZero.Editor
{
    /// <summary>
    /// Imports the models, pictures and sounds that tools/art makes. Models come in: at their own size, in the toon material with
    /// the PNG of the same name, and ready for the outline.
    /// </summary>
    sealed class ArtPostprocessor : AssetPostprocessor
    {
        const string ArtFolder = "Assets/GlideZero/Art/";
        const string FixtureFolder = "Assets/GlideZero/Tests/Game/ArtFixtures/";
        const string ToonPath = ArtFolder + "Shaders/Toon.shader";
        const int LargestTexture = 2048;

        bool IsArt => assetPath.StartsWith(ArtFolder) || assetPath.StartsWith(FixtureFolder);

        bool IsIn(string folder) => assetPath.Contains($"/{folder}/");

        // Raise it whenever the code below changes, so models are imported again.
        public override uint GetVersion() => 5;

        void OnPreprocessModel()
        {
            if (!IsArt) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            if (IsIn("Riders"))
            {
                // Blender can't turn a skeleton to Unity's axes itself.
                importer.bakeAxisConversion = true;
                return;
            }

            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
        }

        void OnPreprocessTexture()
        {
            if (!IsArt) return;
            var importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = LargestTexture;
            importer.mipmapEnabled = true;
            if (IsIn("Pictures"))
            {
                // Screen-sized and 16:9: a power of two would squash them.
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                return;
            }
            if (!IsIn("Textures")) return;
            // Repeated over the ground, and seen at a slant.
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 8;
        }

        void OnPreprocessAudio()
        {
            if (!IsArt) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            // A minute of music would take 5 MB as it is. The effects are short, and must start at once.
            var music = Path.GetFileName(assetPath).StartsWith("music-");
            settings.loadType = music ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.6f;
            importer.defaultSampleSettings = settings;
        }

        void OnPostprocessModel(GameObject model)
        {
            if (!IsArt) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                OutlineMesh.WriteSmoothNormals(filter.sharedMesh);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                OutlineMesh.WriteSmoothNormals(skin.sharedMesh);

            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            // On a fresh checkout these may not be imported yet. Then Unity imports the model
            // again once they are, because it depends on them.
            var texturePath = Path.ChangeExtension(assetPath, ".png");
            context.DependsOnArtifact(ToonPath);
            context.DependsOnArtifact(texturePath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ToonPath);
            if (shader == null) return;

            var material = ViewMaterials.Toon(Path.GetFileNameWithoutExtension(assetPath), Color.white,
                outlinePixels: IsIn("Riders") || IsIn("Boards") ? 2f : 1f,
                map: AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath), shader: shader);
            // Seen from the side, a rim would cover the whole of a flat deck.
            if (IsIn("Boards")) material.SetFloat("_RimStrength", 0f);
            context.AddObjectToAsset("Toon", material);
            foreach (var renderer in renderers)
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
        }
    }
}
