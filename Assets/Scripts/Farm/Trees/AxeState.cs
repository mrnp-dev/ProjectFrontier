using System;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// The player's axe (#232, step 2 of #112): a toolbar tool with durability. Pure C#, no engine types.
    /// Every chop that lands (a hit or a felling) costs one point. A broken axe (0) cannot chop until repaired
    /// (repairing is out of scope for #232). Saved as one optional int: a missing or negative value in an older
    /// save loads as a full axe, so old saves never start with a broken tool.
    /// </summary>
    public sealed class AxeState
    {
        public const int MaxDurability = 40;
        /// <summary>Tool tier passed to <see cref="TreeRules.Chop"/>. Both tree kinds need tier 1.</summary>
        public const int Tier = 1;
        public const int CostPerChop = 1;

        public int Durability { get; private set; } = MaxDurability;
        public bool IsBroken => Durability <= 0;
        public event Action Changed;

        /// <summary>Spends one chop of durability. False when the axe is already broken.</summary>
        public bool TryUse()
        {
            if (IsBroken) return false;
            Durability = Math.Max(0, Durability - CostPerChop);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Restores a saved value: negative (missing in older saves) = full, otherwise clamped to 0..Max.</summary>
        public void LoadSaved(int saved)
        {
            Durability = saved < 0 ? MaxDurability : Math.Min(MaxDurability, saved);
            Changed?.Invoke();
        }

        public int ToSaved() => Durability;
    }
}
