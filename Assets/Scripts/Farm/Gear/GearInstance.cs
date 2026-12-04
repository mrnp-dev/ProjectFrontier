namespace ProjectFrontier.Farm
{
    /// <summary>One saved gear instance (#98/#213): a definition id plus its own tier, durability and roll seed.</summary>
    public sealed class GearInstance
    {
        public string Id;
        public string DefId;
        public int Tier;
        public int Durability;
        public int RolledSeed;
    }
}
