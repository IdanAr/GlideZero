using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlideZero.Simulation;
using UnityEngine;

namespace GlideZero.Game.Art
{
    /// <summary>The rider's animations. The file of each is ArtLibrary.ClipId.</summary>
    public enum RiderClip
    {
        Ride, Crouch, Boost, Brake, LeanLeft, LeanRight, Air, Grab, Spin, Kickflip, Tailwhip,
        Backflip, Superman, Corkscrew, DoubleBack, Wobble, SpinOut, Crash, Cheer, MenuIdle,
        // The street riders' own. The library holds these as numbers, so new ones go at the end.
        DriftLeft, DriftRight, StumbleLeft, StumbleRight, Fall, GetUp, ShoveLeft, ShoveRight,
        /// <summary>Beside the board, facing the front.</summary>
        Stand
    }

    [Serializable]
    public sealed class OutfitArt
    {
        public string Id;
        public string DisplayName;
        public Color MainColor;
        /// <summary>Of the face, by which hands on somebody else's sleeves are tinted. Black when nobody said.</summary>
        public Color SkinColour;
        public GameObject Model;
        /// <summary>The skeleton it is on, which says which clips move it.</summary>
        public string Rig = ArtLibrary.ClassicRig;
        /// <summary>Every set of colours it comes in. The first is the model's own.</summary>
        public ColourArt[] Colours = Array.Empty<ColourArt>();

        /// <summary>What it mostly is in these colours, or in its own if it doesn't come in them.</summary>
        public Color ColourIn(int colours) => colours < Colours.Length ? Colours[colours].MainColor : MainColor;
    }

    [Serializable]
    public sealed class ColourArt
    {
        public string DisplayName;
        public Color MainColor;
        public Texture2D Picture;
    }

    [Serializable]
    public sealed class BoardArt
    {
        public string Id;
        public GameObject Model;
        /// <summary>
        /// Where a hand holds it when it stands on its tail beside a rider, on the edge nearer to
        /// them. From the middle of the deck: right, up and forward.
        /// </summary>
        public Vector3 Hold;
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
        public string Rig = ArtLibrary.ClassicRig;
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
        public const string ClassicRig = "hb_rig";
        public const string StreetRig = "street_rig";

        [SerializeField] GameObject _riderBase;
        [SerializeField] OutfitArt[] _outfits = Array.Empty<OutfitArt>();
        [SerializeField] OutfitArt[] _streetOutfits = Array.Empty<OutfitArt>();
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

        /// <summary>The riders of tracks with the street rules.</summary>
        public IReadOnlyList<OutfitArt> StreetOutfits
        {
            get => _streetOutfits;
            internal set => _streetOutfits = value.ToArray();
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
        public OutfitArt Outfit(int index, RidingRules rules = RidingRules.Classic)
        {
            var outfits = rules == RidingRules.Street ? _streetOutfits : _outfits;
            var count = outfits.Length;
            if (count == 0) throw Missing("outfit " + index);
            var outfit = outfits[(index % count + count) % count];
            Found(outfit.Model, outfit.Id);
            return outfit;
        }

        /// <summary>By the simulation's id: "allround" is the model board-allround.</summary>
        public GameObject Board(string boardId) => Found(BoardOf(boardId).Model, "board-" + boardId);

        public Vector3 Hold(string boardId) => BoardOf(boardId).Hold;

        BoardArt BoardOf(string boardId)
        {
            var id = "board-" + boardId;
            foreach (var board in _boards)
                if (board.Id == id) return board;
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

        /// <summary>A move the skeleton has no clip for is the nearest one it has.</summary>
        public AnimationClip Clip(RiderClip clip, string rig = ClassicRig)
        {
            foreach (var item in _clips)
                if (item.Clip == clip && item.Rig == rig) return Found(item.Animation, ClipId(clip, rig));
            var nearest = Nearest(clip);
            if (nearest == clip) throw Missing(ClipId(clip, rig));
            return Clip(nearest, rig);
        }

        static RiderClip Nearest(RiderClip clip)
        {
            switch (clip)
            {
                case RiderClip.DriftLeft:
                case RiderClip.ShoveLeft: return RiderClip.LeanLeft;
                case RiderClip.DriftRight:
                case RiderClip.ShoveRight: return RiderClip.LeanRight;
                case RiderClip.StumbleLeft:
                case RiderClip.StumbleRight: return RiderClip.Wobble;
                case RiderClip.Fall: return RiderClip.Crash;
                case RiderClip.GetUp: return RiderClip.Crouch;
                case RiderClip.Stand: return RiderClip.MenuIdle;
                default: return clip;
            }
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

        public bool HasPicture(string id)
        {
            foreach (var picture in _pictures)
                if (picture.Id == id) return true;
            return false;
        }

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
        public static string ClipId(RiderClip clip) => ClipId(clip, ClassicRig);

        /// <summary>The street riders' are clip-street-lean-left and so on.</summary>
        public static string ClipId(RiderClip clip, string rig)
        {
            var id = new StringBuilder(rig == StreetRig ? "clip-street" : "clip");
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
            new InvalidOperationException($"{id} is not in the art library. Run GlideZero > Rebuild Art Library.");
    }
}
