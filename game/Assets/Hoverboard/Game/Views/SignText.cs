using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Keeps a sign's copy of the font material pointing at the font's atlas, which
    /// Unity rebuilds when other text asks for new characters.
    /// </summary>
    [ExecuteAlways]
    sealed class SignText : MonoBehaviour
    {
        Font _font;
        Material _material;

        public void Init(Font font, Material material)
        {
            _font = font;
            _material = material;
        }

        void OnEnable() => Font.textureRebuilt += Refresh;

        void OnDisable() => Font.textureRebuilt -= Refresh;

        void Refresh(Font rebuilt)
        {
            if (rebuilt == _font && _material != null) _material.mainTexture = _font.material.mainTexture;
        }
    }
}
