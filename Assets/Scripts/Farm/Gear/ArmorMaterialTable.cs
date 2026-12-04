namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Armor material multipliers (#98 §2.4, #213): each material tilts durability, attack and skill output.
    /// Starting values in data, not logic. Unknown material values fall back to the Leather row.
    /// </summary>
    public static class ArmorMaterialTable
    {
        public readonly struct ArmorMaterialRow
        {
            public readonly float Durability;
            public readonly float Attack;
            public readonly float SkillOutput;

            public ArmorMaterialRow(float durability, float attack, float skillOutput)
            {
                Durability = durability;
                Attack = attack;
                SkillOutput = skillOutput;
            }
        }

        private static readonly ArmorMaterialRow Cloth = new ArmorMaterialRow(0.8f, 1.00f, 1.20f);
        private static readonly ArmorMaterialRow Leather = new ArmorMaterialRow(1.0f, 1.05f, 1.00f);
        private static readonly ArmorMaterialRow Metal = new ArmorMaterialRow(1.3f, 0.95f, 0.90f);

        // Indexed by ArmorMaterial value: Cloth, Leather, Metal.
        private static readonly ArmorMaterialRow[] Rows = { Cloth, Leather, Metal };

        /// <summary>Row for a material; unknown enum values fall back to Leather.</summary>
        public static ArmorMaterialRow Get(ArmorMaterial material)
        {
            int index = (int)material;
            return index >= 0 && index < Rows.Length ? Rows[index] : Leather;
        }
    }
}
