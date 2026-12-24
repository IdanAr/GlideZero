using System;

namespace GlideZero.Simulation
{
    /// <summary>
    /// The brains of a race's computer riders. Each tick, before the race steps, it writes
    /// the bots' inputs and leaves everyone else's alone.
    /// </summary>
    public sealed class BotController
    {
        const uint SeedMultiplier = 7919u;

        /// <summary>One per rider in grid order; null for riders who aren't bots.</summary>
        readonly IBrain[] _brains;

        public BotController(RaceConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (config.Riders == null) throw new ArgumentException("The race has no riders.", nameof(config));

            _brains = new IBrain[config.Riders.Count];
            RivalRoute route = null;
            for (var i = 0; i < _brains.Length; i++)
            {
                var entry = config.Riders[i];
                if (entry == null || !entry.IsBot) continue;
                var seed = unchecked(config.Seed * SeedMultiplier + (uint)i);
                if (config.Track.Rules == RidingRules.Street)
                    _brains[i] = new RivalBrain(i, RivalProfile.For(entry.Difficulty), seed,
                        route ??= new RivalRoute(config.Track, config.Tuning));
                else
                    _brains[i] = new BotBrain(i, BotProfile.For(entry.Difficulty), seed);
            }
        }

        /// <summary>Writes the input of every bot slot. Call once per tick, before Step.</summary>
        public void FillInputs(RaceSimulation sim, Span<RiderInput> inputs)
        {
            if (sim == null) throw new ArgumentNullException(nameof(sim));
            if (inputs.Length != _brains.Length)
                throw new ArgumentException(
                    $"Expected {_brains.Length} inputs, one per rider, not {inputs.Length}.", nameof(inputs));

            for (var i = 0; i < _brains.Length; i++)
                if (_brains[i] != null) inputs[i] = _brains[i].Think(sim);
        }
    }
}
