namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Tier data (#98 §2.2, #213): five tiers Common..Legendary with the number of active skill buttons.
    /// StatScale values are placeholders for tuning; the design doc does not define them yet.
    /// </summary>
    public static class TierTable
    {
        /// <summary>The HUD has four skill slots (#92); the model never shows more than this.</summary>
        public const int MaxSkillButtons = 4;

        public readonly struct TierRow
        {
            public readonly string Name;
            public readonly int SkillCount;
            public readonly float StatScale;

            public TierRow(string name, int skillCount, float statScale)
            {
                Name = name;
                SkillCount = skillCount;
                StatScale = statScale;
            }
        }

        // StatScale is a placeholder for tuning, not a value from the design doc.
        private static readonly TierRow[] Rows =
        {
            new TierRow("Common", 1, 1.00f),
            new TierRow("Uncommon", 1, 1.15f),
            new TierRow("Rare", 2, 1.35f),
            new TierRow("Epic", 2, 1.60f),
            new TierRow("Legendary", 3, 2.00f)
        };

        public static int Count => Rows.Length;

        /// <summary>Row for a tier, clamped to 1..Count. Bad input never throws.</summary>
        public static TierRow Row(int tier)
        {
            if (tier < 1) tier = 1;
            else if (tier > Count) tier = Count;
            return Rows[tier - 1];
        }
    }
}
