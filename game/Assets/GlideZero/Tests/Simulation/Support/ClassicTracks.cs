using System.Collections.Generic;
using System.Linq;

namespace GlideZero.Simulation.Tests
{
    /// <summary>The tracks of the classic rules, Neon District too: the game no longer lists it, but the rules still run it.</summary>
    static class ClassicTracks
    {
        public static IReadOnlyList<TrackDefinition> All => new[] { TrackLibrary.SkyPark(), TrackLibrary.NeonDistrict() };

        public static IEnumerable<string> Ids => All.Select(t => t.Id);

        public static TrackDefinition Named(string id) => All.Single(t => t.Id == id);
    }
}
