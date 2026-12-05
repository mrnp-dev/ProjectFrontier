using System;
using System.Collections.Generic;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// One tree that is not in its default state (#232): partly chopped, or felled and regrowing.
    /// Trees at full health are not listed. <see cref="index"/> points into <see cref="TreeGrove.DefaultSpots"/>.
    /// </summary>
    [Serializable]
    public sealed class TreeSaveEntry
    {
        public int index;
        public int hits;
        public bool felled;
        /// <summary>Seconds left until the stump regrows, as of the save time.</summary>
        public float regrowSec;
    }

    /// <summary>
    /// Optional farm-save block for trees and the axe (#232). Missing in older saves, which load as: every tree
    /// standing, axe at full durability. No <see cref="FarmSaveData.version"/> bump.
    /// </summary>
    [Serializable]
    public sealed class GroveSaveData
    {
        /// <summary>-1 = not saved (older saves): the axe loads at full durability.</summary>
        public int axeDurability = -1;
        public List<TreeSaveEntry> trees = new List<TreeSaveEntry>();
    }
}
