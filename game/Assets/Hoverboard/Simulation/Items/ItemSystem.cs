using System;
using System.Collections.Generic;

namespace Hoverboard.Simulation
{
    public enum ItemHit
    {
        PickedUp,
        Used,
        ShieldBlocked,
        Wobbled,
        SpunOut,
    }

    /// <summary>
    /// The item boxes, the hazards on the track and what each item does. A race steps it
    /// once per tick, after the riders have moved; it allocates nothing.
    /// </summary>
    public sealed class ItemSystem
    {
        const int HazardCapacity = 32;
        const float MaxPickupHeight = 2f;
        const float SlickDropBehind = 2f;

        readonly TrackDefinition _track;
        readonly TuningSet _t;
        readonly bool _enabled;
        /// <summary>Seconds until each box is back; 0 while it is there.</summary>
        readonly float[] _boxTimers;
        readonly List<Hazard> _hazards = new List<Hazard>(HazardCapacity);

        public IReadOnlyList<Hazard> Hazards => _hazards;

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
                    Use(riders, i, outEvents);

            HitHazards(riders, outEvents);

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
        }

        void CountTimers(RiderState[] riders, float dt)
        {
            for (var i = 0; i < riders.Length; i++)
            {
                riders[i].ShieldTimer = SimConstants.CountDown(riders[i].ShieldTimer, dt);
                if (riders[i].ShieldTimer <= 0f) riders[i].ShieldUp = false;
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

        void Use(RiderState[] riders, int user,
            List<(ItemHit hit, int rider, int other, ItemType item)> outEvents)
        {
            ref var r = ref riders[user];
            var item = r.HeldItem;
            if (item == ItemType.None || r.IsIncapacitated) return;

            r.HeldItem = ItemType.None;
            outEvents.Add((ItemHit.Used, user, -1, item));

            switch (item)
            {
                case ItemType.Shockwave:
                    Shockwave(riders, user, outEvents);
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
            _hazards.Add(new Hazard
            {
                PathId = r.PathId,
                S = r.PathId == 0 ? _track.Main.Wrap(s) : MathF.Max(0f, s),
                Lateral = r.Lateral,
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

                if (riders[victim].ShieldUp)
                {
                    BreakShield(ref riders[victim]);
                    outEvents.Add((ItemHit.ShieldBlocked, victim, hazard.Owner, ItemType.Slick));
                }
                else
                {
                    riders[victim].SpinTimer = _t.SpinSeconds;
                    riders[victim].Speed *= _t.SpinSpeedFactor;
                    outEvents.Add((ItemHit.SpunOut, victim, hazard.Owner, ItemType.Slick));
                }
                _hazards.RemoveAt(h);
            }
        }

        /// <summary>The first grounded rider on the hazard, or -1. A rider who fell off can't trigger it.</summary>
        int FirstOver(RiderState[] riders, in Hazard hazard)
        {
            var armed = hazard.Age >= _t.SlickArmSeconds - SimConstants.TimerEpsilon;
            for (var i = 0; i < riders.Length; i++)
            {
                if (riders[i].Airborne || riders[i].RespawnTimer > 0f
                    || (i == hazard.Owner && !armed)) continue;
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

            for (var i = 0; i < _boxTimers.Length; i++)
            {
                var box = _track.ItemBoxes[i];
                if (!BoxActive(i) || !Touches(in r, 0, box.S, box.Lateral)) continue;

                r.HeldItem = ItemTable.Pick(PositionOf(rider, standings), riderCount, ref rng);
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
