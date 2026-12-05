namespace ProjectFrontier.Farm
{
    /// <summary>Result of a single chop attempt (#220).</summary>
    public enum ChopOutcome
    {
        None = 0,
        Hit = 1,
        Felled = 2,
        ToolTooWeak = 3
    }

    /// <summary>Immutable outcome plus the wood granted (only non-zero on Felled).</summary>
    public readonly struct ChopResult
    {
        public readonly ChopOutcome Outcome;
        public readonly int WoodYielded;

        public ChopResult(ChopOutcome outcome, int woodYielded)
        {
            Outcome = outcome;
            WoodYielded = woodYielded;
        }
    }
}
