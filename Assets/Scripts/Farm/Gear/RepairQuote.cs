namespace ProjectFrontier.Farm
{
    /// <summary>Why a repair cannot be performed. <see cref="None"/> means the quote is valid.</summary>
    public enum RepairRefusal
    {
        None = 0,
        NoItem = 1,
        Broken = 2,
        NotDamaged = 3,
        NotEnoughGold = 4
    }

    /// <summary>
    /// Result of asking the blacksmith what a repair would cost (#231). Pure value type so quoting is
    /// allocation-free; <see cref="Ok"/> is true only when the repair can actually be performed.
    /// </summary>
    public readonly struct RepairQuote
    {
        public readonly int Cost;
        public readonly bool CanAfford;
        public readonly bool CanRepair;
        public readonly RepairRefusal Refusal;

        public RepairQuote(int cost, bool canAfford, bool canRepair, RepairRefusal refusal)
        {
            Cost = cost;
            CanAfford = canAfford;
            CanRepair = canRepair;
            Refusal = refusal;
        }

        public bool Ok => Refusal == RepairRefusal.None;
    }
}
