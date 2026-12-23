using System.Linq;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>
    /// Where the walls stand. They open at a shortcut's gate and wherever its road crosses the
    /// edge, which covers both its mouth and the place it rejoins.
    /// </summary>
    sealed class WallOpenings
    {
        // Around the mouth, only the simulation's opening decides where the wall stands.
        const float MouthMargin = 1f;
        const float ThicknessStep = 0.05f;

        readonly TrackDefinition _track;
        readonly Shortcut[] _shortcuts;
        // Rings that hold each shortcut's whole road, seen from above.
        readonly Vector2[] _centres;
        readonly float[] _reaches;

        public WallOpenings(TrackDefinition track)
        {
            _track = track;
            _shortcuts = track.Shortcuts.ToArray();
            _centres = new Vector2[_shortcuts.Length];
            _reaches = new float[_shortcuts.Length];
            for (var i = 0; i < _shortcuts.Length; i++)
            {
                var path = _shortcuts[i].Path;
                _centres[i] = Flat(path.Sample(path.Length * 0.5f).Position);
                for (var s = 0f; s < path.Length + 1f; s += 1f)
                {
                    var frame = path.Sample(s);
                    // Two metres more than the road, for what lies between the samples.
                    _reaches[i] = Mathf.Max(_reaches[i],
                        Vector2.Distance(_centres[i], Flat(frame.Position)) + frame.HalfWidth + 2f);
                }
            }
        }

        /// <summary>Whether the edge is open at s: side is -1 for left and 1 for right.</summary>
        public bool Blocked(float side, float s)
        {
            for (var i = 0; i < _shortcuts.Length; i++)
            {
                if (side != _shortcuts[i].Side) continue;
                if (_shortcuts[i].InOpening(s)) return true;
            }
            return OnShortcut(side, s, 0f);
        }

        /// <summary>How far out from the edge a wall may reach, up to the wanted thickness.</summary>
        public float Thickness(float side, float s, float wanted)
        {
            var steps = Mathf.RoundToInt(wanted / ThicknessStep);
            for (var k = 1; k <= steps; k++)
                if (OnShortcut(side, s, k * ThicknessStep)) return (k - 1) * ThicknessStep;
            return wanted;
        }

        bool OnShortcut(float side, float s, float outward)
        {
            // In the simulation's own terms, so the wall opens exactly where its road is.
            var frame = _track.Main.Sample(s);
            var point = frame.Position + frame.Right * (side * (frame.HalfWidth + outward));
            for (var i = 0; i < _shortcuts.Length; i++)
            {
                if (Vector2.Distance(_centres[i], Flat(point)) > _reaches[i]) continue;
                if (outward == 0f && side == _shortcuts[i].Side && NearMouth(_shortcuts[i], s)) continue;
                if (_shortcuts[i].OnRoad(point)) return true;
            }
            return false;
        }

        bool NearMouth(Shortcut shortcut, float s)
        {
            var along = Mathf.Repeat(s - shortcut.OpeningStartS + MouthMargin, _track.LapLength);
            return along <= shortcut.OpeningLength + 2f * MouthMargin;
        }

        static Vector2 Flat(System.Numerics.Vector3 point) => new Vector2(point.X, point.Z);
    }
}
