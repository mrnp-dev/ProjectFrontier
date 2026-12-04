using System;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Pure animal rules (#216): feeding, egg accrual, collection and butchering.
    /// Allocation-free arithmetic only; offline catch-up is a single call, never a loop.
    /// </summary>
    public static class AnimalRules
    {
        /// <summary>
        /// Extends fed time by one feed, capped at <see cref="AnimalTable.MaxFedStackSec"/>.
        /// The caller is responsible for consuming the feed item.
        /// </summary>
        public static bool Feed(AnimalState state, AnimalDef def)
        {
            if (state == null || def == null || state.Removed) return false;

            float fed = state.FedRemainingSec + def.FeedDurationSec;
            state.FedRemainingSec = fed < AnimalTable.MaxFedStackSec ? fed : AnimalTable.MaxFedStackSec;
            return true;
        }

        /// <summary>
        /// Advances the animal by <paramref name="elapsedSec"/>, accruing eggs only for the fed part.
        /// Non-positive or NaN elapsed is ignored; the input is clamped to <see cref="AnimalTable.MaxElapsedSec"/>.
        /// </summary>
        public static void Advance(AnimalState state, AnimalDef def, float elapsedSec)
        {
            if (state == null || def == null || state.Removed) return;

            if (!(elapsedSec > 0f)) elapsedSec = 0f;                 // also catches NaN
            if (elapsedSec > AnimalTable.MaxElapsedSec) elapsedSec = AnimalTable.MaxElapsedSec;

            float fedTime = elapsedSec < state.FedRemainingSec ? elapsedSec : state.FedRemainingSec;
            if (fedTime < 0f) fedTime = 0f;

            state.FedRemainingSec -= fedTime;
            if (state.FedRemainingSec < 0f) state.FedRemainingSec = 0f;

            if (state.EggsStored >= def.MaxEggsStored)
            {
                state.EggProgressSec = 0f;
                return;
            }

            if (!(def.EggIntervalSec > 0f)) return;

            float progress = state.EggProgressSec + fedTime;
            int produce = (int)Math.Floor(progress / def.EggIntervalSec);
            int needed = def.MaxEggsStored - state.EggsStored;
            if (produce >= needed)
            {
                // No backlog past the cap: the remainder is discarded.
                state.EggsStored = def.MaxEggsStored;
                state.EggProgressSec = 0f;
            }
            else
            {
                state.EggsStored += produce;
                state.EggProgressSec = progress - produce * def.EggIntervalSec;
            }
        }

        /// <summary>Removes and returns stored eggs. Egg progress is left untouched.</summary>
        public static int CollectEggs(AnimalState state)
        {
            if (state == null || state.Removed) return 0;

            int eggs = state.EggsStored;
            state.EggsStored = 0;
            return eggs;
        }

        /// <summary>
        /// Butchers the animal and returns its meat yield. Uncollected eggs are forfeited,
        /// so collect them first. A removed animal yields nothing on a repeat call.
        /// </summary>
        public static int Butcher(AnimalState state, AnimalDef def)
        {
            if (state == null || def == null || state.Removed) return 0;

            state.Removed = true;
            state.EggsStored = 0;
            state.FedRemainingSec = 0f;
            state.EggProgressSec = 0f;
            return def.MeatYield;
        }

        /// <summary>True when a coop exists and has a free slot; invalid counts are rejected.</summary>
        public static bool CanAddToCoop(int animalsInCoop, CoopDef coop)
        {
            return coop != null && animalsInCoop >= 0 && animalsInCoop < coop.Capacity;
        }
    }
}
