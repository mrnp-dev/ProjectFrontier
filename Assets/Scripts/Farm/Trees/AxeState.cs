using System;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// The player's axe (#232, updated #238): a farming toolbar tool with no durability — it never wears or breaks
    /// and spends Energy per landed chop instead. Holds the current tool tier (starting at 1 / Wood) ready for
    /// future Wood -> Stone -> Iron upgrades. Pure C#, no engine types.
    /// </summary>
    public sealed class AxeState
    {
        /// <summary>Starting tool tier (Wood = 1). Both Homestead tree kinds (Oak, Pine) need tier 1.</summary>
        public const int StarterTier = 1;

        /// <summary>Current tool tier passed to <see cref="TreeRules.Chop"/>. Starts at 1 (Wood).</summary>
        public int Tier { get; private set; } = StarterTier;

        public AxeState() : this(StarterTier) { }

        public AxeState(int tier)
        {
            Tier = Math.Max(StarterTier, tier);
        }
    }
}
