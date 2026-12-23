using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>The flame off the tail of a boosting board: a hot heart in an orange coat, that flickers.</summary>
    sealed class BoostFlame
    {
        const float Length = 2.7f;
        const float Width = 0.5f;
        const float FlickerRate = 38f;
        const float GrowSeconds = 0.12f;

        readonly Transform _coat;
        readonly Transform _heart;
        float _burning;

        public GameObject Root { get; }

        public BoostFlame(Transform parent, GeneratedAssets assets, bool night)
        {
            Root = new GameObject("BoostFlame");
            Root.transform.SetParent(parent, false);
            Root.transform.localPosition = new Vector3(0f, -0.22f, -0.85f);
            var mesh = assets.Own(EffectShapes.Flame("BoostFlame", 10));
            var coat = ViewMaterials.Hex("#FF6A13");
            var heart = ViewMaterials.Hex("#FFF08A");
            if (night)
            {
                coat = ViewMaterials.Brighten(coat, 1.8f);
                heart = ViewMaterials.Brighten(heart, 1.8f);
            }
            _coat = EffectShapes.Show("Coat", Root.transform, mesh, assets.Own(ViewMaterials.Unlit("FlameCoat", coat)));
            // A little above the coat, or it would be hidden inside it from the race cameras.
            _heart = EffectShapes.Show("Heart", Root.transform, mesh, assets.Own(ViewMaterials.Unlit("FlameHeart", heart)));
            _heart.localPosition = new Vector3(0f, 0.17f, -0.02f);
            Root.SetActive(false);
        }

        public void Show(bool burning, float deltaTime)
        {
            if (Root.activeSelf != burning)
            {
                Root.SetActive(burning);
                _burning = 0f;
            }
            if (!burning) return;
            _burning += deltaTime;
            var grown = Mathf.Lerp(0.3f, 1f, _burning / GrowSeconds);
            var flicker = 0.16f * Mathf.Sin(_burning * FlickerRate) + 0.08f * Mathf.Sin(_burning * FlickerRate * 1.7f);
            _coat.localScale = new Vector3(Width, Width * 0.8f, Length * (1f + flicker)) * grown;
            _heart.localScale = new Vector3(Width * 0.55f, Width * 0.5f, Length * 0.55f * (1f - flicker)) * grown;
        }
    }
}
