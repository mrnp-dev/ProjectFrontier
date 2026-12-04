namespace ProjectFrontier.Farm
{
    /// <summary>Static tuning table for tree species (#220). No Unity types, no allocation.</summary>
    public static class TreeTable
    {
        public const int OakHitsToFell = 5;
        public const int OakWoodYield = 4;
        public const float OakRegrowSec = 1800f;
        public const int OakMinToolTier = 1;

        public const int PineHitsToFell = 3;
        public const int PineWoodYield = 3;
        public const float PineRegrowSec = 1200f;
        public const int PineMinToolTier = 1;

        /// <summary>Clamp for offline elapsed input: 30 days in seconds.</summary>
        public const float MaxElapsedSec = 30f * 86400f;

        public static readonly TreeDef Oak = new TreeDef(
            "tree_oak", TreeKind.Oak, "Oak",
            OakHitsToFell, OakWoodYield, OakRegrowSec, OakMinToolTier);

        public static readonly TreeDef Pine = new TreeDef(
            "tree_pine", TreeKind.Pine, "Pine",
            PineHitsToFell, PineWoodYield, PineRegrowSec, PineMinToolTier);

        /// <summary>Returns the definition for <paramref name="kind"/>, or null when unknown.</summary>
        public static TreeDef Get(TreeKind kind)
        {
            switch (kind)
            {
                case TreeKind.Oak: return Oak;
                case TreeKind.Pine: return Pine;
                default: return null;
            }
        }
    }
}
