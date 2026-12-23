using Hoverboard.Simulation;
using UnityEngine;
using static Hoverboard.Game.Views.TrackShapes;

namespace Hoverboard.Game.Views
{
    /// <summary>The track's name over the start line, and the sign before the first boost pad.</summary>
    static class TrackSigns
    {
        const float BoostSignLead = 8f;

        public static void Build(Transform parent, TrackDefinition track, WorldLook look)
        {
            var trackColor = ViewMaterials.Hex(look.IsNight ? "#00F0FF" : "#FF3D7F");
            AddSign(parent, "TrackName", track.DisplayName, trackColor, look.IsNight,
                Point(track.Main, 0f, 0f) + Vector3.up * 5f, Facing(track.Main, 0f), 3f);

            if (track.BoostPads.Count == 0) return;
            // Beside the road, clear of the track name above the start line.
            var s = track.BoostPads[0].S - BoostSignLead;
            var lateral = track.Main.Sample(s).HalfWidth + 2f;
            var boostColor = ViewMaterials.Hex(look.IsNight ? "#FF2BD6" : "#FF8A00");
            AddSign(parent, "Boost", "BOOST", boostColor, look.IsNight,
                Point(track.Main, s, lateral) + Vector3.up * 2.5f, Facing(track.Main, s), 2f);
        }

        static void AddSign(Transform parent, string name, string text, Color frame, bool night,
            Vector3 position, Quaternion rotation, float scale)
        {
            var sign = SignFactory.Create(text, frame, night);
            sign.name = name;
            sign.transform.SetParent(parent, false);
            sign.transform.SetPositionAndRotation(position, rotation);
            sign.transform.localScale = Vector3.one * scale;
        }
    }
}
