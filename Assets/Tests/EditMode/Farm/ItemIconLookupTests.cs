using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class ItemIconLookupTests
    {
        private static List<InventoryIconSlot> Slots(params string[] itemIds)
        {
            var list = new List<InventoryIconSlot>(itemIds.Length);
            for (int i = 0; i < itemIds.Length; i++) list.Add(new InventoryIconSlot(itemIds[i], 1));
            return list;
        }

        [Test]
        public void ArtKeyFor_ReturnsCatalogId_AndEmptyForNull()
        {
            ItemDef item = ItemCatalog.GetItem(ItemCatalog.SeedMoonmint);
            Assert.IsNotNull(item);
            Assert.AreEqual(ItemCatalog.SeedMoonmint, ItemIconLookup.ArtKeyFor(item));
            Assert.AreEqual("", ItemIconLookup.ArtKeyFor(null));
        }

        [Test]
        public void FallbackKeyFor_EachCategoryMapsToDistinctNonEmptyKey()
        {
            var keys = new HashSet<string>();
            var categories = (ItemCategory[])System.Enum.GetValues(typeof(ItemCategory));
            foreach (ItemCategory category in categories)
            {
                string key = ItemIconLookup.FallbackKeyFor(category);
                Assert.IsFalse(string.IsNullOrEmpty(key));
                keys.Add(key);
            }
            Assert.AreEqual(categories.Length, keys.Count); // one distinct key per category (Tool added in #232)
        }

        [Test]
        public void FallbackKeyFor_Tool_HasItsOwnKey_NotMaterial()
        {
            Assert.AreEqual("placeholder_tool", ItemIconLookup.FallbackKeyFor(ItemCategory.Tool));
            Assert.AreNotEqual(ItemIconLookup.FallbackKeyFor(ItemCategory.Material), ItemIconLookup.FallbackKeyFor(ItemCategory.Tool));
        }

        [Test]
        public void CollectOwned_AddsOwnedItemsInCatalogOrder_ClearsOnEachCall()
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.PotionMoonmintSalve, 3);
            inv.AddItem(ItemCatalog.SeedSunpetal, 1);

            var slots = new List<InventoryIconSlot> { new InventoryIconSlot("stale", 99) };
            int added = ItemIconLookup.CollectOwned(inv, slots);

            Assert.AreEqual(2, added);
            Assert.AreEqual(2, slots.Count);
            // Catalog order: SeedSunpetal (index 1) before PotionMoonmintSalve (index 6), regardless of add order.
            Assert.AreEqual(ItemCatalog.SeedSunpetal, slots[0].ItemId);
            Assert.AreEqual(ItemCatalog.PotionMoonmintSalve, slots[1].ItemId);
            Assert.AreEqual(inv.GetCount(ItemCatalog.SeedSunpetal), slots[0].Count);
            Assert.AreEqual(inv.GetCount(ItemCatalog.PotionMoonmintSalve), slots[1].Count);

            // Second call clears the previous contents rather than appending.
            int addedAgain = ItemIconLookup.CollectOwned(inv, slots);
            Assert.AreEqual(2, addedAgain);
            Assert.AreEqual(2, slots.Count);
        }

        [Test]
        public void ResolveSelection_KeepsCurrentElsePreferredElseFirst_AndNullWhenEmpty()
        {
            var owned = Slots(ItemCatalog.SeedMoonmint, ItemCatalog.HerbSunpetal);

            // Current still owned -> keep it.
            Assert.AreEqual(ItemCatalog.HerbSunpetal,
                ItemIconLookup.ResolveSelection(ItemCatalog.HerbSunpetal, owned, ItemCatalog.SeedMoonmint));

            // Current gone, preferred owned -> preferred.
            Assert.AreEqual(ItemCatalog.SeedMoonmint,
                ItemIconLookup.ResolveSelection(ItemCatalog.PotionEmberTonic, owned, ItemCatalog.SeedMoonmint));

            // Both gone -> first owned.
            Assert.AreEqual(ItemCatalog.SeedMoonmint,
                ItemIconLookup.ResolveSelection(ItemCatalog.PotionEmberTonic, owned, ItemCatalog.PotionEmberTonic));

            // Nothing owned -> null.
            Assert.IsNull(ItemIconLookup.ResolveSelection(ItemCatalog.SeedMoonmint, new List<InventoryIconSlot>(), ItemCatalog.SeedMoonmint));
            Assert.IsNull(ItemIconLookup.ResolveSelection(null, null, null));
        }
    }
}
