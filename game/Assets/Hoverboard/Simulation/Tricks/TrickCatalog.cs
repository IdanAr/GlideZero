using System;
using System.Collections.Generic;

namespace Hoverboard.Simulation
{
    /// <summary>The tricks a rider can choose from. A loadout is four of them, one per trick key.</summary>
    public sealed class TrickCatalog
    {
        const int LoadoutSize = 4;

        readonly TrickDefinition[] _tricks;

        public IReadOnlyList<TrickDefinition> All { get; }
        public TrickDefinition this[int i] => _tricks[i];

        public TrickCatalog(IReadOnlyList<TrickDefinition> tricks)
        {
            if (tricks == null) throw new ArgumentNullException(nameof(tricks));

            _tricks = new TrickDefinition[tricks.Count];
            for (var i = 0; i < _tricks.Length; i++) _tricks[i] = tricks[i];
            All = Array.AsReadOnly(_tricks);
        }

        /// <summary>True for exactly four different indices into the catalog.</summary>
        public bool ValidateLoadout(int[] loadout)
        {
            if (loadout == null || loadout.Length != LoadoutSize) return false;

            for (var i = 0; i < loadout.Length; i++)
            {
                if (loadout[i] < 0 || loadout[i] >= _tricks.Length) return false;
                for (var j = 0; j < i; j++)
                    if (loadout[j] == loadout[i]) return false;
            }
            return true;
        }

        public static TrickCatalog Default { get; } = new TrickCatalog(new[]
        {
            new TrickDefinition("grab", "Grab", TrickKind.Grab, 0.35f, 0.60f),
            new TrickDefinition("spin", "Spin", TrickKind.Spin, 0.45f, 0.80f),
            new TrickDefinition("kickflip", "Kickflip", TrickKind.Flip, 0.50f, 0.90f),
            new TrickDefinition("tailwhip", "Tailwhip", TrickKind.Spin, 0.55f, 1.00f),
            new TrickDefinition("backflip", "Backflip", TrickKind.Flip, 0.70f, 1.20f),
            new TrickDefinition("superman", "Superman", TrickKind.Grab, 0.80f, 1.35f),
            new TrickDefinition("corkscrew", "Corkscrew", TrickKind.Spin, 0.90f, 1.50f),
            new TrickDefinition("doubleback", "Double Back", TrickKind.Flip, 1.00f, 1.70f),
        });
    }
}
