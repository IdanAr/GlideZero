namespace GlideZero.Simulation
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

        /// <summary>The same by the street rules, where the ball is one more thing to get. The leader has nobody to throw it at.</summary>
        public static ItemType PickStreet(int position, int riderCount, ref SimRandom rng)
        {
            var group = riderCount <= 1 ? Middle : (position - 1) * Groups / riderCount;
            var roll = rng.Range(0, TotalWeight);

            // Shares of Shockwave, Slick, Shield and Lightning; Boost takes the rest.
            if (position == 1 && riderCount > 1) return Share(roll, 20, 40, 40, 0);
            switch (group)
            {
                case Front: return Share(roll, 20, 35, 30, 15);
                case Back: return Share(roll, 25, 10, 10, 25);
                default: return Share(roll, 20, 20, 20, 20);
            }
        }

        static ItemType Share(int roll, int shockwave, int slick, int shield, int lightning)
        {
            if ((roll -= shockwave) < 0) return ItemType.Shockwave;
            if ((roll -= slick) < 0) return ItemType.Slick;
            if ((roll -= shield) < 0) return ItemType.Shield;
            return roll < lightning ? ItemType.Lightning : ItemType.Boost;
        }

        static ItemType At(int roll, int shockwaveEnd, int slickEnd, int shieldEnd)
        {
            if (roll < shockwaveEnd) return ItemType.Shockwave;
            if (roll < slickEnd) return ItemType.Slick;
            return roll < shieldEnd ? ItemType.Shield : ItemType.Boost;
        }
    }
}
