namespace ProjectFrontier.Combat
{
    /// <summary>
    /// Pure show/hide rule for the weapon skill buttons (#94). Dodge is always shown; skill buttons show
    /// only as many as the equipped weapon has skills, never more than <see cref="MaxButtons"/>.
    /// </summary>
    public static class SkillBarRules
    {
        public const int MaxButtons = 4;

        public static int VisibleCount(int skillCount) => skillCount < 0 ? 0 : skillCount > MaxButtons ? MaxButtons : skillCount;

        public static bool IsVisible(int slotIndex, int skillCount) => slotIndex >= 0 && slotIndex < VisibleCount(skillCount);

        /// <summary>
        /// PLACEHOLDER until the item model (docs/ITEM_MODEL.md, GearRules.ActiveSkills) exists: derives the skill count
        /// from today's forge weapon tier. Forge tier 0..3 = model tier 1..4 = 1,1,2,2 skills. Replace this one function.
        /// </summary>
        public static int PlaceholderSkillCount(int forgeWeaponTier)
        {
            int tier = (forgeWeaponTier < 0 ? 0 : forgeWeaponTier) + 1;
            return tier >= 5 ? 3 : tier >= 3 ? 2 : 1;
        }

        private static readonly string[] Labels = { "SKILL 1", "SKILL 2", "SKILL 3", "SKILL 4" };
        public static string Label(int slotIndex) => Labels[slotIndex < 0 ? 0 : slotIndex > 3 ? 3 : slotIndex];
    }
}
