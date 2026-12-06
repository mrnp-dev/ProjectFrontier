using System;

namespace ProjectFrontier.Farm
{
    /// <summary>What costs energy (#69). Walking and talking are free and have no entry.</summary>
    public enum EnergyAction
    {
        Till = 0,
        Plant = 1,
        Water = 2,
        Harvest = 3,
        CombatSwing = 4,
        Chop = 5
    }

    /// <summary>
    /// Pure energy rules (#69), no Unity types. Cozy by design: zero energy only slows the player;
    /// nothing is blocked, lost or punished. Sleep refills fully, eating crops refills a portion.
    /// </summary>
    public static class EnergyRules
    {
        public const int MaxEnergy = 100;
        /// <summary>Move speed multiplier while tired (energy 0).</summary>
        public const float TiredSpeedMultiplier = 0.7f;
        /// <summary>Energy restored by eating one crop/herb.</summary>
        public const int CropRestore = 15;
        /// <summary>Energy restored by eating cooked food. One shared value for all food: per-item amounts would need an ItemDef field and a manager edit, out of scope (#114).</summary>
        public const int FoodRestoreAmount = 25;

        public static int Cost(EnergyAction action)
        {
            switch (action)
            {
                case EnergyAction.Till: return 2;
                case EnergyAction.Plant: return 1;
                case EnergyAction.Water: return 1;
                case EnergyAction.Harvest: return 2;
                case EnergyAction.CombatSwing: return 1;
                case EnergyAction.Chop: return 2;
                default: return 0;
            }
        }

        public static bool IsTired(int energy) => energy <= 0;

        public static float SpeedMultiplier(int energy) => IsTired(energy) ? TiredSpeedMultiplier : 1f;

        /// <summary>Energy after spending: floors at 0, never blocks the action.</summary>
        public static int AfterSpend(int energy, EnergyAction action) => Math.Max(0, Math.Min(MaxEnergy, energy) - Cost(action));

        public static int AfterRestore(int energy, int amount) => Math.Max(0, Math.Min(MaxEnergy, energy + Math.Max(0, amount)));

        /// <summary>Saved value to live value. Missing/negative (old saves) = full; otherwise clamped to 0..Max.</summary>
        public static int FromSave(int saved) => saved < 0 ? MaxEnergy : Math.Min(MaxEnergy, saved);

        /// <summary>Restore amount for eating an item; 0 when the item is not food.</summary>
        public static int FoodRestore(ItemCategory category) => category switch
        {
            ItemCategory.Herb => CropRestore,
            ItemCategory.Food => FoodRestoreAmount,
            _ => 0
        };
    }

    /// <summary>Live energy value with a change event. No allocation after construction.</summary>
    public sealed class EnergyState
    {
        public int Current { get; private set; } = EnergyRules.MaxEnergy;
        public bool IsTired => EnergyRules.IsTired(Current);
        public event Action Changed;
        /// <summary>Raised once each time energy drops to 0 (the toast hook).</summary>
        public event Action BecameTired;

        public void LoadFrom(int saved)
        {
            Current = EnergyRules.FromSave(saved);
            Changed?.Invoke();
        }

        public void Spend(EnergyAction action)
        {
            int before = Current;
            Current = EnergyRules.AfterSpend(Current, action);
            if (Current == before) return;
            Changed?.Invoke();
            if (before > 0 && Current == 0) BecameTired?.Invoke();
        }

        public void Restore(int amount)
        {
            int before = Current;
            Current = EnergyRules.AfterRestore(Current, amount);
            if (Current != before) Changed?.Invoke();
        }

        public void RestoreFull() => Restore(EnergyRules.MaxEnergy);
    }
}
