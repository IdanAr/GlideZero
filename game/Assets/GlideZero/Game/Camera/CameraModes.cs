using UnityEngine;

namespace GlideZero.Game.Cameras
{
    /// <summary>The three cameras the player can switch between, to compare before the art stage.</summary>
    public enum CameraMode
    {
        /// <summary>A: high and diagonal at the race's start direction, never turning.</summary>
        QuarterView,
        /// <summary>B: turns with the rider like the chase, but higher, looking down on them. The default.</summary>
        RaisedChase,
        /// <summary>C: the first chase camera, lower and looking further ahead.</summary>
        Chase,
    }

    /// <summary>Where each camera sits, and its name on screen.</summary>
    public static class CameraModes
    {
        public const CameraMode Default = CameraMode.RaisedChase;
        public const int Count = 3;

        /// <summary>
        /// A: 90 m back and 128 m up, looking at the rider, so about 55° down. From that far off, with
        /// so narrow a view, a road's edges run all but side by side and the picture reaches about
        /// as far towards the camera as away from it. The camera never turns, so the road comes
        /// from every side: there is always more than a second of it ahead.
        /// </summary>
        public static ChaseSettings QuarterView => new ChaseSettings(90f, 128f, 0f, 22f, 0.06f);

        /// <summary>The share of the way, in 1/60 s, the quarter view's point moves toward the rider.</summary>
        public const float QuarterFollowPer60Hz = 0.15f;

        /// <summary>B: 18 m back and 22 m up, looking at the rider, about 15 m of road showing behind them.</summary>
        public static ChaseSettings RaisedChase => new ChaseSettings(18f, 22f, 0f, 60f, 0.06f);

        public static ChaseSettings Settings(CameraMode mode)
        {
            switch (mode)
            {
                case CameraMode.QuarterView: return QuarterView;
                case CameraMode.RaisedChase: return RaisedChase;
                default: return ChaseSettings.Default;
            }
        }

        public static CameraMode Next(CameraMode mode) => (CameraMode)(((int)mode + 1) % Count);

        public static string Name(CameraMode mode)
        {
            switch (mode)
            {
                case CameraMode.QuarterView: return "Camera A: quarter view";
                case CameraMode.RaisedChase: return "Camera B: raised chase";
                default: return "Camera C: chase";
            }
        }
    }

    /// <summary>Which riders behind get a marker, and where it goes: pure, so that it tests in edit mode.</summary>
    public static class RearMarkerMath
    {
        /// <summary>Metres behind, along the track, within which a rider gets a marker.</summary>
        public const float Range = 20f;
        /// <summary>At most this many markers: for the nearest riders behind.</summary>
        public const int MaxMarkers = 2;
        /// <summary>The bearing, either side of straight back, that reaches the screen's edge.</summary>
        const float EdgeBearingDeg = 60f;

        /// <summary>True when a rider at theirs is behind one at mine, by progress, within Range; metres is the gap.</summary>
        public static bool Behind(float mine, float theirs, out float metres)
        {
            metres = mine - theirs;
            return metres > 0f && metres <= Range;
        }

        /// <summary>
        /// The chase cameras, B and C, show markers; not A, and not while looking back.
        /// </summary>
        public static bool Shown(CameraMode mode, bool lookingBack) => mode != CameraMode.QuarterView && !lookingBack;

        /// <summary>
        /// Offers a rider behind, metres back, to the nearest MaxMarkers kept so far: the first
        /// count of riders and gaps, nearest first. Both arrays hold MaxMarkers.
        /// </summary>
        public static void Keep(int rider, float metres, int[] riders, float[] gaps, ref int count)
        {
            var at = count;
            while (at > 0 && metres < gaps[at - 1]) at--;
            if (at >= MaxMarkers) return;
            if (count < MaxMarkers) count++;
            for (var k = count - 1; k > at; k--)
            {
                riders[k] = riders[k - 1];
                gaps[k] = gaps[k - 1];
            }
            riders[at] = rider;
            gaps[at] = metres;
        }

        /// <summary>
        /// True when a point the camera maps to this viewport point (x and y 0 to 1 across the
        /// screen, z metres in front) is in view: such a rider needs no marker.
        /// </summary>
        public static bool OnScreen(Vector3 viewport) =>
            viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;

        /// <summary>
        /// Where a marker at x goes so that it is spacing clear of the one at other: to the side it
        /// is already on, or to the other side when the edge, min or max, is in the way.
        /// </summary>
        public static float Beside(float x, float other, float spacing, float min, float max)
        {
            if (Mathf.Abs(x - other) >= spacing) return x;
            var side = x < other ? -1f : 1f;
            var moved = other + side * spacing;
            return moved < min || moved > max ? other - side * spacing : moved;
        }

        /// <summary>
        /// 0 to 1 across the screen, for a rider at a camera-space offset: its bearing to the
        /// side, measured the same whether they are in front of the camera or behind it.
        /// </summary>
        public static float ScreenX(Vector3 cameraLocal)
        {
            var bearing = Mathf.Atan2(cameraLocal.x, Mathf.Abs(cameraLocal.z)) * Mathf.Rad2Deg;
            return Mathf.Clamp01(0.5f + bearing / (2f * EdgeBearingDeg));
        }
    }
}
