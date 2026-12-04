namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Static definition of one piece of gear (#98/#213). All stats are data; logic never decides them.
    /// Weapons use <see cref="Power"/>, <see cref="SkillPower"/> and <see cref="SkillIds"/>.
    /// Armor uses <see cref="BonusHp"/>, <see cref="DamageReduction"/>, <see cref="SkillBonus"/> and <see cref="Material"/>.
    /// Tools use <see cref="Efficiency"/>. <see cref="DurabilityMax"/> applies to every kind.
    /// <see cref="SkillIds"/> may be null; treat null as an empty list.
    /// </summary>
    public sealed class GearDef
    {
        public string Id;
        public ItemKind Kind;
        public string Name;
        public int Power;
        public float SkillPower;
        public int BonusHp;
        public float DamageReduction;
        public float SkillBonus;
        public float Efficiency;
        public int DurabilityMax;
        public string[] SkillIds;
        public ArmorMaterial Material;
    }
}
