namespace ProjectFrontier.Farm
{
    /// <summary>Pure rules for first-run hints and loading tips (#152): data-driven lists, a seen bitmask, tip rotation.</summary>
    public static class HintRules
    {
        public const int Move = 0, Interact = 1, Attack = 2, Inventory = 3;

        public static readonly string[] Hints =
        {
            "Drag the left side of the screen to move.",
            "Tap INTERACT near crops, doors and people.",
            "Tap ATTACK to fight when enemies are close.",
            "Tap BAG to open your inventory.",
        };

        public static readonly string[] Tips =
        {
            "Water your crops every day so they keep growing.",
            "Sleep restores energy. Tired farmers work slowly.",
            "Talk to villagers daily; they remember you.",
            "Defend the gate on raid days.",
            "Repair tools and weapons at the blacksmith.",
        };

        public static int Count => Hints.Length;

        // Kept local so the pure Farm assembly does not depend on the Net assembly (SaveSlots lives there).
        private const int SlotCount = 3;
        private static int ClampSlot(int slot) => slot < 1 ? 1 : (slot > SlotCount ? SlotCount : slot);

        /// <summary>PlayerPrefs key for a save slot's seen-hint mask; slots outside 1..3 clamp to the nearest valid slot.</summary>
        public static string SlotKey(int slot) => "pf_hints_slot" + ClampSlot(slot);

        public static bool IsSeen(int mask, int hint) => hint >= 0 && hint < 31 && (mask & (1 << hint)) != 0;

        public static int MarkSeen(int mask, int hint) => hint >= 0 && hint < 31 ? mask | (1 << hint) : mask;

        public static bool AllSeen(int mask) => mask == (1 << Count) - 1 || (mask & ((1 << Count) - 1)) == (1 << Count) - 1;

        /// <summary>First unseen hint in order, or -1 when all were seen.</summary>
        public static int NextUnseen(int mask)
        {
            for (int i = 0; i < Count; i++) if (!IsSeen(mask, i)) return i;
            return -1;
        }

        /// <summary>Tip for a counter, wrapping; safe for negative counters and empty lists.</summary>
        public static string TipAt(string[] tips, int index)
        {
            if (tips == null || tips.Length == 0) return string.Empty;
            int i = index % tips.Length;
            if (i < 0) i += tips.Length;
            return tips[i];
        }

        public static string HintText(int hint) => hint >= 0 && hint < Count ? Hints[hint] : string.Empty;
    }
}
