using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>The bubble round a shielded rider. It pops out to full size when it comes up.</summary>
    sealed class ShieldBubble
    {
        const float Diameter = 2.6f;
        const float StreetEdgeFrom = 0.36f;
        const float CentreHeight = 0.3f;
        const float PopSeconds = 0.25f;
        const float NightEdge = 1.6f;

        float _up;

        public GameObject Root { get; }

        public ShieldBubble(Transform parent, GeneratedAssets assets, bool night, bool street)
        {
            var material = assets.Own(ViewMaterials.Custom(ViewMaterials.BubbleShader, "Shield"));
            var edge = ViewMaterials.Hex("#9DF6FF");
            if (night) edge = ViewMaterials.Brighten(edge, NightEdge);
            edge.a = 0.92f;
            material.SetColor("_EdgeColor", edge);
            material.SetColor("_BaseColor", new Color(0.45f, 0.9f, 1f, 0.13f));
            // A thinner edge, with more of the rider to be seen.
            if (street) material.SetFloat("_EdgeFrom", StreetEdgeFrom);
            Root = EffectShapes.Show("Shield", parent, street ? assets.Own(EffectShapes.Ball("Shield")) : Resources.GetBuiltinResource<Mesh>("Sphere.fbx"), material).gameObject;
            Root.transform.localPosition = new Vector3(0f, CentreHeight, 0f);
            Root.transform.localScale = Vector3.one * Diameter;
            Root.SetActive(false);
        }

        public void Show(bool up, float deltaTime)
        {
            if (Root.activeSelf != up)
            {
                Root.SetActive(up);
                _up = 0f;
            }
            if (!up || _up > PopSeconds) return;
            _up += deltaTime;
            var t = Mathf.Clamp01(_up / PopSeconds);
            // Past its size and back.
            Root.transform.localScale = Vector3.one * (Diameter * (Mathf.Lerp(0.5f, 1f, t) + 0.2f * Mathf.Sin(Mathf.PI * t)));
        }
    }
}
