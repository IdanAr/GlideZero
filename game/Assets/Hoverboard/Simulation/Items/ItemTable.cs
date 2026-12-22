namespace Hoverboard.Simulation
{
    /// <summary>Which item a box gives: riders further back get stronger ones.</summary>
    public static class ItemTable
    {
        const int Front = 0;
        const int Middle = 1;
        const int Back = 2;
        const int Groups = 3;
        const int TotalWeight = 100;

        /// <summary>position is 1-based. A lone rider counts as being in the middle.</summary>
        public static ItemType Pick(int position, int riderCount, ref SimRandom rng)
        {
            var group = riderCount <= 1 ? Middle : (position - 1) * Groups / riderCount;
            var roll = rng.Range(0, TotalWeight);

            // Cumulative weights of Shockwave, Slick and Shield; Boost takes the rest.
            switch (group)
            {
                case Front: return At(roll, 20, 60, 100);
                case Back: return At(roll, 35, 45, 55);
                default: return At(roll, 25, 50, 75);
            }
        }

        static ItemType At(int roll, int shockwaveEnd, int slickEnd, int shieldEnd)
        {
            if (roll < shockwaveEnd) return ItemType.Shockwave;
            if (roll < slickEnd) return ItemType.Slick;
            return roll < shieldEnd ? ItemType.Shield : ItemType.Boost;
        }
    }
}
