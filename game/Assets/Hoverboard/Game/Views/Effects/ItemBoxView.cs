using System.Collections.Generic;
using Hoverboard.Game.Art;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>A prize box that turns and bobs over the road, and pops up when it comes back.</summary>
    sealed class ItemBoxView : MonoBehaviour
    {
        internal const string ArtId = "prop-item-box";
        const float TurnDegPerSecond = 70f;
        const float BobRate = 2.6f;
        const float BobMetres = 0.12f;
        const float PopSeconds = 0.25f;
        const float NightGlow = 1.3f;

        Transform _box;
        float _phase;
        float _shown;

        /// <summary>The model's meshes under one that turns, or false while it isn't made.</summary>
        public static bool TryFill(GameObject slot, PropArt art, Dictionary<Material, Material> paints,
            GeneratedAssets assets, bool night, int index)
        {
            if (art == null || art.Model == null) return false;
            var view = slot.AddComponent<ItemBoxView>();
            view._box = new GameObject("Turning").transform;
            view._box.SetParent(slot.transform, false);
            // One after the other, so a row makes a wave.
            view._phase = index * 0.7f;
            var model = Instantiate(art.Model, view._box, false);
            // It stands on its feet, and turns round its middle.
            model.transform.localPosition += Vector3.down * (art.Height * 0.5f);
            if (night)
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    var source = renderer.sharedMaterial;
                    if (!paints.TryGetValue(source, out var lit))
                        paints.Add(source, lit = assets.Own(ViewMaterials.Glowing(source, NightGlow)));
                    renderer.sharedMaterial = lit;
                }
            return true;
        }

        void OnEnable() => _shown = 0f;

        void Update()
        {
            _shown += Time.deltaTime;
            var time = Time.time + _phase;
            _box.localPosition = new Vector3(0f, Mathf.Sin(time * BobRate) * BobMetres, 0f);
            _box.localRotation = Quaternion.Euler(0f, time * TurnDegPerSecond, 0f);
            _box.localScale = Vector3.one * Mathf.Clamp01(_shown / PopSeconds);
        }
    }
}
