using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>A puddle of slick: a dark edge, a bright middle and a glint, that spreads out as it lands.</summary>
    sealed class SlickPuddle
    {
        const float Radius = 1.5f;
        /// <summary>How far out of its radius the edge waves at most.</summary>
        const float WavesTo = 1.07f;
        const float SpreadSeconds = 0.25f;
        const float Lift = 0.04f;
        const float NightGlow = 1.5f;

        /// <summary>What all the puddles of a race are made of.</summary>
        public sealed class Look
        {
            public Mesh Edge, Middle, Glint;
            public Material EdgePaint, MiddlePaint, GlintPaint;

            /// <summary>On the street it is oil, that reaches exactly as far as it hits.</summary>
            public Look(GeneratedAssets assets, bool night, bool street, float reach)
            {
                var radius = street ? reach / WavesTo : Radius;
                float Wavy(float turn) => radius * (0.9f + 0.1f * Mathf.Sin(3f * turn) + 0.07f * Mathf.Sin(5f * turn + 1f));
                Edge = assets.Own(EffectShapes.Splat("SlickEdge", 40, Wavy));
                Middle = assets.Own(EffectShapes.Splat("SlickMiddle", 40, turn => Wavy(turn) - 0.17f));
                Glint = assets.Own(EffectShapes.Splat("SlickGlint", 16,
                    turn => 0.16f + 0.26f * Mathf.Abs(Mathf.Sin(turn))));
                if (street)
                {
                    var rim = ViewMaterials.Hex("#A8E01E");
                    EdgePaint = assets.Own(ViewMaterials.Unlit("SlickEdge", night ? ViewMaterials.Brighten(rim, NightGlow) : rim));
                    MiddlePaint = assets.Own(ViewMaterials.Unlit("SlickMiddle", ViewMaterials.Hex("#12160C")));
                    GlintPaint = assets.Own(ViewMaterials.Unlit("SlickGlint", ViewMaterials.Hex("#5C7A22")));
                    return;
                }
                EdgePaint = assets.Own(ViewMaterials.Unlit("SlickEdge", night
                    ? ViewMaterials.Brighten(ViewMaterials.Hex("#D44BFF"), NightGlow)
                    : ViewMaterials.Hex("#32124F")));
                MiddlePaint = assets.Own(ViewMaterials.Unlit("SlickMiddle", ViewMaterials.Hex(night ? "#5A1E9C" : "#8A3FE0")));
                GlintPaint = assets.Own(ViewMaterials.Unlit("SlickGlint", ViewMaterials.Hex("#E9C8FF")));
            }
        }

        readonly Transform _root;

        public SlickPuddle(Transform parent, Look look, int index)
        {
            _root = new GameObject("Slick " + index).transform;
            _root.SetParent(parent, false);
            EffectShapes.Show("Edge", _root, look.Edge, look.EdgePaint);
            EffectShapes.Show("Middle", _root, look.Middle, look.MiddlePaint).localPosition = new Vector3(0f, 0.015f, 0f);
            EffectShapes.Show("Glint", _root, look.Glint, look.GlintPaint).localPosition = new Vector3(-0.45f, 0.03f, 0.5f);
            _root.gameObject.SetActive(false);
        }

        public void Show(Vector3 at, Quaternion facing, float age)
        {
            if (!_root.gameObject.activeSelf) _root.gameObject.SetActive(true);
            _root.SetPositionAndRotation(at + facing * Vector3.up * Lift, facing);
            _root.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, age / SpreadSeconds);
        }

        public void Hide()
        {
            if (_root.gameObject.activeSelf) _root.gameObject.SetActive(false);
        }
    }
}
