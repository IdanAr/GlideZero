using System;

namespace GlideZero.Simulation
{
    /// <summary>
    /// What a street rival does with perks: which box it goes for, which slick it goes round and
    /// when it uses what it holds. It is asked each time the rival looks at the road, and
    /// allocates nothing. Its chances are its own, so where no perks are the rival rides as if
    /// there were no such thing.
    /// </summary>
    public sealed class RivalPerks
    {
        // Using
        const float ShockwaveReach = 8f;
        const float SlickLeast = 6f;
        const float SlickMost = 20f;
        const float ShieldReach = 15f;
        const float BoostStraight = 45f;
        const float BoostCurvature = 0.02f;
        const float RoadStep = 4f;
        /// <summary>One that misses its moment holds the perk this long, and then just uses it.</summary>
        const float HoldSeconds = 6f;
        /// <summary>One that waits for its moment waits no longer than this: full hands take no new perk.</summary>
        const float WaitSeconds = 15f;

        // Riding
        const float BoxAhead = 40f;
        const float SlickAhead = 30f;
        /// <summary>Metres kept from a barrel on the way to a box.</summary>
        const float BarrelClearance = 0.4f;
        /// <summary>Metres kept from a slick, past where it reaches.</summary>
        const float SlickClearance = 0.6f;

        const uint SeedMix = 0x9E3779B9u;
        const int RngWarmUp = 8;

        readonly int _index;
        readonly RivalProfile _profile;
        readonly RivalRoute _route;
        SimRandom _rng;

        ItemType _held;
        bool _well;
        float _heldSeconds;
        /// <summary>The row of boxes and the slick it last made up its mind about.</summary>
        float _row = float.NaN;
        bool _wantsRow;
        float _slickS = float.NaN;
        float _slickLateral;
        bool _seesSlick;

        public RivalPerks(int index, RivalProfile profile, RivalRoute route, uint seed)
        {
            _index = index;
            _profile = profile;
            _route = route ?? throw new ArgumentNullException(nameof(route));
            _rng = new SimRandom(seed ^ SeedMix);
            for (var k = 0; k < RngWarmUp; k++) _rng.NextUInt();
        }

        /// <summary>Whether to press the button now. seconds is how long ago it was last asked.</summary>
        public bool Use(RaceSimulation sim, in RiderState r, float seconds)
        {
            if (r.HeldItem != _held)
            {
                _held = r.HeldItem;
                _heldSeconds = 0f;
                _well = _held != ItemType.None && _rng.NextFloat() < _profile.PerkChance;
            }
            if (_held == ItemType.None) return false;

            _heldSeconds += seconds;
            if (_heldSeconds <= _profile.PerkDelay) return false;
            var use = _heldSeconds >= (_well ? WaitSeconds : HoldSeconds) || _well && IsTheMoment(sim, in r);
            // The next one is a new one, even if it is the same.
            if (use) _held = ItemType.None;
            return use;
        }

        bool IsTheMoment(RaceSimulation sim, in RiderState r)
        {
            switch (_held)
            {
                case ItemType.Shockwave: return SomebodyToShove(sim, in r);
                case ItemType.Slick: return SomebodyWithin(sim, in r, -SlickMost, -SlickLeast);
                case ItemType.Shield: return SomebodyWithin(sim, in r, -ShieldReach, ShieldReach) || IsAimedAt(sim);
                case ItemType.Boost: return r.BoostActiveTimer <= 0f && !r.Airborne && r.DriftSide == 0 && PlainRoadAhead(sim, in r);
                case ItemType.Lightning: return SomebodyToStrike(sim);
                default: return false;
            }
        }

        bool SomebodyToShove(RaceSimulation sim, in RiderState r)
        {
            for (var i = 0; i < sim.RiderCount; i++)
            {
                ref readonly var other = ref sim.Rider(i);
                if (i == _index || other.PathId != r.PathId || other.Airborne || other.ShovedTimer > 0f
                    || other.IsSafeFromPerks) continue;
                var along = Along(sim.Config.Track, in r, other.S);
                var across = other.Lateral - r.Lateral;
                if (along * along + across * across <= ShockwaveReach * ShockwaveReach) return true;
            }
            return false;
        }

        bool SomebodyWithin(RaceSimulation sim, in RiderState r, float from, float to)
        {
            for (var i = 0; i < sim.RiderCount; i++)
            {
                ref readonly var other = ref sim.Rider(i);
                if (i == _index || other.PathId != r.PathId || other.IsIncapacitated || other.FinishTick >= 0) continue;
                var along = Along(sim.Config.Track, in r, other.S);
                if (along >= from && along <= to) return true;
            }
            return false;
        }

        bool IsAimedAt(RaceSimulation sim)
        {
            for (var i = 0; i < sim.Items.Balls.Count; i++)
                if (sim.Items.Balls[i].Target == _index) return true;
            return false;
        }

        bool SomebodyToStrike(RaceSimulation sim)
        {
            var ahead = sim.OnePlaceAhead(_index);
            return ahead >= 0 && !sim.Rider(ahead).ShieldUp && !sim.Rider(ahead).IsSafeFromPerks;
        }

        bool PlainRoadAhead(RaceSimulation sim, in RiderState r)
        {
            if (r.PathId == 0 && RivalBrain.NextHazard(in r, sim.Config.Track, BoostStraight) >= 0) return false;
            for (var d = 0f; d <= BoostStraight; d += RoadStep)
                if (MathF.Abs(_route.Ahead(r.PathId, r.S, d, -1).Curvature) > BoostCurvature) return false;
            return true;
        }

        /// <summary>Moves the line to the nearest box of the next row, if it wants one and nothing moving is in between.</summary>
        public bool Fetch(RaceSimulation sim, in RiderState r, int taking, ref float offset)
        {
            var track = sim.Config.Track;
            if (r.HeldItem != ItemType.None || r.PathId != 0 || taking >= 0) return false;

            var metres = BoxAhead;
            var row = float.NaN;
            for (var i = 0; i < track.ItemBoxes.Count; i++)
            {
                if (!sim.Items.BoxActive(i)) continue;
                var along = track.AlongFrom(r.S, track.ItemBoxes[i].S);
                if (along <= 0f || along > metres) continue;
                metres = along;
                row = track.ItemBoxes[i].S;
            }
            if (float.IsNaN(row)) return false;

            // Drawn once each time it comes to a row.
            if (row != _row)
            {
                _row = row;
                _wantsRow = _rng.NextFloat() < _profile.BoxChance;
            }
            if (!_wantsRow || RivalBrain.NextHazard(in r, track, metres) >= 0) return false;

            var there = _route.Ahead(0, r.S, metres, -1);
            var line = there.Lateral + offset;
            var best = float.NaN;
            for (var i = 0; i < track.ItemBoxes.Count; i++)
            {
                var box = track.ItemBoxes[i];
                if (box.S != row || !sim.Items.BoxActive(i)) continue;
                var way = Math.Clamp(box.Lateral, there.Low, there.High);
                if (MathF.Abs(way - line) >= MathF.Abs(best - line) || Barred(sim, in r, metres, way - there.Lateral)) continue;
                best = way;
            }
            if (float.IsNaN(best)) return false;
            offset = best - there.Lateral;
            return true;
        }

        /// <summary>Whether something that stands still is in the way, anywhere between where the rider is and the line it would take.</summary>
        bool Barred(RaceSimulation sim, in RiderState r, float metres, float offset)
        {
            var track = sim.Config.Track;
            var keep = sim.Config.Tuning.RiderHalfWidth + BarrelClearance;
            for (var k = 0; k < track.Obstacles.Count; k++)
            {
                var o = track.Obstacles[k];
                if (o.IsTimed || o.IsFlat) continue;
                var along = track.AlongFrom(r.S, o.S);
                if (along + o.HalfLength <= 0f || along > metres) continue;
                var line = _route.Ahead(0, r.S, MathF.Max(0f, along), -1).Lateral + offset;
                if (MathF.Max(r.Lateral, line) >= o.Lateral - o.HalfWidth - keep
                    && MathF.Min(r.Lateral, line) <= o.Lateral + o.HalfWidth + keep) return true;
            }
            return false;
        }

        /// <summary>Moves the line past the next slick that lies on it, to the nearer side with room.</summary>
        public bool Avoid(RaceSimulation sim, in RiderState r, int taking, ref float offset)
        {
            // It leaves a row behind before it comes to the next lap's.
            if (!float.IsNaN(_row) && r.PathId == 0 && sim.Config.Track.AlongFrom(r.S, _row) < 0f) _row = float.NaN;

            var hazards = sim.Items.Hazards;
            var keep = sim.Config.Tuning.PickupRadius + SlickClearance;
            var metres = SlickAhead;
            var next = -1;
            for (var i = 0; i < hazards.Count; i++)
            {
                if (hazards[i].PathId != r.PathId || hazards[i].Age < _profile.ReactionSeconds) continue;
                var along = Along(sim.Config.Track, in r, hazards[i].S);
                if (along <= 0f || along > metres) continue;
                if (MathF.Abs(_route.Ahead(r.PathId, r.S, along, taking).Lateral + offset - hazards[i].Lateral) >= keep) continue;
                metres = along;
                next = i;
            }
            if (next < 0) return false;

            var slick = hazards[next];
            if (slick.S != _slickS || slick.Lateral != _slickLateral)
            {
                _slickS = slick.S;
                _slickLateral = slick.Lateral;
                _seesSlick = _rng.NextFloat() < _profile.SlickSight;
            }
            if (!_seesSlick) return false;

            var there = _route.Ahead(r.PathId, r.S, metres, taking);
            var line = there.Lateral + offset;
            var left = slick.Lateral - keep;
            var right = slick.Lateral + keep;
            var goRight = line >= slick.Lateral;
            if (left < there.Low) goRight = true;
            else if (right > there.High) goRight = false;
            offset = (goRight ? right : left) - there.Lateral;
            return true;
        }

        static float Along(TrackDefinition track, in RiderState r, float s) =>
            r.PathId == 0 ? track.AlongFrom(r.S, s) : s - r.S;
    }
}
