namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Pure tree-cutting rules (#220): chop, offline regrowth and choppability.
    /// No Unity types, no clock reads, no allocation and no per-tick loops.
    /// </summary>
    public static class TreeRules
    {
        /// <summary>
        /// Applies one chop. A felled tree or missing definition yields nothing. A weak tool is
        /// refused without recording a hit.
        /// </summary>
        public static ChopResult Chop(TreeState state, TreeDef def, int toolTier)
        {
            if (state == null || def == null) return new ChopResult(ChopOutcome.None, 0);
            if (state.Felled) return new ChopResult(ChopOutcome.None, 0);
            if (toolTier < def.MinToolTier) return new ChopResult(ChopOutcome.ToolTooWeak, 0);

            state.HitsTaken += 1;
            if (state.HitsTaken >= def.HitsToFell)
            {
                state.Felled = true;
                state.RegrowRemainingSec = def.RegrowSec;
                state.HitsTaken = 0;
                return new ChopResult(ChopOutcome.Felled, def.WoodYield);
            }

            return new ChopResult(ChopOutcome.Hit, 0);
        }

        /// <summary>
        /// Advances regrowth by <paramref name="elapsedSec"/>. Non-positive/NaN input is ignored;
        /// input is clamped to <see cref="TreeTable.MaxElapsedSec"/> so one call handles any
        /// offline period.
        /// </summary>
        public static void Advance(TreeState state, TreeDef def, float elapsedSec)
        {
            if (state == null || def == null || !state.Felled) return;
            if (!(elapsedSec > 0f)) return;

            float elapsed = elapsedSec < TreeTable.MaxElapsedSec ? elapsedSec : TreeTable.MaxElapsedSec;
            state.RegrowRemainingSec -= elapsed;
            if (state.RegrowRemainingSec <= 0f)
            {
                state.Felled = false;
                state.RegrowRemainingSec = 0f;
                state.HitsTaken = 0;
            }
        }

        /// <summary>True when the tree can be chopped with the given tool tier right now.</summary>
        public static bool IsChoppable(TreeState state, TreeDef def, int toolTier)
        {
            return state != null && def != null && !state.Felled && toolTier >= def.MinToolTier;
        }
    }
}
