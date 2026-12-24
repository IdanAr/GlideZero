using System;
using System.Collections.Generic;

namespace GlideZero.Simulation
{
    /// <summary>
    /// Riders against the things on the road, barrels that tip and stand up again, and lasers and
    /// barriers that follow the race clock. It runs
    /// after the riders have moved, every tick, so it allocates nothing.
    /// </summary>
    public sealed class ObstacleSystem
    {
        const int None = -1;
        /// <summary>A tipped barrel stands up only when nobody is this close.</summary>
        const float StandUpRoom = 3f;
        /// <summary>m/s a rider stopped by the front of a block is moved round it.</summary>
        const float DodgeSpeed = 5f;
        /// <summary>A rider this close to the last thing they hit is still touching it.</summary>
        const float Skin = 0.1f;
        /// <summary>A rider this little into the front of a moving barrier is still in front of it, not beside it.</summary>
        const float Grazing = 0.01f;

        readonly TrackDefinition _track;
        readonly TuningSet _t;
        /// <summary>Per obstacle: seconds until a tipped barrel stands up, 0 while it stands.</summary>
        readonly float[] _tipped;
        /// <summary>Per rider: the obstacle they are touching, or None. Touching it again is no new hit.</summary>
        readonly int[] _touching;

        public ObstacleSystem(TrackDefinition track, TuningSet tuning, int riders)
        {
            _track = track;
            _t = tuning;
            _tipped = new float[track.Obstacles.Count];
            _touching = new int[riders];
            for (var i = 0; i < riders; i++) _touching[i] = None;
        }

        public bool IsTipped(int obstacle) => _tipped[obstacle] > 0f;

        internal void Tip(int obstacle) => _tipped[obstacle] = _t.BarrelTippedSeconds;

        public void AddToHash(ref StateHash h)
        {
            if (_tipped.Length == 0) return;
            for (var i = 0; i < _tipped.Length; i++) h.Add(_tipped[i]);
            for (var i = 0; i < _touching.Length; i++) h.Add(_touching[i]);
        }

        public void Step(RiderState[] riders, List<SimEvent> events, float raceSeconds)
        {
            for (var k = 0; k < _tipped.Length; k++)
            {
                var obstacle = _track.Obstacles[k];
                if (obstacle.IsFlat) continue;
                var on = obstacle.IsOn(raceSeconds);
                var sideways = obstacle.SidewaysSpeed(raceSeconds);
                obstacle = obstacle.At(raceSeconds);
                if (_tipped[k] > 0f)
                {
                    var left = SimConstants.CountDown(_tipped[k], SimConstants.Dt);
                    // It waits, a tick short of standing, until there is room.
                    _tipped[k] = left > 0f || Clear(riders, in obstacle) ? left : SimConstants.Dt;
                    continue;
                }

                for (var i = 0; i < riders.Length; i++)
                {
                    ref var r = ref riders[i];
                    var above = r.Height - _track.GroundHeight(r.PathId, r.S);
                    if (r.PathId != 0 || r.RespawnTimer > 0f || r.Airborne && above >= obstacle.Height) continue;

                    var drifting = r.DriftSide != 0;
                    var hit = obstacle.Kind == ObstacleKind.Laser
                        ? on ? HitLaser(ref r, in obstacle, i, k) : Contact.None
                        : obstacle.Kind == ObstacleKind.ConcreteBlock || obstacle.Kind == ObstacleKind.SlidingBarrier
                        ? HitBlock(ref r, in obstacle, sideways, _touching[i] == k)
                        : HitRound(ref r, in obstacle, k);
                    if (hit == Contact.None)
                    {
                        if (_touching[i] == k) _touching[i] = None;
                        continue;
                    }

                    var again = _touching[i] == k;
                    _touching[i] = k;
                    if (again) continue;
                    events.Add(new SimEvent(SimEventType.ObstacleHit, i, -1, k));
                    if (hit == Contact.Stumbled) events.Add(new SimEvent(SimEventType.Stumbled, i));
                    if (hit == Contact.Fell) events.Add(new SimEvent(SimEventType.Fell, i));
                    if (drifting && r.DriftSide == 0) events.Add(new SimEvent(SimEventType.DriftEnded, i));
                }
            }
        }

        enum Contact { None, Touched, Stumbled, Fell }

        static Contact From(HitResult hit) =>
            hit == HitResult.Fall ? Contact.Fell : hit == HitResult.Stumble ? Contact.Stumbled : Contact.Touched;

        Contact HitRound(ref RiderState r, in TrackObstacle o, int index)
        {
            var along = _track.AlongFrom(o.S, r.S);
            var across = r.Lateral - o.Lateral;
            var reach = o.HalfWidth + _t.RiderHalfWidth;
            var distance = MathF.Sqrt(along * along + across * across);
            if (distance >= reach) return Contact.None;

            var middling = _t.ScrapeDegrees * MathF.PI / 180f;
            if (o.Kind == ObstacleKind.Barrel)
            {
                Tip(index);
                return From(HitRules.Hit(ref r, middling, _t));
            }

            // Out of the stack, and back the way it faces there.
            var outAlong = distance > 0f ? along / distance : -1f;
            var outAcross = distance > 0f ? across / distance : 0f;
            Move(ref r, o.S + outAlong * reach, o.Lateral + outAcross * reach);
            if (HitRules.FallsFromAShove(in r, _t)) return From(HitRules.Hit(ref r, middling, _t));

            var goesAlong = r.Speed * MathF.Cos(r.Heading);
            var goesAcross = r.Speed * MathF.Sin(r.Heading);
            var into = goesAlong * outAlong + goesAcross * outAcross;
            if (into >= 0f) return Contact.Touched;

            Bounce(ref r, goesAlong - 2f * into * outAlong, goesAcross - 2f * into * outAcross);
            return Contact.Touched;
        }

        /// <summary>Sends the rider off at the bounced velocity, slower, and not far backwards.</summary>
        void Bounce(ref RiderState r, float along, float across)
        {
            HitRules.LoseTheLine(ref r, _t);
            var speed = MathF.Sqrt(along * along + across * across) * _t.TyreBounceSpeedFactor;
            var direction = MathF.Atan2(across, MathF.Abs(along));
            r.Speed = along < 0f ? -MathF.Min(speed, _t.ReverseMaxSpeed) : speed;
            r.Heading = along < 0f ? -direction : direction;
            RiderMotor.LimitHeading(ref r, _t);
        }

        /// <summary>Light throws a rider off balance once, and stops nobody.</summary>
        Contact HitLaser(ref RiderState r, in TrackObstacle o, int rider, int index)
        {
            if (MathF.Abs(_track.AlongFrom(o.S, r.S)) >= o.HalfLength + _t.RiderHalfWidth ||
                MathF.Abs(r.Lateral - o.Lateral) >= o.HalfWidth + _t.RiderHalfWidth) return Contact.None;

            // One who is down already feels nothing, and may get up and leave.
            if (r.CrashTimer > 0f) _touching[rider] = index;
            return _touching[rider] == index
                ? Contact.Touched
                : From(HitRules.Hit(ref r, _t.ScrapeDegrees * MathF.PI / 180f, _t));
        }

        /// <summary>
        /// A block, or a barrier moving sideways at a speed: what counts is how the rider moves
        /// seen from it, so one it comes against from the side is pushed along, not run into.
        /// </summary>
        Contact HitBlock(ref RiderState r, in TrackObstacle o, float sideways, bool touching)
        {
            var along = _track.AlongFrom(o.S, r.S);
            var across = r.Lateral - o.Lateral;
            var skin = touching ? Skin : 0f;
            var deepAlong = o.HalfLength + _t.RiderHalfWidth - MathF.Abs(along);
            var deepAcross = o.HalfWidth + _t.RiderHalfWidth - MathF.Abs(across);
            if (deepAlong <= -skin || deepAcross <= -skin) return Contact.None;
            if (deepAlong <= 0f || deepAcross <= 0f) return Contact.Touched;
            if (touching && sideways != 0f && deepAlong < Grazing)
            {
                Move(ref r, o.S + (along < 0f ? -1f : 1f) * (o.HalfLength + _t.RiderHalfWidth), r.Lateral);
                return Contact.Touched;
            }

            // The face crossed last is the one that was hit. One already against it is at the face
            // they are least deep in: as a barrier turns round, neither has been crossed.
            var goesAlong = r.Speed * MathF.Cos(r.Heading);
            var goesAcross = r.Speed * MathF.Sin(r.Heading) - sideways;
            var end = touching
                ? deepAlong <= deepAcross
                : SinceCrossing(deepAlong, goesAlong, along) <= SinceCrossing(deepAcross, goesAcross, across);
            var side = across < 0f ? -1f : 1f;
            if (end)
            {
                var steepness = MathF.PI / 2f - MathF.Abs(r.Heading);
                var hit = touching ? HitResult.Scrape : HitRules.Hit(ref r, steepness, _t);
                var face = along < 0f ? -1f : 1f;
                // It stops the board, which then goes round by the nearer side with room.
                if (goesAlong * face < 0f) r.Speed = 0f;
                r.Heading = 0f;
                r.Slip = 0f;
                r.YawRate = 0f;
                if (!HasRoom(in o, side)) side = -side;
                Move(ref r, o.S + face * (o.HalfLength + _t.RiderHalfWidth), r.Lateral + side * DodgeSpeed * SimConstants.Dt);
                return From(hit);
            }

            var into = goesAcross * side < 0f;
            var result = touching ? HitResult.Scrape : HitRules.Hit(ref r, into ? r.Heading : 0f, _t);
            if (into)
            {
                r.Heading = result == HitResult.Scrape ? 0f : side * MathF.Sign(r.Speed) * HitRules.AwayRadians;
                r.Slip = 0f;
                r.YawRate = 0f;
            }
            Move(ref r, r.S, o.Lateral + side * (o.HalfWidth + _t.RiderHalfWidth));
            return From(result);
        }

        /// <summary>Seconds since a rider this deep inside a face crossed it, if they are going into it.</summary>
        static float SinceCrossing(float deep, float speed, float place) =>
            speed * place < 0f ? deep / MathF.Abs(speed) : float.MaxValue;

        bool HasRoom(in TrackObstacle o, float side) =>
            _track.Main.Sample(o.S).HalfWidth - (o.Lateral * side + o.HalfWidth) >= 2f * _t.RiderHalfWidth;

        void Move(ref RiderState r, float s, float lateral)
        {
            var before = _track.MainEquivalentS(0, r.S);
            r.S = _track.Main.Closed ? _track.Main.Wrap(s) : s;
            r.Lateral = lateral;
            r.LateralVelocity = r.Speed * MathF.Sin(r.Heading);
            RiderMotor.AddProgress(ref r, _track, before);
            if (!r.Airborne) r.Height = _track.GroundHeight(0, r.S);
        }

        bool Clear(RiderState[] riders, in TrackObstacle o)
        {
            for (var i = 0; i < riders.Length; i++)
            {
                if (riders[i].PathId != 0) continue;
                var along = _track.AlongFrom(o.S, riders[i].S);
                var across = riders[i].Lateral - o.Lateral;
                if (along * along + across * across < StandUpRoom * StandUpRoom) return false;
            }
            return true;
        }
    }
}
