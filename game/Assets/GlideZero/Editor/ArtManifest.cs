using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlideZero.Game.Art;
using UnityEngine;

namespace GlideZero.Editor
{
    /// <summary>art/manifest.json, which tools/art/manifest.py checks. The names are the file's.</summary>
    [Serializable]
    public sealed class ArtManifest
    {
        [Serializable]
        public sealed class Colourway
        {
            public string displayName;
            public string mainColor;
        }

        /// <summary>What a rider was painted with, the lightest first. Only the skin is asked for here.</summary>
        [Serializable]
        public sealed class Paint
        {
            public string[] skin = Array.Empty<string>();
        }

        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string kind;
            public string displayName;
            public string mainColor;
            /// <summary>The skeleton of an outfit or a clip. The first one's isn't written down.</summary>
            public string rig;
            public float heightMetres;
            public float lengthMetres;
            /// <summary>Where a hand holds a board: right, up and forward.</summary>
            public float[] hold;
            public int triangles;
            public int texturePixels;

            /// <summary>What the outfit's own colours are called, when it comes in others too.</summary>
            public string colourName;
            public Paint colours = new Paint();
            public Colourway[] colourways = Array.Empty<Colourway>();

            public string Rig => string.IsNullOrEmpty(rig) ? ArtLibrary.ClassicRig : rig;

            /// <summary>The picture of the second colours is number 2.</summary>
            public string ColourwayFile(int colourway) => $"{id}-{colourway + 2}";

            /// <summary>The names of the files made for it.</summary>
            public IEnumerable<string> Files => colourways.Select((_, i) => ColourwayFile(i)).Prepend(id);

            public bool IsModel => kind == "rider" || kind == "outfit" || kind == "board" || kind == "prop";
        }

        public Entry[] assets = Array.Empty<Entry>();

        public static ArtManifest Load()
        {
            var path = Path.Combine(Application.dataPath, "../../art/manifest.json");
            return JsonUtility.FromJson<ArtManifest>(File.ReadAllText(path));
        }
    }
}
