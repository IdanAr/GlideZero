using System.Collections.Generic;
using Hoverboard.Simulation;

namespace Hoverboard.Game.Race
{
    /// <summary>What a tick's events say together. A hit's outcome comes as an event of its own.</summary>
    static class HitEvents
    {
        /// <summary>A wall that was only grazed: the rider neither stumbled nor fell.</summary>
        public static bool IsScrape(IReadOnlyList<SimEvent> events, int index) =>
            events[index].Type == SimEventType.WallHit
            && !Has(events, SimEventType.Stumbled, events[index].Rider)
            && !Has(events, SimEventType.Fell, events[index].Rider);

        /// <summary>A boost that began because a drift paid it.</summary>
        public static bool IsDriftBoost(IReadOnlyList<SimEvent> events, int index)
        {
            if (events[index].Type != SimEventType.BoostStarted) return false;
            for (var i = 0; i < events.Count; i++)
                if (events[i].Type == SimEventType.DriftEnded && events[i].Rider == events[index].Rider && events[i].Value > 0)
                    return true;
            return false;
        }

        static bool Has(IReadOnlyList<SimEvent> events, SimEventType type, int rider)
        {
            for (var i = 0; i < events.Count; i++)
                if (events[i].Type == type && events[i].Rider == rider) return true;
            return false;
        }
    }
}
