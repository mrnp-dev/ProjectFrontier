namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Static definition for a tree species (#220). <see cref="Id"/> is a plain string key;
    /// tree ids are not yet registered in ItemCatalog.
    /// </summary>
    public sealed class TreeDef
    {
        public string Id { get; }
        public TreeKind Kind { get; }
        public string Name { get; }
        public int HitsToFell { get; }
        public int WoodYield { get; }
        public float RegrowSec { get; }
        public int MinToolTier { get; }

        public TreeDef(
            string id,
            TreeKind kind,
            string name,
            int hitsToFell,
            int woodYield,
            float regrowSec,
            int minToolTier)
        {
            Id = id;
            Kind = kind;
            Name = name;
            HitsToFell = hitsToFell;
            WoodYield = woodYield;
            RegrowSec = regrowSec;
            MinToolTier = minToolTier;
        }
    }
}
