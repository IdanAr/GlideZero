using System;

namespace Hoverboard.Simulation
{
    /// <summary>
    /// How a computer rider picks tricks: at each jump the longest that lands, or, by mistake,
    /// one step longer. Allocates nothing once set up.
    /// </summary>
    sealed class BotTricks
    {
        const float TrickMargin = 0.05f;
        const int TrickOptions = 8;

        readonly int _index;
        readonly float _errorChance;

        // The loadout's tricks, shortest first. Filled by Prepare.
        readonly sbyte[] _optionSlot = new sbyte[TrickOptions];
        readonly bool[] _optionBig = new bool[TrickOptions];
        readonly float[] _optionSeconds = new float[TrickOptions];
        bool _optionsReady;

        bool _windowHandled;
        sbyte _secondTapSlot = -1;

        public BotTricks(int riderIndex, float errorChance)
        {
            _index = riderIndex;
            _errorChance = errorChance;
        }

        /// <summary>Call before anything else, every tick.</summary>
        public void Prepare(RaceSimulation sim)
        {
            if (!_optionsReady) BuildTrickOptions(sim);
        }

        /// <summary>The rider can't tap now: a big trick's second tap would be too late after this.</summary>
        public void Forget() => _secondTapSlot = -1;

        public void Think(RaceSimulation sim, in RiderState r, TrackDefinition track, ref SimRandom rng,
            ref RiderInput input)
        {
            if (_secondTapSlot >= 0)
            {
                // The second tap of a big trick, on the tick after the first.
                input.TrickSlot = _secondTapSlot;
                input.TrickTaps = 1;
                _secondTapSlot = -1;
                return;
            }

            if (!r.Trick.WindowOpen)
            {
                _windowHandled = false;
                return;
            }
            if (_windowHandled || r.Airborne || r.Trick.Slot >= 0) return;
            _windowHandled = true;

            var ramp = UpcomingRamp(track, r.S);
            if (ramp < 0) return;

            var air = RampMath.Airtime(r.Speed, track.Ramps[ramp], sim.Config.Tuning.Gravity);
            var fits = air + sim.Tuning(_index).LandingTolerance - TrickMargin;
            var choice = -1;
            for (var k = 0; k < TrickOptions; k++)
                if (_optionSeconds[k] <= fits) choice = k;

            var error = rng.NextFloat() < _errorChance;
            if (error) choice = Math.Min(choice + 1, TrickOptions - 1);
            if (choice < 0) return;

            input.TrickSlot = _optionSlot[choice];
            input.TrickTaps = 1;
            if (_optionBig[choice]) _secondTapSlot = _optionSlot[choice];
        }

        /// <summary>The eight (slot, size) choices of the loadout, sorted by duration, ties in slot order.</summary>
        void BuildTrickOptions(RaceSimulation sim)
        {
            var loadout = sim.Config.Riders[_index].Loadout;
            var catalog = sim.Config.Tricks;
            var n = 0;
            for (var slot = 0; slot < loadout.Length; slot++)
            {
                var trick = catalog[loadout[slot]];
                Insert(ref n, (sbyte)slot, false, trick.SmallSeconds);
                Insert(ref n, (sbyte)slot, true, trick.BigSeconds);
            }
            _optionsReady = true;
        }

        void Insert(ref int n, sbyte slot, bool big, float seconds)
        {
            var at = n;
            while (at > 0 && _optionSeconds[at - 1] > seconds)
            {
                _optionSlot[at] = _optionSlot[at - 1];
                _optionBig[at] = _optionBig[at - 1];
                _optionSeconds[at] = _optionSeconds[at - 1];
                at--;
            }
            _optionSlot[at] = slot;
            _optionBig[at] = big;
            _optionSeconds[at] = seconds;
            n++;
        }

        /// <summary>The ramp whose lip comes next along the main path, or -1.</summary>
        static int UpcomingRamp(TrackDefinition track, float s)
        {
            var best = -1;
            var bestAhead = float.MaxValue;
            for (var i = 0; i < track.Ramps.Count; i++)
            {
                var ahead = track.Ramps[i].SLip - s;
                if (track.Main.Closed) ahead = track.Main.Wrap(ahead);
                if (ahead > 0f && ahead < bestAhead)
                {
                    best = i;
                    bestAhead = ahead;
                }
            }
            return best;
        }
    }
}
