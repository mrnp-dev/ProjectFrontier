using System;
using System.Collections.Generic;
using ProjectFrontier.Social;

namespace ProjectFrontier.Farm
{
    [Serializable]
    public sealed class ItemStackData
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public sealed class ActiveBuffData
    {
        public int buffKind;
        public string label;
        public float magnitude;
        public long expiresAtUnixMs;
    }

    [Serializable]
    public sealed class InventorySaveData
    {
        public int version = 1;
        public int gold;
        /// <summary>Bram's forge tiers (#22, inventory v2). Missing in v1 saves, which load as the starter gear (0).</summary>
        public int weaponTier;
        public int armorTier;
        public string selectedSeedId;
        /// <summary>Toolbar selection + 1 (#96). Optional: missing in older saves = 0 = nothing selected. No version bump.</summary>
        public int selectedToolSlot;
        /// <summary>Gear pieces (#219, docs/ITEM_MODEL.md section 4). Optional: missing/empty in older saves = rebuilt from weaponTier/armorTier. No version bump.</summary>
        public List<GearInstanceData> gear = new List<GearInstanceData>();
        /// <summary>Id of the equipped weapon/armor piece in <see cref="gear"/>. Optional: empty in older saves.</summary>
        public string equippedWeaponId;
        public string equippedArmorId;
        public List<ItemStackData> items = new List<ItemStackData>();
        public List<string> unlockedRecipes = new List<string>();
        public List<ActiveBuffData> activeBuffs = new List<ActiveBuffData>();
    }

    /// <summary>
    /// Pure-C# player inventory, gold wallet, unlocked crafting recipes, and active potion buffs.
    /// Raises <see cref="Changed"/> only on mutations so HUD widgets do zero per-frame work.
    /// </summary>
    public sealed class InventoryState
    {
        public const int StarterGold = 50;
        public const int StarterMoonmintSeeds = 3;
        public const int StarterSunpetalSeeds = 1;

        private readonly Dictionary<string, int> _items = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> _unlockedRecipes = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<ActiveBuffData> _activeBuffs = new List<ActiveBuffData>(4);

        public const int CurrentSaveVersion = 2;

        public int Gold { get; private set; }
        public int WeaponTier { get; private set; }
        public int ArmorTier { get; private set; }
        public string SelectedSeedId { get; private set; } = ItemCatalog.SeedMoonmint;
        public IReadOnlyList<ActiveBuffData> ActiveBuffs => _activeBuffs;

        public event Action Changed;
        public ToolbarState Toolbar { get; } = new ToolbarState();

        private readonly GearSaveRules.Result _gear = new GearSaveRules.Result();

        /// <summary>Gear pieces the player owns (#219). The forge tiers above stay the source for combat until later steps wire gear in.</summary>
        public IReadOnlyList<GearInstance> Gear => _gear.Gear;
        public string EquippedWeaponId => _gear.EquippedWeaponId;
        public string EquippedArmorId => _gear.EquippedArmorId;

        public GearInstance GetEquippedGear(GearSlot slot)
            => GearSaveRules.Find(_gear.Gear, slot == GearSlot.Weapon ? _gear.EquippedWeaponId : _gear.EquippedArmorId);

        public InventoryState(bool seedStarterKit = true)
        {
            Reset(seedStarterKit);
        }

        public void Reset(bool seedStarterKit = true)
        {
            _items.Clear();
            _unlockedRecipes.Clear();
            _activeBuffs.Clear();
            WeaponTier = 0;
            ArmorTier = 0;
            GearSaveRules.Normalize(null, null, null, 0, 0, _gear);

            for (int i = 0; i < ItemCatalog.AllRecipes.Length; i++)
            {
                if (ItemCatalog.AllRecipes[i].UnlockedByDefault)
                    _unlockedRecipes.Add(ItemCatalog.AllRecipes[i].Id);
            }

            if (seedStarterKit)
            {
                Gold = StarterGold;
                _items[ItemCatalog.SeedMoonmint] = StarterMoonmintSeeds;
                _items[ItemCatalog.SeedSunpetal] = StarterSunpetalSeeds;
                SelectedSeedId = ItemCatalog.SeedMoonmint;
            }
            else
            {
                Gold = 0;
                SelectedSeedId = ItemCatalog.SeedMoonmint;
            }

            Changed?.Invoke();
        }

        public int GetCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            return _items.TryGetValue(itemId, out int c) ? c : 0;
        }

        public void AddItem(string itemId, int amount)
        {
            if (amount <= 0 || ItemCatalog.GetItem(itemId) == null) return;
            _items[itemId] = GetCount(itemId) + amount;
            if (string.IsNullOrEmpty(SelectedSeedId) && ItemCatalog.GetCropForSeed(itemId) != null)
                SelectedSeedId = itemId;
            Changed?.Invoke();
        }

        public bool TryConsumeItem(string itemId, int amount)
        {
            if (amount <= 0 || string.IsNullOrEmpty(itemId)) return false;
            int cur = GetCount(itemId);
            if (cur < amount) return false;
            int next = cur - amount;
            if (next == 0) _items.Remove(itemId);
            else _items[itemId] = next;
            Changed?.Invoke();
            return true;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Gold += amount;
            Changed?.Invoke();
        }

        /// <summary>
        /// Repairs one owned gear piece through <see cref="RepairService"/> (#236), deducting the quoted gold once.
        /// Refusals change nothing. Pieces not owned by this inventory are refused as NoItem.
        /// </summary>
        public RepairRefusal RepairGear(GearInstance gear)
        {
            if (gear == null || !_gear.Gear.Contains(gear)) return RepairRefusal.NoItem;
            int gold = Gold;
            RepairRefusal result = RepairService.Repair(gear, ref gold);
            if (result != RepairRefusal.None) return result;
            Gold = gold;
            Changed?.Invoke();
            return result;
        }

        public bool TrySpendGold(int amount)
        {
            if (amount < 0) return false;
            if (amount == 0) return true;
            if (Gold < amount) return false;
            Gold -= amount;
            Changed?.Invoke();
            return true;
        }

        public bool SelectSeed(string seedItemId)
        {
            if (ItemCatalog.GetCropForSeed(seedItemId) == null) return false;
            if (SelectedSeedId == seedItemId) return true;
            SelectedSeedId = seedItemId;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Returns the currently selected seed if owned, otherwise the first owned seed in catalog order.</summary>
        public string ResolvePlantableSeed(string preferredSeedId = null)
        {
            string candidate = !string.IsNullOrEmpty(preferredSeedId) ? preferredSeedId : SelectedSeedId;
            if (!string.IsNullOrEmpty(candidate) && ItemCatalog.GetCropForSeed(candidate) != null && GetCount(candidate) > 0)
                return candidate;

            for (int i = 0; i < ItemCatalog.AllCrops.Length; i++)
            {
                string sid = ItemCatalog.AllCrops[i].SeedItemId;
                if (GetCount(sid) > 0) return sid;
            }
            return null;
        }

        public int GetGearTier(GearSlot slot) => slot == GearSlot.Weapon ? WeaponTier : ArmorTier;

        /// <summary>Can Bram forge the next tier of this slot right now? <paramref name="missing"/> says why not.</summary>
        public bool CanForge(GearSlot slot, RelationshipState bramStanding, out int goldCost, out string missing)
        {
            goldCost = 0;
            missing = null;
            GearTierDef next = ForgeCatalog.Next(slot, GetGearTier(slot));
            if (next == null) { missing = "MAXED"; return false; }
            goldCost = ForgeCatalog.GetBramPrice(next.GoldCost, bramStanding);
            for (int i = 0; i < next.Materials.Length; i++)
            {
                if (GetCount(next.Materials[i].ItemId) < next.Materials[i].Count) { missing = "NEED LOOT"; return false; }
            }
            if (Gold < goldCost) { missing = "NEED GOLD"; return false; }
            return true;
        }

        /// <summary>Forges the next tier: takes the gold and materials and raises the tier, all or nothing.</summary>
        public bool TryForge(GearSlot slot, RelationshipState bramStanding, out GearTierDef forged, out int goldCost)
        {
            forged = null;
            if (!CanForge(slot, bramStanding, out goldCost, out _)) return false;
            GearTierDef next = ForgeCatalog.Next(slot, GetGearTier(slot));
            for (int i = 0; i < next.Materials.Length; i++)
            {
                var m = next.Materials[i];
                int left = GetCount(m.ItemId) - m.Count;
                if (left <= 0) _items.Remove(m.ItemId);
                else _items[m.ItemId] = left;
            }
            Gold -= goldCost;
            if (slot == GearSlot.Weapon) WeaponTier = next.Tier;
            else ArmorTier = next.Tier;
            EquipForgedPiece(slot, next.Tier);
            forged = next;
            Changed?.Invoke();
            return true;
        }

        // The forged piece replaces the one it upgrades, so the saved gear never disagrees with weaponTier/armorTier.
        private void EquipForgedPiece(GearSlot slot, int forgeTier)
        {
            GearInstance old = GetEquippedGear(slot);
            if (old != null) _gear.Gear.Remove(old);
            GearInstance made = GearSaveRules.CreateForForgeTier(slot, forgeTier, _gear.Gear);
            _gear.Gear.Add(made);
            if (slot == GearSlot.Weapon) _gear.EquippedWeaponId = made.Id;
            else _gear.EquippedArmorId = made.Id;
        }

        public bool IsRecipeUnlocked(string recipeId) =>
            !string.IsNullOrEmpty(recipeId) && _unlockedRecipes.Contains(recipeId);

        public bool UnlockRecipe(string recipeId)
        {
            if (ItemCatalog.GetRecipe(recipeId) == null) return false;
            if (!_unlockedRecipes.Add(recipeId)) return false;
            Changed?.Invoke();
            return true;
        }

        public bool CanCraft(string recipeId)
        {
            RecipeDef recipe = ItemCatalog.GetRecipe(recipeId);
            if (recipe == null || !IsRecipeUnlocked(recipe.Id)) return false;
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                if (GetCount(recipe.Ingredients[i].ItemId) < recipe.Ingredients[i].Count) return false;
            }
            return true;
        }

        public bool TryCraft(string recipeId, out ItemDef craftedItem)
        {
            craftedItem = null;
            RecipeDef recipe = ItemCatalog.GetRecipe(recipeId);
            if (recipe == null || !CanCraft(recipe.Id)) return false;

            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                var ing = recipe.Ingredients[i];
                int next = GetCount(ing.ItemId) - ing.Count;
                if (next <= 0) _items.Remove(ing.ItemId);
                else _items[ing.ItemId] = next;
            }

            _items[recipe.OutputItemId] = GetCount(recipe.OutputItemId) + recipe.OutputCount;
            craftedItem = ItemCatalog.GetItem(recipe.OutputItemId);
            Changed?.Invoke();
            return true;
        }

        public bool TryBuySeed(string seedItemId, int quantity, RelationshipState pipStanding, out int totalCost)
        {
            totalCost = 0;
            if (quantity <= 0) return false;
            ItemDef item = ItemCatalog.GetItem(seedItemId);
            if (item == null || item.Category != ItemCategory.Seed || item.BuyPrice <= 0) return false;
            int unitPrice = ItemCatalog.GetPipPrice(item.BuyPrice, pipStanding);
            totalCost = unitPrice * quantity;
            if (Gold < totalCost) return false;

            Gold -= totalCost;
            _items[seedItemId] = GetCount(seedItemId) + quantity;
            if (GetCount(SelectedSeedId) <= 0) SelectedSeedId = seedItemId;
            Changed?.Invoke();
            return true;
        }

        public bool TryBuyRecipe(string recipeId, RelationshipState pipStanding, out int cost)
        {
            cost = 0;
            RecipeDef recipe = ItemCatalog.GetRecipe(recipeId);
            if (recipe == null || IsRecipeUnlocked(recipe.Id)) return false;
            cost = ItemCatalog.GetPipPrice(recipe.PipUnlockPrice, pipStanding);
            if (Gold < cost) return false;

            Gold -= cost;
            _unlockedRecipes.Add(recipe.Id);
            Changed?.Invoke();
            return true;
        }

        public bool TrySellItem(string itemId, int quantity, out int goldEarned)
        {
            goldEarned = 0;
            if (quantity <= 0) return false;
            ItemDef item = ItemCatalog.GetItem(itemId);
            if (item == null || item.SellPrice <= 0) return false;
            if (GetCount(itemId) < quantity) return false;

            int next = GetCount(itemId) - quantity;
            if (next <= 0) _items.Remove(itemId);
            else _items[itemId] = next;

            goldEarned = item.SellPrice * quantity;
            Gold += goldEarned;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Consumes a crafted potion and applies its heal or timed buff.
        /// </summary>
        public bool TryUsePotion(string potionItemId, long nowUnixMs, out ItemDef usedItem)
        {
            usedItem = null;
            ItemDef item = ItemCatalog.GetItem(potionItemId);
            if (item == null || item.Category != ItemCategory.Potion) return false;
            if (GetCount(potionItemId) <= 0) return false;

            int next = GetCount(potionItemId) - 1;
            if (next <= 0) _items.Remove(potionItemId);
            else _items[potionItemId] = next;

            if (item.Buff != BuffKind.None && item.BuffDurationSeconds > 0f)
            {
                long expires = nowUnixMs + (long)(item.BuffDurationSeconds * 1000.0);
                bool updated = false;
                for (int i = 0; i < _activeBuffs.Count; i++)
                {
                    if (_activeBuffs[i].buffKind == (int)item.Buff)
                    {
                        _activeBuffs[i].expiresAtUnixMs = Math.Max(_activeBuffs[i].expiresAtUnixMs, expires);
                        _activeBuffs[i].magnitude = Math.Max(_activeBuffs[i].magnitude, item.BuffMagnitude);
                        updated = true;
                        break;
                    }
                }
                if (!updated)
                {
                    _activeBuffs.Add(new ActiveBuffData
                    {
                        buffKind = (int)item.Buff,
                        label = item.DisplayName,
                        magnitude = item.BuffMagnitude,
                        expiresAtUnixMs = expires
                    });
                }
            }

            usedItem = item;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Removes expired buffs using timestamp comparison. Returns true if any expired.</summary>
        public bool PruneExpiredBuffs(long nowUnixMs)
        {
            bool removed = false;
            for (int i = _activeBuffs.Count - 1; i >= 0; i--)
            {
                if (_activeBuffs[i].expiresAtUnixMs <= nowUnixMs)
                {
                    _activeBuffs.RemoveAt(i);
                    removed = true;
                }
            }
            if (removed) Changed?.Invoke();
            return removed;
        }

        public float GetBuffBonus(BuffKind kind, long nowUnixMs)
        {
            float bonus = 0f;
            for (int i = 0; i < _activeBuffs.Count; i++)
            {
                if (_activeBuffs[i].buffKind == (int)kind && _activeBuffs[i].expiresAtUnixMs > nowUnixMs)
                    bonus += _activeBuffs[i].magnitude;
            }
            return bonus;
        }

        public InventorySaveData ToSaveData()
        {
            var data = new InventorySaveData
            {
                version = CurrentSaveVersion,
                gold = Gold,
                weaponTier = WeaponTier,
                armorTier = ArmorTier,
                selectedSeedId = SelectedSeedId,
                selectedToolSlot = Toolbar.ToSaved(),
                equippedWeaponId = _gear.EquippedWeaponId,
                equippedArmorId = _gear.EquippedArmorId
            };
            for (int i = 0; i < _gear.Gear.Count; i++)
            {
                GearInstance g = _gear.Gear[i];
                data.gear.Add(new GearInstanceData { id = g.Id, defId = g.DefId, tier = g.Tier, durability = g.Durability, rolledSeed = g.RolledSeed });
            }
            for (int i = 0; i < ItemCatalog.AllItems.Length; i++)
            {
                string id = ItemCatalog.AllItems[i].Id;
                int count = GetCount(id);
                if (count > 0) data.items.Add(new ItemStackData { itemId = id, count = count });
            }
            foreach (string r in _unlockedRecipes) data.unlockedRecipes.Add(r);
            data.unlockedRecipes.Sort(StringComparer.Ordinal);
            for (int i = 0; i < _activeBuffs.Count; i++)
            {
                var b = _activeBuffs[i];
                data.activeBuffs.Add(new ActiveBuffData
                {
                    buffKind = b.buffKind,
                    label = b.label,
                    magnitude = b.magnitude,
                    expiresAtUnixMs = b.expiresAtUnixMs
                });
            }
            return data;
        }

        public void LoadFrom(InventorySaveData data)
        {
            if (data == null)
            {
                Reset(seedStarterKit: true);
                return;
            }

            _items.Clear();
            _unlockedRecipes.Clear();
            _activeBuffs.Clear();

            for (int i = 0; i < ItemCatalog.AllRecipes.Length; i++)
            {
                if (ItemCatalog.AllRecipes[i].UnlockedByDefault)
                    _unlockedRecipes.Add(ItemCatalog.AllRecipes[i].Id);
            }

            Gold = Math.Max(0, data.gold);
            WeaponTier = Math.Max(0, Math.Min(ForgeCatalog.MaxTier(GearSlot.Weapon), data.weaponTier));
            ArmorTier = Math.Max(0, Math.Min(ForgeCatalog.MaxTier(GearSlot.Armor), data.armorTier));
            SelectedSeedId = ItemCatalog.GetCropForSeed(data.selectedSeedId) != null
                ? data.selectedSeedId
                : ItemCatalog.SeedMoonmint;
            Toolbar.LoadSaved(data.selectedToolSlot);
            GearSaveRules.Normalize(data.gear, data.equippedWeaponId, data.equippedArmorId, WeaponTier, ArmorTier, _gear);

            if (data.items != null)
            {
                for (int i = 0; i < data.items.Count; i++)
                {
                    var s = data.items[i];
                    if (s != null && s.count > 0 && ItemCatalog.GetItem(s.itemId) != null)
                        _items[s.itemId] = s.count;
                }
            }

            if (data.unlockedRecipes != null)
            {
                for (int i = 0; i < data.unlockedRecipes.Count; i++)
                {
                    string r = data.unlockedRecipes[i];
                    if (ItemCatalog.GetRecipe(r) != null) _unlockedRecipes.Add(r);
                }
            }

            if (data.activeBuffs != null)
            {
                for (int i = 0; i < data.activeBuffs.Count; i++)
                {
                    var b = data.activeBuffs[i];
                    if (b != null && b.buffKind > 0 && b.expiresAtUnixMs > 0)
                        _activeBuffs.Add(b);
                }
            }

            Changed?.Invoke();
        }
    }
}
