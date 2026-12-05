namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Placeholder cost per missing durability point, one row per tier (Common..Legendary,
    /// same count as <see cref="TierTable.Count"/>). The numbers are placeholders proposed
    /// under ITEM_MODEL.md Q6 and must be tuned.
    /// </summary>
    public static class RepairCostTable
    {
        // Placeholder values proposed under ITEM_MODEL.md Q6; tune before ship.
        private static readonly float[] Rows = { 2.0f, 2.5f, 3.0f, 4.0f, 5.5f };

        public static int Count => Rows.Length;

        /// <summary>Cost per missing durability point for a tier, clamped to 1..Count. Bad input never throws.</summary>
        public static float CostPerPoint(int tier)
        {
            if (tier < 1) tier = 1;
            else if (tier > Rows.Length) tier = Rows.Length;
            return Rows[tier - 1];
        }
    }
}
