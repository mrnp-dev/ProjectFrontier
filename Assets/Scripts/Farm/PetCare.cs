using System;
using ProjectFrontier.Social;

namespace ProjectFrontier.Farm
{
    /// <summary>What a pet is best at (#23). Guardians hit harder; foragers find more.</summary>
    public enum PetRole
    {
        Guardian = 0,
        Forager = 1
    }

    public sealed class PetSpeciesDef
    {
        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public PetRole Role { get; }
        /// <summary>Pip's base taming fee, before her standing discount.</summary>
        public int TameGold { get; }
        /// <summary>Farm crops Pip asks for to coax the beast home.</summary>
        public RecipeIngredient[] TameItems { get; }
        /// <summary>Herb the pet loves: feeding it gives extra bond.</summary>
        public string FavoriteHerbId { get; }
        public int BaseHp { get; }
        public int BaseDamage { get; }
        public float MoveSpeed { get; }
        public float ForageRadius { get; }

        public PetSpeciesDef(string id, string displayName, string description, PetRole role, int tameGold, string favoriteHerbId,
            int baseHp, int baseDamage, float moveSpeed, float forageRadius, params RecipeIngredient[] tameItems)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            Role = role;
            TameGold = Math.Max(0, tameGold);
            FavoriteHerbId = favoriteHerbId;
            BaseHp = Math.Max(1, baseHp);
            BaseDamage = Math.Max(1, baseDamage);
            MoveSpeed = moveSpeed;
            ForageRadius = forageRadius;
            TameItems = tameItems ?? Array.Empty<RecipeIngredient>();
        }
    }

    /// <summary>A pet upgrade bought at the pen with gold and ruins loot. Tier N also needs bond level N.</summary>
    public sealed class PetUpgradeDef
    {
        public int Tier { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int GoldCost { get; }
        public int DamageBonus { get; }
        public int HpBonus { get; }
        /// <summary>Extra overworld finds per day.</summary>
        public int ForageBonus { get; }
        public RecipeIngredient[] Materials { get; }

        public PetUpgradeDef(int tier, string displayName, string description, int goldCost, int damageBonus, int hpBonus, int forageBonus,
            params RecipeIngredient[] materials)
        {
            Tier = tier;
            DisplayName = displayName;
            Description = description;
            GoldCost = Math.Max(0, goldCost);
            DamageBonus = damageBonus;
            HpBonus = hpBonus;
            ForageBonus = forageBonus;
            Materials = materials ?? Array.Empty<RecipeIngredient>();
        }
    }

    /// <summary>Tameable beasts (via Pip), their food values and pen upgrades (#23). Numbers live in C#, not in data files.</summary>
    public static class PetCatalog
    {
        public const string Fernfox = "pet_fernfox";
        public const string Thistlehog = "pet_thistlehog";

        public static readonly PetSpeciesDef[] AllSpecies =
        {
            new PetSpeciesDef(Fernfox, "Fernfox", "A quick, brave little fox. Guards you in the ruins.", PetRole.Guardian,
                tameGold: 60, favoriteHerbId: ItemCatalog.HerbSunpetal, baseHp: 50, baseDamage: 6, moveSpeed: 4.2f, forageRadius: 4f,
                new RecipeIngredient(ItemCatalog.HerbMoonmint, 3)),
            new PetSpeciesDef(Thistlehog, "Thistlehog", "A round, snuffling hog with a nose for buried treasure.", PetRole.Forager,
                tameGold: 45, favoriteHerbId: ItemCatalog.HerbEmberroot, baseHp: 70, baseDamage: 4, moveSpeed: 3.6f, forageRadius: 6f,
                new RecipeIngredient(ItemCatalog.HerbSunpetal, 2))
        };

        public static readonly PetUpgradeDef[] Upgrades =
        {
            new PetUpgradeDef(0, "Bare Neck", "No gear yet.", 0, 0, 0, 0),
            new PetUpgradeDef(1, "Woven Collar", "A snug collar of mossy hide.", 40, damageBonus: 2, hpBonus: 10, forageBonus: 1,
                new RecipeIngredient(ItemCatalog.PartMossHide, 2)),
            new PetUpgradeDef(2, "Iron-Studded Collar", "Bram's ruin iron, set in soft leather.", 90, damageBonus: 4, hpBonus: 20, forageBonus: 1,
                new RecipeIngredient(ItemCatalog.OreRuinIron, 4),
                new RecipeIngredient(ItemCatalog.PartBeetleShell, 2)),
            new PetUpgradeDef(3, "Heartstone Charm", "A warm teal charm. Your companion glows a little.", 160, damageBonus: 7, hpBonus: 35, forageBonus: 2,
                new RecipeIngredient(ItemCatalog.RelicWardenHeartstone, 1),
                new RecipeIngredient(ItemCatalog.RelicRuinIdol, 1))
        };

        public static int MaxUpgradeTier => Upgrades.Length - 1;

        public static PetSpeciesDef GetSpecies(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < AllSpecies.Length; i++)
                if (AllSpecies[i].Id == id) return AllSpecies[i];
            return null;
        }

        public static PetUpgradeDef GetUpgrade(int tier) => Upgrades[Math.Max(0, Math.Min(MaxUpgradeTier, tier))];

        public static PetUpgradeDef NextUpgrade(int tier) => tier >= MaxUpgradeTier ? null : Upgrades[Math.Max(0, tier) + 1];

        /// <summary>Pip only hands a beast to someone she isn't at odds with.</summary>
        public static bool PipWillTame(RelationshipState pipStanding) => pipStanding != RelationshipState.Enemy;

        /// <summary>How full a herb makes a pet (0 = not pet food).</summary>
        public static int FoodValue(string itemId) => itemId switch
        {
            ItemCatalog.HerbMoonmint => 30,
            ItemCatalog.HerbSunpetal => 40,
            ItemCatalog.HerbEmberroot => 60,
            _ => 0
        };
    }

    [Serializable]
    public sealed class PetSaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        /// <summary>Empty = no pet yet.</summary>
        public string speciesId = string.Empty;
        public int fullness;
        public int bond;
        public int upgradeTier;
        public bool following = true;
        /// <summary>Last in-game day hunger was applied for.</summary>
        public int lastCareDay;
        /// <summary>Last day a feeding earned bond (bond from food counts once a day).</summary>
        public int lastBondFeedDay = -1;
        /// <summary>Last day an adventure together earned bond.</summary>
        public int lastAdventureDay = -1;
        /// <summary>Overworld finds already dug up on <see cref="forageDay"/>.</summary>
        public int forageDay = -1;
        public int foragesToday;
    }

    /// <summary>
    /// The player's companion (#23): taming via Pip, feeding with farm herbs, daily hunger, bond and upgrades.
    /// Cozy rules: a pet never dies or leaves, and bond never goes down. A hungry pet just naps in its pen until fed.
    /// Pure logic; the scene side is FrontierPetManager.
    /// </summary>
    public sealed class PetState
    {
        public const int MaxFullness = 100;
        public const int MaxBond = 100;
        public const int TamedFullness = 70;
        public const int DailyHunger = 35;
        /// <summary>Below this the pet stays in its pen.</summary>
        public const int HungryBelow = 25;
        public const int FeedBond = 6;
        public const int FavoriteBondBonus = 4;
        public const int AdventureBond = 3;
        public const int Level2Bond = 40;
        public const int Level3Bond = 80;
        public const int BaseDailyFinds = 2;

        public PetSpeciesDef Species { get; private set; }
        public bool HasPet => Species != null;
        public int Fullness { get; private set; }
        public int Bond { get; private set; }
        public int UpgradeTier { get; private set; }
        public bool Following { get; private set; } = true;
        public int LastCareDay { get; private set; }

        private int _lastBondFeedDay = -1;
        private int _lastAdventureDay = -1;
        private int _forageDay = -1;
        private int _foragesToday;

        public event Action Changed;

        public bool IsHungry => HasPet && Fullness < HungryBelow;
        /// <summary>Bond level 1-3; gates upgrades and adds a little power.</summary>
        public int Level => Bond >= Level3Bond ? 3 : Bond >= Level2Bond ? 2 : 1;
        /// <summary>Out with the player (village, homestead, ruins): tamed, set to follow, and not hungry.</summary>
        public bool IsOutWithPlayer => HasPet && Following && !IsHungry;

        public int MaxHp => HasPet ? Species.BaseHp + PetCatalog.GetUpgrade(UpgradeTier).HpBonus + (Level - 1) * 10 : 0;
        public int Damage => HasPet ? Species.BaseDamage + PetCatalog.GetUpgrade(UpgradeTier).DamageBonus + (Level - 1) * 2 : 0;

        public int DailyFinds => HasPet
            ? BaseDailyFinds + PetCatalog.GetUpgrade(UpgradeTier).ForageBonus + (Species.Role == PetRole.Forager ? 1 : 0)
            : 0;

        // ------------------------------------------------------------------ taming

        public bool CanTame(string speciesId, InventoryState inv, RelationshipState pipStanding, out int goldCost, out string missing)
        {
            goldCost = 0;
            missing = null;
            if (HasPet) { missing = "ALREADY HAVE A PET"; return false; }
            PetSpeciesDef def = PetCatalog.GetSpecies(speciesId);
            if (def == null || inv == null) { missing = "UNKNOWN"; return false; }
            if (!PetCatalog.PipWillTame(pipStanding)) { missing = "PIP WON'T HELP"; return false; }
            goldCost = ItemCatalog.GetPipPrice(def.TameGold, pipStanding);
            for (int i = 0; i < def.TameItems.Length; i++)
                if (inv.GetCount(def.TameItems[i].ItemId) < def.TameItems[i].Count) { missing = "NEED CROPS"; return false; }
            if (inv.Gold < goldCost) { missing = "NEED GOLD"; return false; }
            return true;
        }

        /// <summary>All or nothing: takes the fee and crops, and the beast comes home with you.</summary>
        public bool TryTame(string speciesId, InventoryState inv, RelationshipState pipStanding, int day, out int goldCost)
        {
            if (!CanTame(speciesId, inv, pipStanding, out goldCost, out _)) return false;
            PetSpeciesDef def = PetCatalog.GetSpecies(speciesId);
            for (int i = 0; i < def.TameItems.Length; i++) inv.TryConsumeItem(def.TameItems[i].ItemId, def.TameItems[i].Count);
            inv.TrySpendGold(goldCost);
            Species = def;
            Fullness = TamedFullness;
            Bond = 0;
            UpgradeTier = 0;
            Following = true;
            LastCareDay = day;
            _lastBondFeedDay = _lastAdventureDay = _forageDay = -1;
            _foragesToday = 0;
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ care

        public bool CanFeed(string itemId, InventoryState inv) =>
            HasPet && inv != null && PetCatalog.FoodValue(itemId) > 0 && inv.GetCount(itemId) > 0 && Fullness < MaxFullness;

        /// <summary>Feeds one herb. Bond from food counts once per day (more for the favourite herb).</summary>
        public bool TryFeed(string itemId, InventoryState inv, int day, out int bondGained)
        {
            bondGained = 0;
            if (!CanFeed(itemId, inv)) return false;
            if (!inv.TryConsumeItem(itemId, 1)) return false;
            Fullness = Math.Min(MaxFullness, Fullness + PetCatalog.FoodValue(itemId));
            if (_lastBondFeedDay != day)
            {
                _lastBondFeedDay = day;
                bondGained = FeedBond + (itemId == Species.FavoriteHerbId ? FavoriteBondBonus : 0);
                Bond = Math.Min(MaxBond, Bond + bondGained);
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Applies hunger for in-game days passed since the last check (offline catch-up included). Bond is untouched.</summary>
        public int CatchUpDays(int currentDay)
        {
            if (!HasPet) { if (currentDay > LastCareDay) LastCareDay = currentDay; return 0; }
            // A day count behind the saved one (e.g. the day clock hasn't synced yet) is ignored, never "un-hungers".
            int days = currentDay - LastCareDay;
            if (days <= 0) return 0;
            Fullness = Math.Max(0, Fullness - DailyHunger * Math.Min(days, 10));
            LastCareDay = currentDay;
            Changed?.Invoke();
            return days;
        }

        /// <summary>A dungeon run together: a little bond, once per day.</summary>
        public bool RecordAdventure(int day)
        {
            if (!HasPet || _lastAdventureDay == day) return false;
            _lastAdventureDay = day;
            Bond = Math.Min(MaxBond, Bond + AdventureBond);
            Changed?.Invoke();
            return true;
        }

        public void SetFollowing(bool following)
        {
            if (!HasPet || Following == following) return;
            Following = following;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ upgrades

        public bool CanUpgrade(InventoryState inv, out int goldCost, out string missing)
        {
            goldCost = 0;
            missing = null;
            if (!HasPet || inv == null) { missing = "NO PET"; return false; }
            PetUpgradeDef next = PetCatalog.NextUpgrade(UpgradeTier);
            if (next == null) { missing = "MAXED"; return false; }
            if (Level < next.Tier) { missing = "NEED BOND LV" + next.Tier; return false; }
            goldCost = next.GoldCost;
            for (int i = 0; i < next.Materials.Length; i++)
                if (inv.GetCount(next.Materials[i].ItemId) < next.Materials[i].Count) { missing = "NEED LOOT"; return false; }
            if (inv.Gold < goldCost) { missing = "NEED GOLD"; return false; }
            return true;
        }

        public bool TryUpgrade(InventoryState inv, out PetUpgradeDef upgraded)
        {
            upgraded = null;
            if (!CanUpgrade(inv, out int cost, out _)) return false;
            PetUpgradeDef next = PetCatalog.NextUpgrade(UpgradeTier);
            for (int i = 0; i < next.Materials.Length; i++) inv.TryConsumeItem(next.Materials[i].ItemId, next.Materials[i].Count);
            inv.TrySpendGold(cost);
            UpgradeTier = next.Tier;
            upgraded = next;
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ foraging

        public int FindsLeftToday(int day) => !HasPet ? 0 : Math.Max(0, DailyFinds - (_forageDay == day ? _foragesToday : 0));

        /// <summary>Uses up one of today's finds. False when the pet has dug up all it can today.</summary>
        public bool TryUseFind(int day)
        {
            if (FindsLeftToday(day) <= 0) return false;
            if (_forageDay != day) { _forageDay = day; _foragesToday = 0; }
            _foragesToday++;
            Changed?.Invoke();
            return true;
        }

        // ------------------------------------------------------------------ save

        public PetSaveData ToSaveData() => new PetSaveData
        {
            version = PetSaveData.CurrentVersion,
            speciesId = HasPet ? Species.Id : string.Empty,
            fullness = Fullness,
            bond = Bond,
            upgradeTier = UpgradeTier,
            following = Following,
            lastCareDay = LastCareDay,
            lastBondFeedDay = _lastBondFeedDay,
            lastAdventureDay = _lastAdventureDay,
            forageDay = _forageDay,
            foragesToday = _foragesToday
        };

        /// <summary>Loads a save; null or an unknown species (older saves have none) means no pet yet.</summary>
        public void LoadFrom(PetSaveData data)
        {
            Species = data != null ? PetCatalog.GetSpecies(data.speciesId) : null;
            if (Species == null)
            {
                Fullness = Bond = UpgradeTier = 0;
                Following = true;
                LastCareDay = data != null ? data.lastCareDay : 0;
                _lastBondFeedDay = _lastAdventureDay = _forageDay = -1;
                _foragesToday = 0;
                Changed?.Invoke();
                return;
            }
            Fullness = Clamp(data.fullness, 0, MaxFullness);
            Bond = Clamp(data.bond, 0, MaxBond);
            UpgradeTier = Clamp(data.upgradeTier, 0, PetCatalog.MaxUpgradeTier);
            Following = data.following;
            LastCareDay = data.lastCareDay;
            _lastBondFeedDay = data.lastBondFeedDay;
            _lastAdventureDay = data.lastAdventureDay;
            _forageDay = data.forageDay;
            _foragesToday = Math.Max(0, data.foragesToday);
            Changed?.Invoke();
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }

    /// <summary>One thing a pet digs up.</summary>
    public readonly struct PetFind
    {
        public readonly string ItemId;
        public readonly int Count;

        public PetFind(string itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }
    }

    /// <summary>Overworld gathering assist (#23): which dig spots are out today and what each one gives. Seeded, so the same day always rolls the same.</summary>
    public static class PetForage
    {
        /// <summary>Weighted finds. Foragers can also turn up a little ruin iron.</summary>
        public static PetFind Roll(PetRole role, int day, int spotIndex)
        {
            uint h = Hash((uint)day * 7919u + (uint)spotIndex * 104729u + 0x23u);
            int roll = (int)(h % 100u);
            if (role == PetRole.Forager && roll >= 92) return new PetFind(ItemCatalog.OreRuinIron, 1);
            if (roll < 38) return new PetFind(ItemCatalog.SeedMoonmint, 1 + (int)((h >> 8) % 2u));
            if (roll < 60) return new PetFind(ItemCatalog.SeedSunpetal, 1);
            if (roll < 72) return new PetFind(ItemCatalog.SeedEmberroot, 1);
            if (roll < 88) return new PetFind(ItemCatalog.HerbMoonmint, 1);
            return new PetFind(ItemCatalog.HerbSunpetal, 1);
        }

        /// <summary>
        /// Picks which of <paramref name="candidateCount"/> dig spots are out on <paramref name="day"/>. Writes up to
        /// <paramref name="count"/> distinct indices into <paramref name="results"/> and returns how many. No allocations.
        /// </summary>
        public static int PickSpots(int day, int candidateCount, int count, int[] results)
        {
            if (results == null || candidateCount <= 0) return 0;
            count = Math.Min(Math.Min(count, candidateCount), results.Length);
            int n = 0;
            uint h = Hash((uint)day * 2654435761u + 0x5EEDu);
            int start = (int)(h % (uint)candidateCount);
            // Step coprime with candidateCount walks every slot once: distinct picks without a shuffle buffer.
            int step = 1 + (int)((h >> 12) % (uint)Math.Max(1, candidateCount - 1));
            while (Gcd(step, candidateCount) != 1) step++;
            for (int i = 0; i < count; i++) results[n++] = (start + i * step) % candidateCount;
            return n;
        }

        private static int Gcd(int a, int b)
        {
            while (b != 0) { int t = a % b; a = b; b = t; }
            return a;
        }

        private static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352du;
            x ^= x >> 15; x *= 0x846ca68bu;
            x ^= x >> 16;
            return x;
        }
    }
}
