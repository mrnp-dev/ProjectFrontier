using System;
using ProjectFrontier.Social;

namespace ProjectFrontier.Farm
{
    public enum GearSlot
    {
        Weapon = 0,
        Armor = 1
    }

    /// <summary>One gear level Bram can forge. Tier 0 is the starter gear (free, owned from the start).</summary>
    public sealed class GearTierDef
    {
        public GearSlot Slot { get; }
        public int Tier { get; }
        public string DisplayName { get; }
        public string Description { get; }
        /// <summary>Weapon: damage per swing. Armor: flat damage taken off each hit.</summary>
        public int Power { get; }
        /// <summary>Armor only: extra max HP.</summary>
        public int BonusHp { get; }
        public int GoldCost { get; }
        public RecipeIngredient[] Materials { get; }

        public GearTierDef(GearSlot slot, int tier, string displayName, string description, int power, int bonusHp, int goldCost,
            params RecipeIngredient[] materials)
        {
            Slot = slot;
            Tier = tier;
            DisplayName = displayName;
            Description = description;
            Power = power;
            BonusHp = Math.Max(0, bonusHp);
            GoldCost = Math.Max(0, goldCost);
            Materials = materials ?? Array.Empty<RecipeIngredient>();
        }
    }

    /// <summary>
    /// Bram's forge upgrades (#22): each tier consumes gold plus Frontier Ruins loot (ore, monster parts, relics). Pure C#
    /// data so the C# rules stay authoritative over gold and gear (GDD §5). Bram's gold price follows the same standing
    /// rule as Pip's shop (Friend -20%, Lover -25%, Enemy +25%); materials never change with standing.
    /// </summary>
    public static class ForgeCatalog
    {
        public static readonly GearTierDef[] Weapons =
        {
            new GearTierDef(GearSlot.Weapon, 0, "Rusty Blade", "Your old travelling sword.", power: 10, bonusHp: 0, goldCost: 0),
            new GearTierDef(GearSlot.Weapon, 1, "Ruin-Iron Blade", "Bram's honest steel from ruin ore.", power: 14, bonusHp: 0, goldCost: 40,
                new RecipeIngredient(ItemCatalog.OreRuinIron, 3)),
            new GearTierDef(GearSlot.Weapon, 2, "Mossbane Blade", "Hide-wrapped grip, a keen moss-green edge.", power: 19, bonusHp: 0, goldCost: 90,
                new RecipeIngredient(ItemCatalog.OreRuinIron, 5),
                new RecipeIngredient(ItemCatalog.PartMossHide, 3),
                new RecipeIngredient(ItemCatalog.PartSporeSac, 2)),
            new GearTierDef(GearSlot.Weapon, 3, "Warden's Edge", "Bram's masterpiece, a heartstone set in the hilt.", power: 26, bonusHp: 0, goldCost: 160,
                new RecipeIngredient(ItemCatalog.OreRuinIron, 6),
                new RecipeIngredient(ItemCatalog.RelicRuinIdol, 1),
                new RecipeIngredient(ItemCatalog.RelicWardenHeartstone, 1))
        };

        public static readonly GearTierDef[] Armors =
        {
            new GearTierDef(GearSlot.Armor, 0, "Padded Vest", "Thick wool. Better than nothing.", power: 0, bonusHp: 0, goldCost: 0),
            new GearTierDef(GearSlot.Armor, 1, "Shellback Jerkin", "Leather with beetle-shell plates.", power: 2, bonusHp: 20, goldCost: 50,
                new RecipeIngredient(ItemCatalog.OreRuinIron, 2),
                new RecipeIngredient(ItemCatalog.PartBeetleShell, 3)),
            new GearTierDef(GearSlot.Armor, 2, "Ruinforged Mail", "Ruin-iron rings over mossy hide.", power: 4, bonusHp: 40, goldCost: 120,
                new RecipeIngredient(ItemCatalog.OreRuinIron, 5),
                new RecipeIngredient(ItemCatalog.PartBeetleShell, 3),
                new RecipeIngredient(ItemCatalog.PartMossHide, 2))
        };

        public static GearTierDef[] Tiers(GearSlot slot) => slot == GearSlot.Weapon ? Weapons : Armors;
        public static int MaxTier(GearSlot slot) => Tiers(slot).Length - 1;

        public static GearTierDef Get(GearSlot slot, int tier)
        {
            GearTierDef[] t = Tiers(slot);
            if (tier < 0) tier = 0;
            if (tier >= t.Length) tier = t.Length - 1;
            return t[tier];
        }

        /// <summary>The next tier to forge, or null at the top.</summary>
        public static GearTierDef Next(GearSlot slot, int currentTier) =>
            currentTier + 1 <= MaxTier(slot) ? Get(slot, currentTier + 1) : null;

        public static int GetBramPrice(int baseGold, RelationshipState bramStanding) => ItemCatalog.GetPipPrice(baseGold, bramStanding);

        /// <summary>What Bram pays for one piece of ruins loot (its sell price), or 0 if he doesn't buy it.</summary>
        public static int GetBramBuyPrice(string itemId)
        {
            ItemDef def = ItemCatalog.GetItem(itemId);
            return def != null && def.Category == ItemCategory.Material ? def.SellPrice : 0;
        }
    }
}
