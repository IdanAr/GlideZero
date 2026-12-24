using System;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using UnityEditor;
using UnityEngine;

namespace GlideZero.Editor
{
    /// <summary>Fills the art library from the manifest and the files in the Art folder.</summary>
    public static class ArtSetup
    {
        const string ArtFolder = "Assets/GlideZero/Art";
        const string LibraryPath = ArtFolder + "/Resources/" + ArtLibrary.ResourceName + ".asset";

        [MenuItem("GlideZero/Rebuild Art Library")]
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
                MainColor = Colour(entry.id, entry.mainColor),
                SkinColour = Skin(entry),
                Model = Model("Riders", entry.id),
                Rig = entry.Rig,
                Colours = Colours(entry, id => Load<Texture2D>($"{folder}/Riders/{id}.png"))
            }).ToArray();
            var boards = Of("board").Select(entry =>
                new BoardArt { Id = entry.id, Model = Model("Boards", entry.id), Hold = Point(entry.id, entry.hold) }).ToArray();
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

        static ColourArt[] Colours(ArtManifest.Entry entry, Func<string, Texture2D> picture) =>
            entry.colourways.Select((way, i) => new ColourArt
            {
                DisplayName = way.displayName,
                MainColor = Colour(entry.id, way.mainColor),
                Picture = picture(entry.ColourwayFile(i))
            }).Prepend(new ColourArt
            {
                DisplayName = entry.colourName,
                MainColor = Colour(entry.id, entry.mainColor),
                Picture = picture(entry.id)
            }).ToArray();

        /// <summary>The old riders never wear each other's clothes, and don't say.</summary>
        static Color Skin(ArtManifest.Entry entry)
        {
            if (entry.colours.skin.Length > 0) return Colour(entry.id, entry.colours.skin[0]);
            if (entry.Rig == ArtLibrary.StreetRig) throw new InvalidOperationException($"{entry.id}: no skin colour.");
            return default;
        }

        static Vector3 Point(string id, float[] place)
        {
            if (place == null || place.Length != 3) throw new InvalidOperationException($"{id}: hold must be three numbers.");
            return new Vector3(place[0], place[1], place[2]);
        }

        static Color Colour(string id, string html)
        {
            if (!ColorUtility.TryParseHtmlString(html, out var colour))
                throw new InvalidOperationException($"{id}: '{html}' is not a colour.");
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
