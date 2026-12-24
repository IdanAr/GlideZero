using System.Collections.Generic;
using GlideZero.Game.Art;
using UnityEngine;

namespace GlideZero.Game.Views
{
    /// <summary>A box over the road that turns and bobs, and pops up when it comes back.</summary>
    sealed class ItemBoxView : MonoBehaviour
    {
        internal const string ArtId = "prop-item-box";
        /// <summary>The street tracks' own: dark, with lights and a ring that turns by itself.</summary>
        internal const string StreetArtId = "prop-perk-box";
        const string GlowPart = "glow";
        const string RingPart = "ring";
        const float TurnDegPerSecond = 70f;
        const float StreetTurnDegPerSecond = 25f;
        const float RingDegPerSecond = -75f;
        const float BobRate = 2.6f;
        const float BobMetres = 0.12f;
        const float PopSeconds = 0.25f;
        const float NightGlow = 1.3f;
        const float LightsByNight = 1.8f;

        /// <summary>What all the boxes of a track are made of.</summary>
        public sealed class Look
        {
            public readonly PropArt Art;
            public readonly bool Street;
            readonly GeneratedAssets _assets;
            readonly bool _night;
            readonly Material _lights;
            readonly Dictionary<Material, Material> _lit = new Dictionary<Material, Material>();

            public Look(GeneratedAssets assets, bool night, bool street)
            {
                Art = ArtLibrary.Load().Prop(street ? StreetArtId : ArtId);
                Street = street;
                _assets = assets;
                _night = night;
                if (!street) return;
                var ice = ViewMaterials.Hex("#6FDCFF");
                _lights = assets.Own(ViewMaterials.Unlit("Perk box lights", night ? ViewMaterials.Brighten(ice, LightsByNight) : ice));
            }

            public Material PaintOf(Renderer part)
            {
                if (Street && (part.name == GlowPart || part.name == RingPart)) return _lights;
                var source = part.sharedMaterial;
                if (!_night) return source;
                if (!_lit.TryGetValue(source, out var lit))
                    _lit.Add(source, lit = _assets.Own(ViewMaterials.Glowing(source, NightGlow)));
                return lit;
            }
        }

        Transform _box;
        Transform _ring;
        Quaternion _ringRest;
        float _turnRate;
        float _phase;
        float _shown;

        /// <summary>The model's meshes under one that turns.</summary>
        public static void Fill(GameObject slot, Look look, int index)
        {
            var view = slot.AddComponent<ItemBoxView>();
            view._box = new GameObject("Turning").transform;
            view._box.SetParent(slot.transform, false);
            // One after the other, so a row makes a wave.
            view._phase = index * 0.7f;
            view._turnRate = look.Street ? StreetTurnDegPerSecond : TurnDegPerSecond;
            var model = Instantiate(look.Art.Model, view._box, false);
            // It stands on its feet, and turns round its middle.
            model.transform.localPosition += Vector3.down * (look.Art.Height * 0.5f);
            foreach (var part in model.GetComponentsInChildren<Renderer>())
            {
                part.sharedMaterial = look.PaintOf(part);
                if (!look.Street || part.name != RingPart) continue;
                view._ring = part.transform;
                view._ringRest = part.transform.localRotation;
            }
        }

        void OnEnable() => _shown = 0f;

        void Update()
        {
            _shown += Time.deltaTime;
            var time = Time.time + _phase;
            _box.localPosition = new Vector3(0f, Mathf.Sin(time * BobRate) * BobMetres, 0f);
            _box.localRotation = Quaternion.Euler(0f, time * _turnRate, 0f);
            _box.localScale = Vector3.one * Mathf.Clamp01(_shown / PopSeconds);
            if (_ring != null) _ring.localRotation = Quaternion.Euler(0f, time * RingDegPerSecond, 0f) * _ringRest;
        }
    }
}
