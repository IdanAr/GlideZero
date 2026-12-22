using System.Collections.Generic;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Destroys the meshes and materials made for a GameObject when it goes. Unity
    /// doesn't free them by itself, and each race builds a new set.
    /// </summary>
    [ExecuteAlways]
    sealed class GeneratedAssets : MonoBehaviour
    {
        readonly List<Object> _assets = new List<Object>();

        public T Own<T>(T asset) where T : Object
        {
            _assets.Add(asset);
            return asset;
        }

        void OnDestroy()
        {
            foreach (var asset in _assets) ViewMaterials.Destroy(asset);
            _assets.Clear();
        }
    }
}
