using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Hoverboard.Game.Art
{
    /// <summary>The rider's animations. The file of each is ArtLibrary.ClipId.</summary>
    public enum RiderClip
    {
        Ride, Crouch, Boost, Brake, LeanLeft, LeanRight, Air, Grab, Spin, Kickflip, Tailwhip,
        Backflip, Superman, Corkscrew, DoubleBack, Wobble, SpinOut, Crash, Cheer, MenuIdle
    }

    [Serializable]
    public sealed class OutfitArt
    {
        public string Id;
        public string DisplayName;
        public Color MainColor;
        public GameObject Model;
    }

    [Serializable]
    public sealed class BoardArt
    {
        public string Id;
        public GameObject Model;
    }

    [Serializable]
    public sealed class PropArt
    {
        public string Id;
        public GameObject Model;

        /// <summary>Metres from the pivot to the farthest point, seen from above.</summary>
        public float Radius;
        public float Height;
    }

    [Serializable]
    public sealed class ClipArt
    {
        public RiderClip Clip;
        public AnimationClip Animation;
    }

    [Serializable]
    public sealed class SoundArt
    {
        public string Id;
        public AudioClip Sound;
    }

    [Serializable]
    public sealed class TextureArt
    {
        public string Id;
        public Texture2D Picture;
    }

    [Serializable]
    public sealed class FontArt
    {
        public string Id;
        public Font Font;
    }

    /// <summary>
    /// Finds the game's art by id. ArtSetup fills it. A lookup for what isn't there is an
    /// error that names the id.
    /// </summary>
    public sealed class ArtLibrary : ScriptableObject
    {
        internal const string ResourceName = "ArtLibrary";

        [SerializeField] GameObject _riderBase;
        [SerializeField] OutfitArt[] _outfits = Array.Empty<OutfitArt>();
        [SerializeField] BoardArt[] _boards = Array.Empty<BoardArt>();
        [SerializeField] PropArt[] _props = Array.Empty<PropArt>();
        [SerializeField] ClipArt[] _clips = Array.Empty<ClipArt>();
        [SerializeField] SoundArt[] _sounds = Array.Empty<SoundArt>();
        [SerializeField] TextureArt[] _textures = Array.Empty<TextureArt>();
        [SerializeField] TextureArt[] _pictures = Array.Empty<TextureArt>();
        [SerializeField] FontArt[] _fonts = Array.Empty<FontArt>();

        public static ArtLibrary Load() => Found(Resources.Load<ArtLibrary>(ResourceName), ResourceName);

        public GameObject RiderBase
        {
            get => Found(_riderBase, "rider-base");
            internal set => _riderBase = value;
        }

        public IReadOnlyList<OutfitArt> Outfits
        {
            get => _outfits;
            internal set => _outfits = value.ToArray();
        }

        public IReadOnlyList<BoardArt> Boards
        {
            get => _boards;
            internal set => _boards = value.ToArray();
        }

        public IReadOnlyList<PropArt> Props
        {
            get => _props;
            internal set => _props = value.ToArray();
        }

        internal IReadOnlyList<ClipArt> Clips { set => _clips = value.ToArray(); }

        internal IReadOnlyList<SoundArt> Sounds { set => _sounds = value.ToArray(); }

        internal IReadOnlyList<TextureArt> Textures { set => _textures = value.ToArray(); }

        internal IReadOnlyList<TextureArt> Pictures { set => _pictures = value.ToArray(); }

        internal IReadOnlyList<FontArt> Fonts { set => _fonts = value.ToArray(); }

        /// <summary>Any index is fine: past the last outfit it starts again at the first.</summary>
        public OutfitArt Outfit(int index)
        {
            var count = _outfits.Length;
            if (count == 0) throw Missing("outfit " + index);
            var outfit = _outfits[(index % count + count) % count];
            Found(outfit.Model, outfit.Id);
            return outfit;
        }

        /// <summary>By the simulation's id: "allround" is the model board-allround.</summary>
        public GameObject Board(string boardId)
        {
            var id = "board-" + boardId;
            foreach (var board in _boards)
                if (board.Id == id) return Found(board.Model, id);
            throw Missing(id);
        }

        public PropArt Prop(string id)
        {
            foreach (var prop in _props)
            {
                if (prop.Id != id) continue;
                Found(prop.Model, id);
                return prop;
            }
            throw Missing(id);
        }

        public AnimationClip Clip(RiderClip clip)
        {
            foreach (var item in _clips)
                if (item.Clip == clip) return Found(item.Animation, ClipId(clip));
            throw Missing(ClipId(clip));
        }

        public AudioClip Sound(string id)
        {
            foreach (var sound in _sounds)
                if (sound.Id == id) return Found(sound.Sound, id);
            throw Missing(id);
        }

        /// <summary>A tile for the ground, the road or a wall.</summary>
        public Texture2D Texture(string id) => Find(_textures, id);

        /// <summary>A whole picture for the menus.</summary>
        public Texture2D Picture(string id) => Find(_pictures, id);

        public Font Font(string id)
        {
            foreach (var font in _fonts)
                if (font.Id == id) return Found(font.Font, id);
            throw Missing(id);
        }

        static Texture2D Find(TextureArt[] list, string id)
        {
            foreach (var texture in list)
                if (texture.Id == id) return Found(texture.Picture, id);
            throw Missing(id);
        }

        /// <summary>
        /// LeanLeft is clip-lean-left. The prefix keeps a clip's id apart from the sound's
        /// of the same name, since ids are unique in the manifest.
        /// </summary>
        public static string ClipId(RiderClip clip)
        {
            var id = new StringBuilder("clip");
            foreach (var letter in clip.ToString())
            {
                if (char.IsUpper(letter)) id.Append('-');
                id.Append(char.ToLowerInvariant(letter));
            }
            return id.ToString();
        }

        // Unity's own ==, since the editor puts an object that isn't one in empty fields.
        static T Found<T>(T item, string id) where T : UnityEngine.Object => item != null ? item : throw Missing(id);

        static InvalidOperationException Missing(string id) =>
            new InvalidOperationException($"{id} is not in the art library. Run Hoverboard > Rebuild Art Library.");
    }
}
