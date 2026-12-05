using System.Collections.Generic;
using NUnit.Framework;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Farm.Tests
{
    public class FoodPotionTests
    {
        private const long BaseTimeMs = 1_795_800_000_000L;

        // ------------------------------------------------------------------ New recipes craft

        [Test]
        public void MossyStew_CraftsFromIngredients()
        {
            AssertCraftConsumesIngredients(
                ItemCatalog.RecipeMossyStew, ItemCatalog.FoodMossyStew,
                new[] { ItemCatalog.HerbMoonmint, ItemCatalog.PartMossHide },
                new[] { 2, 1 });
        }

        [Test]
        public void SunpetalCake_CraftsFromIngredients()
        {
            AssertCraftConsumesIngredients(
                ItemCatalog.RecipeSunpetalCake, ItemCatalog.FoodSunpetalCake,
                new[] { ItemCatalog.HerbSunpetal, ItemCatalog.HerbMoonmint },
                new[] { 3, 1 });
        }

        [Test]
        public void MossbloomDraught_CraftsFromIngredients()
        {
            AssertCraftConsumesIngredients(
                ItemCatalog.RecipeMossbloomDraught, ItemCatalog.PotionMossbloomDraught,
                new[] { ItemCatalog.HerbMoonmint, ItemCatalog.HerbSunpetal },
                new[] { 2, 1 });
        }

        [Test]
        public void QuickstepBrew_CraftsFromIngredients()
        {
            AssertCraftConsumesIngredients(
                ItemCatalog.RecipeQuickstepBrew, ItemCatalog.PotionQuickstepBrew,
                new[] { ItemCatalog.HerbSunpetal, ItemCatalog.HerbMoonmint },
                new[] { 2, 1 });
        }

        [Test]
        public void NewRecipes_DoNotCraftOneIngredientShort()
        {
            AssertCannotCraftWhenShort(
                ItemCatalog.RecipeMossyStew,
                new[] { ItemCatalog.HerbMoonmint, ItemCatalog.PartMossHide },
                new[] { 2, 1 });
            AssertCannotCraftWhenShort(
                ItemCatalog.RecipeSunpetalCake,
                new[] { ItemCatalog.HerbSunpetal, ItemCatalog.HerbMoonmint },
                new[] { 3, 1 });
            AssertCannotCraftWhenShort(
                ItemCatalog.RecipeMossbloomDraught,
                new[] { ItemCatalog.HerbMoonmint, ItemCatalog.HerbSunpetal },
                new[] { 2, 1 });
            AssertCannotCraftWhenShort(
                ItemCatalog.RecipeQuickstepBrew,
                new[] { ItemCatalog.HerbSunpetal, ItemCatalog.HerbMoonmint },
                new[] { 2, 1 });
        }

        [Test]
        public void NewRecipe_IsLockedUntilUnlocked()
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.HerbMoonmint, 2);
            inv.AddItem(ItemCatalog.PartMossHide, 1);

            Assert.IsFalse(inv.IsRecipeUnlocked(ItemCatalog.RecipeMossyStew));
            Assert.IsFalse(inv.CanCraft(ItemCatalog.RecipeMossyStew));
            Assert.IsFalse(inv.TryCraft(ItemCatalog.RecipeMossyStew, out _));

            Assert.IsTrue(inv.UnlockRecipe(ItemCatalog.RecipeMossyStew));
            Assert.IsTrue(inv.IsRecipeUnlocked(ItemCatalog.RecipeMossyStew));
            Assert.IsTrue(inv.CanCraft(ItemCatalog.RecipeMossyStew));
        }

        // ------------------------------------------------------------------ Potion behaviour

        [Test]
        public void MossbloomDraught_HealsWithoutTimedBuff()
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.PotionMossbloomDraught, 1);

            Assert.IsTrue(inv.TryUsePotion(ItemCatalog.PotionMossbloomDraught, BaseTimeMs, out ItemDef used));
            Assert.AreEqual(0, inv.GetCount(ItemCatalog.PotionMossbloomDraught));
            Assert.AreEqual(0, inv.ActiveBuffs.Count, "Heal has no duration, so no timed buff is applied");
            Assert.AreEqual(BuffKind.Heal, used.Buff);
            Assert.AreEqual(55f, used.BuffMagnitude);
        }

        [Test]
        public void QuickstepBrew_AppliesSwiftnessThenExpires()
        {
            var inv = new InventoryState(seedStarterKit: false);
            inv.AddItem(ItemCatalog.PotionQuickstepBrew, 1);

            Assert.IsTrue(inv.TryUsePotion(ItemCatalog.PotionQuickstepBrew, BaseTimeMs, out _));
            Assert.AreEqual(0.10f, inv.GetBuffBonus(BuffKind.Swiftness, BaseTimeMs + 10_000L), 0.001f);

            Assert.IsTrue(inv.PruneExpiredBuffs(BaseTimeMs + 46_000L));
            Assert.AreEqual(0f, inv.GetBuffBonus(BuffKind.Swiftness, BaseTimeMs + 46_000L), 0.001f);
        }

        // ------------------------------------------------------------------ Energy rules

        [Test]
        public void Food_RestoresSharedAmount_AndClampsAtMax()
        {
            Assert.AreEqual(EnergyRules.FoodRestoreAmount, EnergyRules.FoodRestore(ItemCategory.Food));
            Assert.Greater(EnergyRules.FoodRestoreAmount, 0);

            var e = new EnergyState();
            e.LoadFrom(10);
            e.Restore(EnergyRules.FoodRestore(ItemCategory.Food));
            Assert.AreEqual(10 + EnergyRules.FoodRestoreAmount, e.Current);

            var capped = new EnergyState();
            capped.LoadFrom(95);
            capped.Restore(EnergyRules.FoodRestore(ItemCategory.Food));
            Assert.AreEqual(EnergyRules.MaxEnergy, capped.Current);
        }

        [Test]
        public void HerbRestore_IsUnchanged_AndNonFoodGivesZero()
        {
            Assert.AreEqual(EnergyRules.CropRestore, EnergyRules.FoodRestore(ItemCategory.Herb));
            Assert.AreEqual(0, EnergyRules.FoodRestore(ItemCategory.Material));
            Assert.AreEqual(0, EnergyRules.FoodRestore(ItemCategory.Potion));
            Assert.AreEqual(0, EnergyRules.FoodRestore(ItemCategory.Seed));
        }

        [Test]
        public void FoodItemDefs_AreFoodAndSellable()
        {
            ItemDef stew = ItemCatalog.GetItem(ItemCatalog.FoodMossyStew);
            ItemDef cake = ItemCatalog.GetItem(ItemCatalog.FoodSunpetalCake);

            Assert.IsNotNull(stew);
            Assert.IsNotNull(cake);
            Assert.AreEqual(ItemCategory.Food, stew.Category);
            Assert.AreEqual(ItemCategory.Food, cake.Category);
            Assert.Greater(stew.SellPrice, 0);
            Assert.Greater(cake.SellPrice, 0);
        }

        // ------------------------------------------------------------------ Existing data pins

        [Test]
        public void ExistingHerbs_PricesUnchanged()
        {
            Assert.AreEqual(8, ItemCatalog.GetItem(ItemCatalog.HerbMoonmint).SellPrice);
            Assert.AreEqual(14, ItemCatalog.GetItem(ItemCatalog.HerbSunpetal).SellPrice);
            Assert.AreEqual(22, ItemCatalog.GetItem(ItemCatalog.HerbEmberroot).SellPrice);
        }

        [Test]
        public void ExistingPotions_StatsUnchanged()
        {
            ItemDef salve = ItemCatalog.GetItem(ItemCatalog.PotionMoonmintSalve);
            Assert.AreEqual(0, salve.BuyPrice);
            Assert.AreEqual(20, salve.SellPrice);
            Assert.AreEqual(BuffKind.Heal, salve.Buff);
            Assert.AreEqual(40f, salve.BuffMagnitude);

            ItemDef tea = ItemCatalog.GetItem(ItemCatalog.PotionSunpetalTea);
            Assert.AreEqual(32, tea.SellPrice);
            Assert.AreEqual(BuffKind.Swiftness, tea.Buff);
            Assert.AreEqual(0.20f, tea.BuffMagnitude);
            Assert.AreEqual(60f, tea.BuffDurationSeconds);

            ItemDef tonic = ItemCatalog.GetItem(ItemCatalog.PotionEmberTonic);
            Assert.AreEqual(48, tonic.SellPrice);
            Assert.AreEqual(BuffKind.EmberMight, tonic.Buff);
            Assert.AreEqual(0.25f, tonic.BuffMagnitude);
            Assert.AreEqual(90f, tonic.BuffDurationSeconds);
        }

        [Test]
        public void ExistingRecipes_OutputsPricesAndIngredientsUnchanged()
        {
            RecipeDef salve = ItemCatalog.GetRecipe(ItemCatalog.RecipeMoonmintSalve);
            Assert.AreEqual(ItemCatalog.PotionMoonmintSalve, salve.OutputItemId);
            Assert.AreEqual(2, IngredientCount(salve, ItemCatalog.HerbMoonmint));
            Assert.AreEqual(1, salve.Ingredients.Length);

            RecipeDef tea = ItemCatalog.GetRecipe(ItemCatalog.RecipeSunpetalTea);
            Assert.AreEqual(ItemCatalog.PotionSunpetalTea, tea.OutputItemId);
            Assert.AreEqual(25, tea.PipUnlockPrice);
            Assert.AreEqual(1, IngredientCount(tea, ItemCatalog.HerbMoonmint));
            Assert.AreEqual(2, IngredientCount(tea, ItemCatalog.HerbSunpetal));
            Assert.AreEqual(2, tea.Ingredients.Length);

            RecipeDef tonic = ItemCatalog.GetRecipe(ItemCatalog.RecipeEmberTonic);
            Assert.AreEqual(ItemCatalog.PotionEmberTonic, tonic.OutputItemId);
            Assert.AreEqual(40, tonic.PipUnlockPrice);
            Assert.AreEqual(1, IngredientCount(tonic, ItemCatalog.HerbSunpetal));
            Assert.AreEqual(2, IngredientCount(tonic, ItemCatalog.HerbEmberroot));
            Assert.AreEqual(2, tonic.Ingredients.Length);
        }

        [Test]
        public void CatalogIds_AreUnique()
        {
            var itemIds = new HashSet<string>();
            for (int i = 0; i < ItemCatalog.AllItems.Length; i++)
                Assert.IsTrue(itemIds.Add(ItemCatalog.AllItems[i].Id), "duplicate item id: " + ItemCatalog.AllItems[i].Id);

            var recipeIds = new HashSet<string>();
            for (int i = 0; i < ItemCatalog.AllRecipes.Length; i++)
                Assert.IsTrue(recipeIds.Add(ItemCatalog.AllRecipes[i].Id), "duplicate recipe id: " + ItemCatalog.AllRecipes[i].Id);
        }

        // ------------------------------------------------------------------ Helpers

        private static void AssertCraftConsumesIngredients(string recipeId, string outputItemId, string[] ingredientIds, int[] ingredientCounts)
        {
            var inv = new InventoryState(seedStarterKit: false);
            Assert.IsTrue(inv.UnlockRecipe(recipeId), "recipe should unlock: " + recipeId);
            for (int i = 0; i < ingredientIds.Length; i++)
                inv.AddItem(ingredientIds[i], ingredientCounts[i]);

            Assert.IsTrue(inv.CanCraft(recipeId), "should be craftable: " + recipeId);
            Assert.IsTrue(inv.TryCraft(recipeId, out ItemDef crafted), "craft should succeed: " + recipeId);
            Assert.AreEqual(outputItemId, crafted.Id);

            for (int i = 0; i < ingredientIds.Length; i++)
                Assert.AreEqual(0, inv.GetCount(ingredientIds[i]), "ingredient should be consumed: " + ingredientIds[i]);

            Assert.AreEqual(1, inv.GetCount(outputItemId));
        }

        private static void AssertCannotCraftWhenShort(string recipeId, string[] ingredientIds, int[] ingredientCounts)
        {
            var inv = new InventoryState(seedStarterKit: false);
            Assert.IsTrue(inv.UnlockRecipe(recipeId));
            for (int i = 0; i < ingredientIds.Length; i++)
                inv.AddItem(ingredientIds[i], ingredientCounts[i]);

            Assert.IsTrue(inv.TryConsumeItem(ingredientIds[0], 1), "could not remove one ingredient");
            Assert.IsFalse(inv.CanCraft(recipeId), "should not be craftable when short: " + recipeId);
            Assert.IsFalse(inv.TryCraft(recipeId, out _));
        }

        private static int IngredientCount(RecipeDef recipe, string itemId)
        {
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                if (recipe.Ingredients[i].ItemId == itemId) return recipe.Ingredients[i].Count;
            }
            return 0;
        }
    }
}
