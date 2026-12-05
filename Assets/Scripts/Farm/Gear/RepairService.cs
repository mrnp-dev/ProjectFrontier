namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Blacksmith repair service (#231) built on <see cref="RepairRules"/> and <see cref="RepairCostTable"/>.
    /// Pure C#, allocation-free and engine-free. Quoting and repairing share the same ordering so the
    /// price shown to the player always matches the price charged.
    /// </summary>
    public static class RepairService
    {
        /// <summary>
        /// Quotes a repair. Never mutates the instance or the gold. Negative gold is treated as zero for
        /// affordability. Cost is 0 when refused for NoItem, Broken or NotDamaged.
        /// </summary>
        public static RepairQuote Quote(GearInstance gear, int gold)
        {
            GearDef def = gear != null ? GearDefs.Get(gear.DefId) : null;
            if (gear == null || def == null)
                return new RepairQuote(0, false, false, RepairRefusal.NoItem);

            int safeGold = gold < 0 ? 0 : gold;
            int cost = RepairRules.RepairCost(gear, def);
            bool canRepair = RepairRules.CanRepair(gear, def);

            if (!canRepair && GearRules.BreaksPermanently(def.Kind) && gear.Durability <= 0)
                return new RepairQuote(0, safeGold >= 0, false, RepairRefusal.Broken);

            if (RepairRules.Missing(gear, def) == 0)
                return new RepairQuote(0, safeGold >= 0, canRepair, RepairRefusal.NotDamaged);

            if (cost > safeGold)
                return new RepairQuote(cost, false, canRepair, RepairRefusal.NotEnoughGold);

            return new RepairQuote(cost, true, canRepair, RepairRefusal.None);
        }

        /// <summary>
        /// Performs a repair, deducting the quoted cost exactly once. Refusals leave both the instance and
        /// the gold untouched. Returns <see cref="RepairRefusal.None"/> on success.
        /// </summary>
        public static RepairRefusal Repair(GearInstance gear, ref int gold)
        {
            RepairQuote quote = Quote(gear, gold);
            if (!quote.Ok) return quote.Refusal;

            GearDef def = GearDefs.Get(gear.DefId);
            gold -= quote.Cost;
            RepairRules.Repair(gear, def);
            return RepairRefusal.None;
        }
    }
}
