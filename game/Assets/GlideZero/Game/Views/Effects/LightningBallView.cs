using GlideZero.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace GlideZero.Game.Views
{
    /// <summary>
    /// A lightning ball on its way along the road, over the riders in between: a white core with
    /// short bolts that jump about, and a tail that shows where it came from.
    /// </summary>
    sealed class LightningBallView
    {
        const float CoreMetres = 1.2f;
        const float BoltMetres = 1.9f;
        const float Hop = 2f;
        /// <summary>Metres beside the rider it passes when it misses.</summary>
        const float MissedBy = 2.6f;
        const float ChestUp = 0.4f;
        const float JumpsPerSecond = 24f;
        const float TailSeconds = 0.14f;
        const float NightGlow = 1.8f;

        /// <summary>What all the balls of a race are made of.</summary>
        public sealed class Look
        {
            public readonly Mesh Core, Bolts;
            public readonly Material CorePaint, BoltPaint, TailPaint;

            public Look(GeneratedAssets assets, bool night)
            {
                Core = assets.Own(EffectShapes.Ball("LightningCore", 24));
                Bolts = assets.Own(EffectShapes.Bolts("LightningBolts", 14, 0.25f, 0.1f));
                Color Lit(string html) => night ? ViewMaterials.Brighten(ViewMaterials.Hex(html), NightGlow) : ViewMaterials.Hex(html);
                CorePaint = assets.Own(ViewMaterials.Unlit("LightningCore", Lit("#F4FCFF")));
                BoltPaint = assets.Own(ViewMaterials.TwoSided(ViewMaterials.Unlit("LightningBolts", Lit("#58C4FF"))));
                var tail = Lit("#58C4FF");
                tail.a = 0.6f;
                TailPaint = assets.Own(ViewMaterials.Translucent("LightningTail", tail));
            }
        }

        readonly Transform _bolts;
        readonly TrailRenderer _tail;
        float _age;

        public GameObject Root { get; }

        public LightningBallView(Transform parent, Look look)
        {
            Root = new GameObject("LightningBall");
            Root.transform.SetParent(parent, false);
            EffectShapes.Show("Core", Root.transform, look.Core, look.CorePaint).localScale = Vector3.one * CoreMetres;
            _bolts = EffectShapes.Show("Bolts", Root.transform, look.Bolts, look.BoltPaint);
            _tail = Root.AddComponent<TrailRenderer>();
            _tail.time = TailSeconds;
            _tail.startWidth = CoreMetres * 0.8f;
            _tail.endWidth = 0f;
            _tail.minVertexDistance = 0.4f;
            _tail.shadowCastingMode = ShadowCastingMode.Off;
            _tail.receiveShadows = false;
            _tail.sharedMaterial = look.TailPaint;
            Root.SetActive(false);
        }

        public void Hide()
        {
            if (Root.activeSelf) Root.SetActive(false);
        }

        /// <summary>Behind is how many seconds before the last tick the riders are drawn at.</summary>
        public void Show(TrackDefinition track, in LightningBall ball, RiderView user, RiderView target, float behind, float deltaTime)
        {
            var flown = 1f - Mathf.Clamp01((ball.Left + (ball.Left > 0f ? behind : 0f)) / ball.Flight);
            Root.transform.position = At(track, in ball, user, target, flown);
            if (!Root.activeSelf)
            {
                Root.SetActive(true);
                _tail.Clear();
            }

            _age += deltaTime;
            var jump = Mathf.Floor(_age * JumpsPerSecond);
            _bolts.localRotation = Quaternion.Euler(jump * 137f, jump * 71f, jump * 211f);
            _bolts.localScale = Vector3.one * (BoltMetres * (0.8f + 0.2f * Mathf.Sin(jump * 2.4f)));
        }

        /// <summary>
        /// Along the road between where the two are now, so that it goes round the bends with it.
        /// What either is off the road, or on another one, it takes over on the way.
        /// </summary>
        static Vector3 At(TrackDefinition track, in LightningBall ball, RiderView user, RiderView target, float flown)
        {
            var same = user.PathId == target.PathId;
            var path = same ? user.PathId : 0;
            var from = same ? user.S : track.MainEquivalentS(user.PathId, user.S);
            var along = same && path != 0 ? target.S - user.S : (target.Progress - user.Progress) % track.LapLength;
            float across = same ? user.Lateral : 0f, acrossThere = same ? target.Lateral : 0f;

            var off = Chest(user) - OnRoad(track, path, from, across, out _, out _);
            var offThere = Chest(target) - OnRoad(track, path, from + along, acrossThere, out _, out _);
            var at = OnRoad(track, path, from + along * flown, Mathf.Lerp(across, acrossThere, flown), out var right, out var up);
            at += Vector3.Lerp(off, offThere, flown) + up * (Hop * Mathf.Sin(Mathf.PI * flown));
            // To the side with more room.
            if (!ball.Hits) at += right * ((acrossThere > 0f ? -MissedBy : MissedBy) * flown * flown);
            return at;
        }

        static Vector3 Chest(RiderView rider) => rider.transform.position + rider.transform.up * (ChestUp * rider.Scale);

        static Vector3 OnRoad(TrackDefinition track, int path, float s, float lateral, out Vector3 right, out Vector3 up)
        {
            var frame = track.SampleRider(path, path == 0 ? Mathf.Repeat(s, track.LapLength) : s);
            right = SimToUnity.ToUnity(frame.Right);
            up = SimToUnity.ToUnity(frame.Up);
            return SimToUnity.ToUnity(frame.Position) + right * lateral;
        }
    }
}
