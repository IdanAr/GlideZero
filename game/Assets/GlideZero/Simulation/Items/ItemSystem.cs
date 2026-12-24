using System;
using System.Collections.Generic;

namespace GlideZero.Simulation
{
    public enum ItemHit
    {
        PickedUp,
        Used,
        ShieldBlocked,
        Wobbled,
        SpunOut,
        ShockwaveFired,
        Stumbled,
        LightningHit,
        LightningMissed,
        DriftEnded,
    }

    /// <summary>
    /// The item boxes, the hazards on the track and what each item does. A race steps it
    /// once per tick, after the riders have moved; it allocates nothing.
    /// </summary>
    public sealed class ItemSystem
    {
        const int HazardCapacity = 32;
        const int BallCapacity = 16;
        const float MaxPickupHeight = 2f;
        const float SlickDropBehind = 2f;
        /// <summary>Nearer to the line of the wave's user than this, a rider goes where there is more room.</summary>
        const float ShockwaveInLine = 0.5f;

        readonly TrackDefinition _track;
        readonly TuningSet _t;
        readonly bool _enabled;
        /// <summary>Seconds until each box is back; 0 while it is there.</summary>
        readonly float[] _boxTimers;
        readonly List<Hazard> _hazards = new List<Hazard>(HazardCapacity);
        readonly List<LightningBall> _balls = new List<LightningBall>(BallCapacity);

        public IReadOnlyList<Hazard> Hazards => _hazards;
        /// <summary>The lightning balls in the air.</summary>
        public IReadOnlyList<LightningBall> Balls => _balls;

        /// <summary>Whether a lightning ball is on its way to this rider.</summary>
        public bool IsAimedAt(int rider)
        {
            for (var i = 0; i < _balls.Count; i++)
                if (_balls[i].Target == rider) return true;
            return false;
        }

        public ItemSystem(TrackDefinition track, TuningSet t, bool enabled)
        {
            _track = track;
            _t = t;
            _enabled = enabled;
            _boxTimers = new float[track.ItemBoxes.Count];
        }

        public bool BoxActive(int slot) => _enabled && _boxTimers[slot] <= 0f;

        /// <summary>
        /// standings[k] is the index of the rider in race position k+1. An input's UseItem
        /// is one new press. Events are appended to outEvents, which the caller clears.
        /// </summary>
        public void Step(RiderState[] riders, ReadOnlySpan<RiderInput> inputs,
            IReadOnlyList<int> standings, ref SimRandom rng, float dt,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            if (!_enabled) return;

            CountTimers(riders, dt);

            for (var i = 0; i < riders.Length; i++)
                if (inputs[i].UseItem)
                    Use(riders, i, standings, ref rng, outEvents);

            FireWaves(riders, dt, outEvents);
            HitHazards(riders, outEvents);
            FlyBalls(riders, dt, outEvents);

            for (var i = 0; i < riders.Length; i++)
                PickUp(ref riders[i], i, riders.Length, standings, ref rng, outEvents);
        }

        public void AddToHash(ref StateHash h)
        {
            for (var i = 0; i < _boxTimers.Length; i++) h.Add(_boxTimers[i]);

            h.Add(_hazards.Count);
            for (var i = 0; i < _hazards.Count; i++)
            {
                var hazard = _hazards[i];
                h.Add(hazard.PathId);
                h.Add(hazard.S);
                h.Add(hazard.Lateral);
                h.Add(hazard.Age);
                h.Add(hazard.Owner);
            }

            h.Add(_balls.Count);
            for (var i = 0; i < _balls.Count; i++)
            {
                var ball = _balls[i];
                h.Add(ball.User);
                h.Add(ball.Target);
                h.Add(ball.Left);
                h.Add(ball.Flight);
                h.Add(ball.Hits);
            }
        }

        void CountTimers(RiderState[] riders, float dt)
        {
            for (var i = 0; i < riders.Length; i++)
            {
                riders[i].ShieldTimer = SimConstants.CountDown(riders[i].ShieldTimer, dt);
                if (riders[i].ShieldTimer <= 0f) riders[i].ShieldUp = false;
                riders[i].PerkProtection = SimConstants.CountDown(riders[i].PerkProtection, dt);
                // However a rider went down, failed trick or missing road, it starts counting once they are up.
                if (_t.HeavyHits && riders[i].IsIncapacitated)
                    riders[i].PerkProtection = MathF.Max(riders[i].PerkProtection, _t.FallProtectionSeconds);
            }

            for (var i = 0; i < _boxTimers.Length; i++)
                _boxTimers[i] = SimConstants.CountDown(_boxTimers[i], dt);

            // Backwards, so that removing one doesn't skip the next.
            for (var i = _hazards.Count - 1; i >= 0; i--)
            {
                var hazard = _hazards[i];
                hazard.Age += dt;
                if (hazard.Age >= _t.SlickLifetime - SimConstants.TimerEpsilon)
                    _hazards.RemoveAt(i);
                else
                    _hazards[i] = hazard;
            }
        }

        void Use(RiderState[] riders, int user, IReadOnlyList<int> standings, ref SimRandom rng,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            ref var r = ref riders[user];
            var item = r.HeldItem;
            if (item == ItemType.None || r.IsIncapacitated) return;

            // With nobody ahead the ball stays in hand.
            var target = item == ItemType.Lightning ? OnePlaceAhead(riders, user, standings) : -1;
            if (item == ItemType.Lightning && target < 0) return;

            r.HeldItem = ItemType.None;
            outEvents.Add((ItemHit.Used, user, target, item));

            switch (item)
            {
                case ItemType.Shockwave:
                    if (_t.ShockwaveWindupSeconds > 0f) r.ShockwaveTimer = _t.ShockwaveWindupSeconds;
                    else Shockwave(riders, user, outEvents);
                    break;
                case ItemType.Slick:
                    DropSlick(in r, user);
                    break;
                case ItemType.Shield:
                    r.ShieldUp = true;
                    r.ShieldTimer = _t.ShieldSeconds;
                    break;
                case ItemType.Boost:
                    r.BoostActiveTimer += _t.BoostItemSeconds;
                    break;
                case ItemType.Lightning:
                    ThrowBall(riders, user, target, ref rng);
                    break;
            }
        }

        /// <summary>The rider one place ahead who is still racing, or -1.</summary>
        internal static int OnePlaceAhead(RiderState[] riders, int rider, IReadOnlyList<int> standings)
        {
            var position = PositionOf(rider, standings);
            if (position == 1) return -1;
            var ahead = standings[position - 2];
            return riders[ahead].FinishTick >= 0 ? -1 : ahead;
        }

        void ThrowBall(RiderState[] riders, int user, int target, ref SimRandom rng)
        {
            var metres = MathF.Abs(riders[target].Progress - riders[user].Progress);
            var flight = Math.Clamp(metres / _t.LightningMetresPerSecond, _t.LightningLeastSeconds, _t.LightningMostSeconds);
            _balls.Add(new LightningBall
            {
                User = user,
                Target = target,
                Left = flight,
                Flight = flight,
                Hits = rng.NextFloat() < _t.LightningHitChance,
            });
        }

        void FlyBalls(RiderState[] riders, float dt,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            var b = 0;
            while (b < _balls.Count)
            {
                var ball = _balls[b];
                ball.Left = SimConstants.CountDown(ball.Left, dt);
                _balls[b] = ball;
                ref var r = ref riders[ball.Target];
                var harmless = !ball.Hits || r.IsSafeFromPerks;
                // It hangs over a rider in the air, or being shoved, until it can hit them.
                if (ball.Left > 0f || (!harmless && (r.Airborne || r.ShovedTimer > 0f)))
                {
                    b++;
                    continue;
                }

                _balls.RemoveAt(b);
                if (harmless)
                {
                    outEvents.Add((ItemHit.LightningMissed, ball.Target, ball.User, ItemType.Lightning));
                }
                else if (!Blocks(ref r, ball.Target, ball.User, ItemType.Lightning, outEvents))
                {
                    r.Speed *= _t.LightningSpeedFactor;
                    Unbalance(ref r, ball.Target, outEvents);
                    outEvents.Add((ItemHit.LightningHit, ball.Target, ball.User, ItemType.Lightning));
                }
            }
        }

        /// <summary>A raised shield takes the hit, breaks, and keeps the next perk off for a while.</summary>
        bool Blocks(ref RiderState r, int rider, int other, ItemType item,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            if (!r.ShieldUp) return false;
            BreakShield(ref r);
            r.PerkProtection = _t.PerkProtectionSeconds;
            outEvents.Add((ItemHit.ShieldBlocked, rider, other, item));
            return true;
        }

        void Unbalance(ref RiderState r, int rider,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            var drifting = r.DriftSide != 0;
            HitRules.Stumble(ref r, _t);
            Protect(ref r, rider, drifting, outEvents);
        }

        void Protect(ref RiderState r, int rider, bool wasDrifting,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            r.PerkProtection = _t.PerkProtectionSeconds;
            // Its value is the boost paid, which is none.
            if (wasDrifting) outEvents.Add((ItemHit.DriftEnded, rider, -1, ItemType.None));
        }

        /// <summary>Sets off the waves whose warning is over. A user who went down meanwhile loses theirs.</summary>
        void FireWaves(RiderState[] riders, float dt,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            for (var i = 0; i < riders.Length; i++)
            {
                if (riders[i].ShockwaveTimer <= 0f) continue;
                if (riders[i].IsIncapacitated)
                {
                    riders[i].ShockwaveTimer = 0f;
                    continue;
                }

                riders[i].ShockwaveTimer = SimConstants.CountDown(riders[i].ShockwaveTimer, dt);
                if (riders[i].ShockwaveTimer > 0f) continue;
                outEvents.Add((ItemHit.ShockwaveFired, i, -1, ItemType.Shockwave));
                ShoveAside(riders, i, outEvents);
            }
        }

        /// <summary>
        /// The street wave: throws riders on the same road aside, away from its user. On a shortcut
        /// with open edges it only shakes them, since there a shove alone would throw them off.
        /// </summary>
        void ShoveAside(RiderState[] riders, int user,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            for (var i = 0; i < riders.Length; i++)
            {
                ref var r = ref riders[i];
                if (i == user || r.PathId != riders[user].PathId || r.Airborne || r.ShovedTimer > 0f || r.IsSafeFromPerks) continue;

                var along = r.S - riders[user].S;
                if (r.PathId == 0) along = Shortest(along);
                var across = r.Lateral - riders[user].Lateral;
                if (along * along + across * across > _t.ShockwaveRadius * _t.ShockwaveRadius) continue;
                if (Blocks(ref r, i, user, ItemType.Shockwave, outEvents)) continue;

                var side = MathF.Abs(across) >= ShockwaveInLine ? across : -r.Lateral;
                var drifting = r.DriftSide != 0;
                if (r.PathId == 0 || _track.Shortcuts[r.PathId - 1].HasWalls)
                    RiderContact.Throw(ref r, side < 0f ? -_t.ShockwaveShoveSpeed : _t.ShockwaveShoveSpeed, _t);
                else
                {
                    r.Speed *= _t.ShovedSpeedFactor;
                    HitRules.Stumble(ref r, _t);
                }
                Protect(ref r, i, drifting, outEvents);
                outEvents.Add((ItemHit.Stumbled, i, user, ItemType.Shockwave));
            }
        }

        void Shockwave(RiderState[] riders, int user,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            var from = _track.MainEquivalentS(riders[user].PathId, riders[user].S);
            var lateral = riders[user].Lateral;
            var reachSquared = _t.ShockwaveRadius * _t.ShockwaveRadius;

            for (var i = 0; i < riders.Length; i++)
            {
                if (i == user) continue;

                var along = Shortest(_track.MainEquivalentS(riders[i].PathId, riders[i].S) - from);
                var across = riders[i].Lateral - lateral;
                if (along * along + across * across > reachSquared) continue;

                if (riders[i].ShieldUp)
                {
                    BreakShield(ref riders[i]);
                    outEvents.Add((ItemHit.ShieldBlocked, i, user, ItemType.Shockwave));
                }
                else
                {
                    riders[i].WobbleTimer = _t.WobbleSeconds;
                    outEvents.Add((ItemHit.Wobbled, i, user, ItemType.Shockwave));
                }
            }
        }

        void DropSlick(in RiderState r, int owner)
        {
            var s = r.S - SlickDropBehind;
            s = r.PathId == 0 ? _track.Main.Wrap(s) : MathF.Max(0f, s);
            _hazards.Add(new Hazard
            {
                PathId = r.PathId,
                S = s,
                Lateral = _t.HeavyHits ? SlickSpot.Lateral(_track, _t, r.PathId, s, r.Lateral) : r.Lateral,
                Owner = owner,
            });
        }

        void HitHazards(RiderState[] riders,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            var h = 0;
            while (h < _hazards.Count)
            {
                var hazard = _hazards[h];
                var victim = FirstOver(riders, in hazard);
                if (victim < 0)
                {
                    h++;
                    continue;
                }

                if (!Blocks(ref riders[victim], victim, hazard.Owner, ItemType.Slick, outEvents))
                {
                    if (_t.HeavyHits) Unbalance(ref riders[victim], victim, outEvents);
                    else riders[victim].SpinTimer = _t.SpinSeconds;
                    riders[victim].Speed *= _t.SpinSpeedFactor;
                    outEvents.Add((ItemHit.SpunOut, victim, hazard.Owner, ItemType.Slick));
                }
                _hazards.RemoveAt(h);
            }
        }

        /// <summary>The first grounded rider on the hazard, or -1. A rider who fell off can't trigger it.</summary>
        int FirstOver(RiderState[] riders, in Hazard hazard)
        {
            if (hazard.Age < _t.SlickArmForAllSeconds - SimConstants.TimerEpsilon) return -1;
            var armed = hazard.Age >= _t.SlickArmSeconds - SimConstants.TimerEpsilon;
            for (var i = 0; i < riders.Length; i++)
            {
                if (riders[i].Airborne || riders[i].RespawnTimer > 0f
                    || (i == hazard.Owner && !armed)) continue;
                if (_t.HeavyHits && (riders[i].IsSafeFromPerks || riders[i].ShovedTimer > 0f)) continue;
                if (Touches(in riders[i], hazard.PathId, hazard.S, hazard.Lateral)) return i;
            }
            return -1;
        }

        void PickUp(ref RiderState r, int rider, int riderCount, IReadOnlyList<int> standings,
            ref SimRandom rng, List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            if (r.PathId != 0 || r.HeldItem != ItemType.None
                || r.Height - _track.GroundHeight(0, r.S) >= MaxPickupHeight)
                return;
            if (_t.HeavyHits && r.FinishTick >= 0) return;

            for (var i = 0; i < _boxTimers.Length; i++)
            {
                var box = _track.ItemBoxes[i];
                if (!BoxActive(i) || !Touches(in r, 0, box.S, box.Lateral)) continue;

                var position = PositionOf(rider, standings);
                r.HeldItem = _t.HeavyHits
                    ? ItemTable.PickStreet(position, riderCount, ref rng)
                    : ItemTable.Pick(position, riderCount, ref rng);
                _boxTimers[i] = _t.ItemBoxRespawnSeconds;
                outEvents.Add((ItemHit.PickedUp, rider, -1, r.HeldItem));
                return;
            }
        }

        bool Touches(in RiderState r, int pathId, float s, float lateral)
        {
            if (r.PathId != pathId) return false;

            var along = r.S - s;
            if (pathId == 0) along = Shortest(along);
            return MathF.Abs(along) <= _t.PickupRadius
                && MathF.Abs(r.Lateral - lateral) <= _t.PickupRadius;
        }

        /// <summary>A main-path distance taken the short way round the lap.</summary>
        float Shortest(float delta)
        {
            delta = _track.Main.Wrap(delta);
            return delta > _track.LapLength / 2f ? delta - _track.LapLength : delta;
        }

        static void BreakShield(ref RiderState r)
        {
            r.ShieldUp = false;
            r.ShieldTimer = 0f;
        }

        static int PositionOf(int rider, IReadOnlyList<int> standings)
        {
            for (var k = 0; k < standings.Count; k++)
                if (standings[k] == rider) return k + 1;
            throw new ArgumentException("A rider is missing from the standings.", nameof(standings));
        }
    }
}
