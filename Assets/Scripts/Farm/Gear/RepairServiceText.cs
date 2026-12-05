namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Player-facing strings for the blacksmith repair service (#231). Called on a button press only,
    /// so the small string concatenation is acceptable; nothing here runs per frame.
    /// </summary>
    public static class RepairServiceText
    {
        /// <summary>Short price label, e.g. "Repair Rusty Blade: 100G". Null gear means nothing to fix.</summary>
        public static string QuoteText(GearInstance gear)
        {
            if (gear == null) return "Repair: nothing to fix";

            GearDef def = GearDefs.Get(gear.DefId);
            string name = def != null ? def.Name : "Item";
            int cost = RepairRules.RepairCost(gear, def);
            return "Repair " + name + ": " + cost + "G";
        }

        /// <summary>Reason text for a refused repair. <see cref="RepairRefusal.None"/> maps to an empty string.</summary>
        public static string RefusalText(RepairRefusal refusal)
        {
            switch (refusal)
            {
                case RepairRefusal.NoItem: return "No item to repair.";
                case RepairRefusal.Broken: return "This piece is broken and cannot be repaired.";
                case RepairRefusal.NotDamaged: return "Already at full durability.";
                case RepairRefusal.NotEnoughGold: return "Not enough gold.";
                default: return "";
            }
        }
    }
}
