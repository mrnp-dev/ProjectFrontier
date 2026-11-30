using System;
using ProjectFrontier.Dungeon;
using ProjectFrontier.Farm;

namespace ProjectFrontier.Combat
{
    /// <summary>Layer bits for <see cref="ProjectFrontier.World.SpatialHashGrid"/> entries.</summary>
    public static class CombatLayers
    {
        public const int Player = 1 << 0;
        public const int Enemy = 1 << 1;
        public const int Ally = 1 << 2;
        public const int Loot = 1 << 3;
        public const int Chest = 1 << 4;
        /// <summary>Things enemies attack.</summary>
        public const int Friendly = Player | Ally;
    }

    public enum EnemyKind
    {
        Mossling = 0,
        RubbleBeetle = 1,
        Sporecap = 2,
        MossbackWarden = 3
    }

    public enum EnemyAttackStyle
    {
        /// <summary>Short wind-up, then a lunge bite in front of it.</summary>
        Melee = 0,
        /// <summary>Long telegraphed wind-up, then a fast straight charge.</summary>
        Charge = 1,
        /// <summary>Keeps its distance and lobs a slow spore.</summary>
        Ranged = 2,
        /// <summary>The floor-3 mini-boss (see <see cref="WardenPattern"/>).</summary>
        Boss = 3
    }

    /// <summary>Gameplay numbers for one enemy type. Data only; behaviour is in <see cref="EnemyBrain"/>.</summary>
    public sealed class EnemyDef
    {
        public EnemyKind Kind { get; }
        public string Id { get; }
        public string DisplayName { get; }
        public EnemyAttackStyle Style { get; }
        public int MaxHp { get; }
        public int Damage { get; }
        public float MoveSpeed { get; }
        public float AggroRange { get; }
        public float AttackRange { get; }
        /// <summary>Ranged enemies try to stay about this far away.</summary>
        public float PreferredRange { get; }
        public float WindupSeconds { get; }
        public float ActiveSeconds { get; }
        public float RecoverSeconds { get; }
        public float CooldownSeconds { get; }
        public float Radius { get; }
        /// <summary>0 = knocked back fully, 1 = immovable.</summary>
        public float KnockbackResist { get; }
        public string LootTableId { get; }

        public EnemyDef(EnemyKind kind, string id, string displayName, EnemyAttackStyle style, int maxHp, int damage, float moveSpeed,
            float aggroRange, float attackRange, float preferredRange, float windup, float active, float recover, float cooldown,
            float radius, float knockbackResist, string lootTableId)
        {
            Kind = kind; Id = id; DisplayName = displayName; Style = style;
            MaxHp = Math.Max(1, maxHp); Damage = Math.Max(0, damage); MoveSpeed = moveSpeed;
            AggroRange = aggroRange; AttackRange = attackRange; PreferredRange = preferredRange;
            WindupSeconds = windup; ActiveSeconds = active; RecoverSeconds = recover; CooldownSeconds = cooldown;
            Radius = radius; KnockbackResist = knockbackResist; LootTableId = lootTableId;
        }
    }

    /// <summary>
    /// Frontier Ruins enemy roster (#22). Cozy tuning: enemies telegraph every attack (wind-up), hits are small next to
    /// the player's 100 HP, and nothing chases far from where it spawned.
    /// </summary>
    public static class EnemyRoster
    {
        public static readonly EnemyDef Mossling = new EnemyDef(EnemyKind.Mossling, "mossling", "Mossling", EnemyAttackStyle.Melee,
            maxHp: 30, damage: 8, moveSpeed: 2.1f, aggroRange: 6f, attackRange: 1.0f, preferredRange: 0f,
            windup: 0.45f, active: 0.18f, recover: 0.45f, cooldown: 1.1f, radius: 0.42f, knockbackResist: 0f, lootTableId: "mossling");

        public static readonly EnemyDef RubbleBeetle = new EnemyDef(EnemyKind.RubbleBeetle, "rubble_beetle", "Rubble Beetle", EnemyAttackStyle.Charge,
            maxHp: 46, damage: 12, moveSpeed: 1.7f, aggroRange: 7f, attackRange: 4.2f, preferredRange: 0f,
            windup: 0.75f, active: 0.45f, recover: 0.8f, cooldown: 2.2f, radius: 0.5f, knockbackResist: 0.5f, lootTableId: "rubble_beetle");

        public static readonly EnemyDef Sporecap = new EnemyDef(EnemyKind.Sporecap, "sporecap", "Sporecap", EnemyAttackStyle.Ranged,
            maxHp: 24, damage: 9, moveSpeed: 1.5f, aggroRange: 7.5f, attackRange: 6.5f, preferredRange: 4.5f,
            windup: 0.6f, active: 0.1f, recover: 0.5f, cooldown: 2.0f, radius: 0.42f, knockbackResist: 0.2f, lootTableId: "sporecap");

        public static readonly EnemyDef MossbackWarden = new EnemyDef(EnemyKind.MossbackWarden, "mossback_warden", "Mossback Warden", EnemyAttackStyle.Boss,
            maxHp: 260, damage: 16, moveSpeed: 1.25f, aggroRange: 30f, attackRange: 2.4f, preferredRange: 0f,
            windup: 0.9f, active: 0.2f, recover: 0.9f, cooldown: 1.4f, radius: 1.0f, knockbackResist: 0.92f, lootTableId: "mossback_warden");

        public static readonly EnemyDef[] All = { Mossling, RubbleBeetle, Sporecap, MossbackWarden };

        public static EnemyDef Get(EnemyKind kind) => All[(int)kind];

        /// <summary>Weighted pick of a regular enemy for a floor: deeper floors mix in more chargers and spitters.</summary>
        public static EnemyDef PickForFloor(int floor, DungeonRng rng)
        {
            int roll = rng.Range(0, 100);
            switch (floor)
            {
                case 1: return roll < 70 ? Mossling : RubbleBeetle;
                case 2: return roll < 40 ? Mossling : roll < 75 ? RubbleBeetle : Sporecap;
                default: return roll < 30 ? Mossling : roll < 65 ? RubbleBeetle : Sporecap;
            }
        }
    }

    /// <summary>
    /// Deeper floors are tougher (#70): enemy HP and damage are multiplied by a fixed, named factor per floor. Regular
    /// enemies scale with <see cref="ForFloor"/>; the floor-3 mini-boss always uses <see cref="BossMultiplier"/>.
    /// </summary>
    public static class FloorScaling
    {
        public const float FloorOneMultiplier = 1.5f;
        public const float FloorTwoMultiplier = 1.75f;
        public const float FloorThreeMultiplier = 2f;
        public const float BossMultiplier = 2f;

        public static float ForFloor(int floor)
        {
            if (floor <= 1) return FloorOneMultiplier;
            if (floor == 2) return FloorTwoMultiplier;
            return FloorThreeMultiplier;
        }

        /// <summary>Scales a base stat, rounding halves away from zero and never dropping below 1.</summary>
        public static int Scale(int baseValue, float multiplier)
        {
            return Math.Max(1, (int)Math.Round(baseValue * multiplier, MidpointRounding.AwayFromZero));
        }
    }

    /// <summary>
    /// Player numbers and the gear/potion maths. Damage = weapon power × might buff × combo bonus; each hit taken is
    /// reduced by armour, never below 1.
    /// </summary>
    public static class CombatMath
    {
        public const int BaseMaxHp = 100;
        public const float AttackRange = 1.45f;
        public const float AttackHalfArcDegrees = 60f;
        /// <summary>The third swing in a quick chain hits harder.</summary>
        public const float ComboFinisherMultiplier = 1.5f;
        /// <summary>Auto-aim turns the swing toward an enemy this close (touch-friendly).</summary>
        public const float AimAssistRange = 2.4f;

        public static int PlayerMaxHp(int armorTier) => BaseMaxHp + ForgeCatalog.Get(GearSlot.Armor, armorTier).BonusHp;

        public static int PlayerDamage(int weaponTier, float mightMultiplier, int comboStep)
        {
            float d = ForgeCatalog.Get(GearSlot.Weapon, weaponTier).Power * Math.Max(1f, mightMultiplier);
            if (comboStep >= 2) d *= ComboFinisherMultiplier;
            return Math.Max(1, (int)Math.Round(d));
        }

        public static int DamageTaken(int rawDamage, int armorTier)
        {
            if (rawDamage <= 0) return 0;
            return Math.Max(1, rawDamage - ForgeCatalog.Get(GearSlot.Armor, armorTier).Power);
        }

        /// <summary>
        /// Is a circle (target, radius) inside the swing: within range of the origin and within the half-arc of the
        /// facing direction? Targets overlapping the player always count.
        /// </summary>
        public static bool InSwing(float ox, float oy, float fx, float fy, float tx, float ty, float targetRadius,
            float range = AttackRange, float halfArcDegrees = AttackHalfArcDegrees)
        {
            float dx = tx - ox, dy = ty - oy;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist > range + targetRadius) return false;
            if (dist <= targetRadius + 0.2f) return true;
            float fl = (float)Math.Sqrt(fx * fx + fy * fy);
            if (fl < 1e-5f) return true;
            float cos = (dx * fx + dy * fy) / (dist * fl);
            // widen the arc by the angle the target's radius covers
            double half = halfArcDegrees * Math.PI / 180.0 + Math.Atan2(targetRadius, dist);
            return cos >= Math.Cos(Math.Min(Math.PI, half));
        }
    }

    /// <summary>
    /// Freeze-frame on impact (#22 "hitstop"). Combat systems scale their own delta time by <see cref="Scale"/> instead of
    /// touching <c>Time.timeScale</c>, which the pause menu and the "Reconnecting..." hold own.
    /// </summary>
    public sealed class HitstopClock
    {
        public const float LightHit = 0.05f;
        public const float HeavyHit = 0.09f;
        public const float MaxHitstop = 0.12f;

        public float Remaining { get; private set; }
        public bool Active => Remaining > 0f;

        public void Trigger(float seconds) => Remaining = Math.Min(MaxHitstop, Math.Max(Remaining, seconds));

        /// <summary>Advance with real (unscaled) time; returns the combat delta for this frame (0 while frozen).</summary>
        public float Scale(float realDelta, float gameDelta)
        {
            if (Remaining <= 0f) return gameDelta;
            Remaining = Math.Max(0f, Remaining - Math.Max(0f, realDelta));
            return 0f;
        }

        public void Reset() => Remaining = 0f;
    }
}
