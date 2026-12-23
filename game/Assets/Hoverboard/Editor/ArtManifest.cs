using System;
using System.IO;
using UnityEngine;

namespace Hoverboard.Editor
{
    /// <summary>art/manifest.json, which tools/art/manifest.py checks. The names are the file's.</summary>
    [Serializable]
    public sealed class ArtManifest
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public string kind;
            public string displayName;
            public string mainColor;
            public float heightMetres;
            public float lengthMetres;
            public int triangles;
            public int texturePixels;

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
