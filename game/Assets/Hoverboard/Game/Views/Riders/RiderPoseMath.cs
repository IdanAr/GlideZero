using Hoverboard.Game.Art;
using Hoverboard.Simulation;
using UnityEngine;

namespace Hoverboard.Game.Views
{
    /// <summary>What a rider's body is doing at one moment.</summary>
    public readonly struct RiderPose
    {
        public RiderClip Clip { get; }

        /// <summary>How far through the clip, unless it loops.</summary>
        public float Time01 { get; }

        /// <summary>For LeanLeft and LeanRight, how far over: 0 is riding straight.</summary>
        public float Lean { get; }
        public bool Loops { get; }

        public RiderPose(RiderClip clip, float time01, float lean, bool loops)
        {
            Clip = clip;
            Time01 = time01;
            Lean = lean;
            Loops = loops;
        }
    }

    /// <summary>The push a rider is giving another one. None by default.</summary>
    public readonly struct RiderShove
    {
        /// <summary>1 to the right, -1 to the left, 0 for none.</summary>
        public int Side { get; }

        /// <summary>How far through it is.</summary>
        public float Time01 { get; }

        public RiderShove(int side, float time01)
        {
            Side = side;
            Time01 = time01;
        }
    }

    /// <summary>Chooses a rider's clip from the simulation's state.</summary>
    public static class RiderPoseMath
    {
        /// <summary>How far before a ramp the rider begins to crouch.</summary>
        public const float CrouchMetres = 12f;
        /// <summary>Above coasting and scraping a wall, below the lightest use of the brake that shows.</summary>
        const float BrakeDecel = 9f;
        const float LeastTurn = 0.06f;
        const float FullLeanTurn = 1.3f;
        /// <summary>The end of a street rider's fall, spent getting back on the board.</summary>
        public const float GetUpSeconds = 0.45f;
        static readonly float StreetFallSeconds = TuningSet.Street().CrashSeconds - GetUpSeconds;
        static readonly float StreetIceSeconds = TuningSet.Street().IceSeconds;
        /// <summary>Where in a stumble the arms are out, as they stay on ice.</summary>
        const float ArmsOut = 0.35f;
        static readonly float StreetStumbleSeconds = TuningSet.Street().StumbleSeconds;

        /// <summary>
        /// The first that is so, hits before tricks before riding. The state doesn't hold the
        /// brake, so it is told by the speed lost since prev, the tick before. Nor does it hold
        /// which side a stumble goes over to, 1 for right, or a push that a rider gives.
        /// </summary>
        public static RiderPose Pick(in RiderState prev, in RiderState cur, float t, TrickCatalog tricks,
            TrackDefinition track, int stumbleSide = 1, RiderShove shove = default)
        {
            if (cur.CrashTimer > 0f)
                return track.Rules == RidingRules.Street ? Fall(cur.CrashTimer) : Loop(RiderClip.Crash);
            if (cur.SpinTimer > 0f) return Loop(RiderClip.SpinOut);
            if (IsPerforming(in cur, tricks) && TryClipOf(tricks[cur.Trick.TrickIndex].Id, out var trick))
                return new RiderPose(trick, TrickProgress(in prev, in cur, t), 0f, false);
            if (cur.WobbleTimer > 0f) return Loop(RiderClip.Wobble);
            if (cur.StumbleTimer > 0f)
                return new RiderPose(stumbleSide > 0 ? RiderClip.StumbleRight : RiderClip.StumbleLeft,
                    Mathf.Clamp01(1f - cur.StumbleTimer / StreetStumbleSeconds), 0f, false);
            if (shove.Side != 0)
                return new RiderPose(shove.Side > 0 ? RiderClip.ShoveRight : RiderClip.ShoveLeft, shove.Time01, 0f, false);
            if (cur.Airborne) return Loop(RiderClip.Air);
            if (cur.DriftSide != 0) return Loop(cur.DriftSide > 0 ? RiderClip.DriftRight : RiderClip.DriftLeft);
            if (cur.BoostActiveTimer > 0f) return Loop(RiderClip.Boost);
            if (cur.Speed > 0f && prev.Speed - cur.Speed > BrakeDecel * SimConstants.Dt) return Loop(RiderClip.Brake);

            var crouch = Crouch(in cur, track);
            if (crouch > 0f) return new RiderPose(RiderClip.Crouch, crouch, 0f, false);

            if (cur.IceTimer > 0f)
                return new RiderPose(cur.IceSide > 0 ? RiderClip.StumbleRight : RiderClip.StumbleLeft,
                    Mathf.Lerp(1f, ArmsOut, cur.IceTimer / StreetIceSeconds), 0f, false);

            var turn = Mathf.Abs(cur.YawRate);
            if (turn > LeastTurn)
                return new RiderPose(cur.YawRate > 0f ? RiderClip.LeanRight : RiderClip.LeanLeft, 0f,
                    Mathf.Clamp01(turn / FullLeanTurn), true);
            return Loop(RiderClip.Ride);
        }

        /// <summary>Off the board and onto the road, then up again for the last of it.</summary>
        static RiderPose Fall(float left) => left > GetUpSeconds
            ? new RiderPose(RiderClip.Fall, Mathf.Clamp01(1f - (left - GetUpSeconds) / StreetFallSeconds), 0f, false)
            : new RiderPose(RiderClip.GetUp, 1f - left / GetUpSeconds, 0f, false);

        internal static bool IsPerforming(in RiderState r, TrickCatalog tricks) =>
            r.Trick.Performing && r.Trick.Slot >= 0 && r.Trick.Duration > 0f
            && r.Trick.TrickIndex >= 0 && r.Trick.TrickIndex < tricks.All.Count;

        /// <summary>From 0 to 1, t of the way from the tick before.</summary>
        internal static float TrickProgress(in RiderState prev, in RiderState cur, float t)
        {
            var elapsed = cur.Trick.Elapsed;
            if (prev.Trick.Performing && prev.Trick.TrickIndex == cur.Trick.TrickIndex)
                elapsed = Mathf.Lerp(prev.Trick.Elapsed, elapsed, t);
            return Mathf.Clamp01(elapsed / cur.Trick.Duration);
        }

        static RiderPose Loop(RiderClip clip) => new RiderPose(clip, 0f, 0f, true);

        /// <summary>0 away from ramps, and up to 1 at the lip of one.</summary>
        static float Crouch(in RiderState r, TrackDefinition track)
        {
            if (r.PathId != 0) return 0f;
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ramp = track.Ramps[i];
                var ahead = ramp.SLip - r.S;
                if (ahead < 0f) ahead += track.LapLength;
                var length = CrouchMetres + ramp.SLip - ramp.SStart;
                if (ahead < length) return 1f - ahead / length;
            }
            return 0f;
        }

        internal static bool TryClipOf(string trickId, out RiderClip clip)
        {
            switch (trickId)
            {
                case "grab": clip = RiderClip.Grab; return true;
                case "spin": clip = RiderClip.Spin; return true;
                case "kickflip": clip = RiderClip.Kickflip; return true;
                case "tailwhip": clip = RiderClip.Tailwhip; return true;
                case "backflip": clip = RiderClip.Backflip; return true;
                case "superman": clip = RiderClip.Superman; return true;
                case "corkscrew": clip = RiderClip.Corkscrew; return true;
                case "doubleback": clip = RiderClip.DoubleBack; return true;
                default: clip = RiderClip.Air; return false;
            }
        }
    }
}
