using System;
using System.IO;
using System.Linq;
using Hoverboard.Game.Art;
using UnityEditor;
using UnityEngine;

namespace Hoverboard.Editor
{
    /// <summary>Fills the art library from the manifest and the files in the Art folder.</summary>
    public static class ArtSetup
    {
        const string ArtFolder = "Assets/Hoverboard/Art";
        const string LibraryPath = ArtFolder + "/Resources/" + ArtLibrary.ResourceName + ".asset";

        [MenuItem("Hoverboard/Rebuild Art Library")]
        public static void Rebuild()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LibraryPath));
            AssetDatabase.Refresh();
            var library = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            Fill(library, ArtFolder, ArtManifest.Load());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Outfits keep the manifest's order. A file that is missing stops it.</summary>
        internal static void Fill(ArtLibrary library, string folder, ArtManifest manifest)
        {
            ArtManifest.Entry[] Of(string kind) => manifest.assets.Where(entry => entry.kind == kind).ToArray();
            GameObject Model(string subfolder, string id) => Load<GameObject>($"{folder}/{subfolder}/{id}.fbx");

            // Everything is found before anything changes, so a failure leaves the library whole.
            var rider = Of("rider").SingleOrDefault();
            var riderBase = rider == null ? null : Model("Riders", rider.id);
            var outfits = Of("outfit").Select(entry => new OutfitArt
            {
                Id = entry.id,
                DisplayName = entry.displayName,
                MainColor = Colour(entry),
                Model = Model("Riders", entry.id),
                Rig = entry.Rig
            }).ToArray();
            var boards = Of("board").Select(entry =>
                new BoardArt { Id = entry.id, Model = Model("Boards", entry.id) }).ToArray();
            var props = Of("prop").Select(entry => Measure(entry.id, Model("Props", entry.id))).ToArray();
            var clips = Of("clip").Select(entry => new ClipArt
            {
                Clip = ClipOf(entry.id, entry.Rig),
                Rig = entry.Rig,
                Animation = Load<AnimationClip>($"{folder}/Riders/{entry.id}.fbx")
            }).ToArray();
            var sounds = Of("sound").Select(entry =>
                new SoundArt { Id = entry.id, Sound = Load<AudioClip>($"{folder}/Sounds/{entry.id}.wav") }).ToArray();
            var textures = Of("texture").Select(entry =>
                new TextureArt { Id = entry.id, Picture = Load<Texture2D>($"{folder}/Textures/{entry.id}.png") }).ToArray();

            var pictures = Of("picture").Select(entry =>
                new TextureArt { Id = entry.id, Picture = Load<Texture2D>($"{folder}/Pictures/{entry.id}.png") }).ToArray();
            var fonts = Of("font").Select(entry =>
                new FontArt { Id = entry.id, Font = Load<Font>($"{folder}/Fonts/{entry.id}.ttf") }).ToArray();

            library.RiderBase = riderBase;
            library.Outfits = outfits.Where(outfit => outfit.Rig != ArtLibrary.StreetRig).ToArray();
            library.StreetOutfits = outfits.Where(outfit => outfit.Rig == ArtLibrary.StreetRig).ToArray();
            library.Boards = boards;
            library.Props = props;
            library.Clips = clips;
            library.Sounds = sounds;
            library.Textures = textures;
            library.Pictures = pictures;
            library.Fonts = fonts;
        }

        static T Load<T>(string path) where T : UnityEngine.Object
        {
            // Unity adds a preview copy of each animation, which isn't for the game.
            var asset = AssetDatabase.LoadAllAssetsAtPath(path).OfType<T>()
                .FirstOrDefault(found => !found.name.StartsWith("__preview__") && !IsChild(found));
            if (asset == null) throw new InvalidOperationException($"No {typeof(T).Name} at {path}.");
            return asset;
        }

        static bool IsChild(UnityEngine.Object found) =>
            found is GameObject item && item.transform.parent != null;

        static RiderClip ClipOf(string id, string rig)
        {
            foreach (RiderClip clip in Enum.GetValues(typeof(RiderClip)))
                if (ArtLibrary.ClipId(clip, rig) == id) return clip;
            throw new InvalidOperationException($"{id} is not the id of a RiderClip for {rig}.");
        }

        static Color Colour(ArtManifest.Entry entry)
        {
            if (!ColorUtility.TryParseHtmlString(entry.mainColor, out var colour))
                throw new InvalidOperationException($"{entry.id}: mainColor '{entry.mainColor}' is not a colour.");
            return colour;
        }

        static PropArt Measure(string id, GameObject model)
        {
            var radius = 0f;
            var height = 0f;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var point = filter.transform.TransformPoint(vertex);
                    radius = Mathf.Max(radius, new Vector2(point.x, point.z).magnitude);
                    height = Mathf.Max(height, point.y);
                }
            return new PropArt { Id = id, Model = model, Radius = radius, Height = height };
        }
    }
}
