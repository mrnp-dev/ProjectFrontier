using System.Collections.Generic;

namespace ProjectFrontier.Farm
{
    /// <summary>One owned item and how many the Homestead Bag holds, for the icon grid (#97).</summary>
    public struct InventoryIconSlot
    {
        public string ItemId;
        public int Count;

        public InventoryIconSlot(string id, int count)
        {
            ItemId = id;
            Count = count;
        }
    }

    /// <summary>
    /// Pure data lookup that keeps the Homestead Bag icon grid data-driven (#97).
    /// <see cref="ArtKeyFor"/> returns the item id used to drop art into
    /// Resources/Icons/Items/&lt;itemId&gt;.png without code changes; until art exists the UI
    /// falls back to a per-category placeholder via <see cref="FallbackKeyFor"/>.
    /// No save state and no allocation beyond the caller's slot list.
    /// </summary>
    public static class ItemIconLookup
    {
        /// <summary>Resources file name (without extension) for an item's icon; empty for a null item.</summary>
        public static string ArtKeyFor(ItemDef item) => item != null ? item.Id : string.Empty;

        /// <summary>Placeholder art key for an item category, used when no item-specific icon exists.</summary>
        public static string FallbackKeyFor(ItemCategory category) => category switch
        {
            ItemCategory.Seed => "placeholder_seed",
            ItemCategory.Herb => "placeholder_herb",
            ItemCategory.Potion => "placeholder_potion",
            ItemCategory.Food => "placeholder_food",
            ItemCategory.Tool => "placeholder_tool",
            _ => "placeholder_material"
        };

        /// <summary>
        /// Clears <paramref name="into"/> then adds one slot per owned catalog item in catalog order.
        /// Returns how many slots were added. No LINQ; only grows the caller's list.
        /// </summary>
        public static int CollectOwned(InventoryState inv, List<InventoryIconSlot> into)
        {
            if (into == null) return 0;
            into.Clear();
            if (inv == null) return 0;

            int added = 0;
            for (int i = 0; i < ItemCatalog.AllItems.Length; i++)
            {
                ItemDef item = ItemCatalog.AllItems[i];
                int count = inv.GetCount(item.Id);
                if (count <= 0) continue;
                into.Add(new InventoryIconSlot(item.Id, count));
                added++;
            }
            return added;
        }

        /// <summary>
        /// Keeps the current selection if it is still owned, otherwise prefers the currently equipped
        /// seed, otherwise picks the first owned item. Returns null when nothing is owned.
        /// </summary>
        public static string ResolveSelection(string currentId, List<InventoryIconSlot> owned, string preferredSeedId)
        {
            if (owned == null || owned.Count == 0) return null;
            if (Contains(owned, currentId)) return currentId;
            if (Contains(owned, preferredSeedId)) return preferredSeedId;
            return owned[0].ItemId;
        }

        private static bool Contains(List<InventoryIconSlot> owned, string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i].ItemId == itemId) return true;
            }
            return false;
        }
    }
}
