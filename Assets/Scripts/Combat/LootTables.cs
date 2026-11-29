using System;
using ProjectFrontier.Dungeon;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Combat
{
    public readonly struct LootEntry
    {
        public readonly string ItemId;
        public readonly int ChancePercent;
        public readonly int Min;
        public readonly int Max;

        public LootEntry(string itemId, int chancePercent, int min, int max)
        {
            ItemId = itemId;
            ChancePercent = Math.Max(0, Math.Min(100, chancePercent));
            Min = Math.Max(1, min);
            Max = Math.Max(Min, max);
        }
    }

    public readonly struct LootDrop
    {
        public readonly string ItemId;
        public readonly int Count;

        public LootDrop(string itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }

        public bool IsGold => ItemId == LootTables.GoldId;
    }

    /// <summary>Independent rolls: each entry drops with its own chance, so a kill can give several things or nothing.</summary>
    public sealed class LootTable
    {
        public string Id { get; }
        public LootEntry[] Entries { get; }

        public LootTable(string id, params LootEntry[] entries)
        {
            Id = id;
            Entries = entries ?? Array.Empty<LootEntry>();
        }

        /// <summary>Writes drops into <paramref name="buffer"/> (no allocation); returns how many.</summary>
        public int Roll(DungeonRng rng, LootDrop[] buffer)
        {
            int n = 0;
            for (int i = 0; i < Entries.Length && n < buffer.Length; i++)
            {
                LootEntry e = Entries[i];
                if (!rng.Chance(e.ChancePercent)) continue;
                buffer[n++] = new LootDrop(e.ItemId, rng.Range(e.Min, e.Max + 1));
            }
            return n;
        }
    }

    /// <summary>
    /// Frontier Ruins loot (#22): ore (Ruin Iron), monster parts (hide, shell, spore sac) and relics (Ruin Idol, the
    /// Warden Heartstone). Everything feeds Bram's forge or sells to him. Loot goes straight into the saved inventory on
    /// pickup, so leaving the ruins any way at all, knockout included, never loses it.
    /// </summary>
    public static class LootTables
    {
        public const string GoldId = "gold";

        public static readonly LootTable Mossling = new LootTable("mossling",
            new LootEntry(ItemCatalog.PartMossHide, 60, 1, 1),
            new LootEntry(ItemCatalog.OreRuinIron, 20, 1, 1),
            new LootEntry(GoldId, 30, 2, 4));

        public static readonly LootTable RubbleBeetle = new LootTable("rubble_beetle",
            new LootEntry(ItemCatalog.PartBeetleShell, 60, 1, 1),
            new LootEntry(ItemCatalog.OreRuinIron, 50, 1, 2),
            new LootEntry(GoldId, 30, 3, 5));

        public static readonly LootTable Sporecap = new LootTable("sporecap",
            new LootEntry(ItemCatalog.PartSporeSac, 60, 1, 1),
            new LootEntry(ItemCatalog.PartMossHide, 15, 1, 1),
            new LootEntry(GoldId, 30, 2, 4));

        public static readonly LootTable MossbackWarden = new LootTable("mossback_warden",
            new LootEntry(ItemCatalog.RelicWardenHeartstone, 100, 1, 1),
            new LootEntry(ItemCatalog.OreRuinIron, 100, 3, 4),
            new LootEntry(ItemCatalog.RelicRuinIdol, 50, 1, 1),
            new LootEntry(GoldId, 100, 25, 35));

        /// <summary>Ruins chests (one per <c>DungeonFloorLayout.LootSpawns</c> cell).</summary>
        public static readonly LootTable Chest = new LootTable("chest",
            new LootEntry(ItemCatalog.OreRuinIron, 100, 1, 2),
            new LootEntry(ItemCatalog.RelicRuinIdol, 20, 1, 1),
            new LootEntry(GoldId, 70, 8, 15));

        public static readonly LootTable[] All = { Mossling, RubbleBeetle, Sporecap, MossbackWarden, Chest };

        public static LootTable Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return null;
        }
    }
}
