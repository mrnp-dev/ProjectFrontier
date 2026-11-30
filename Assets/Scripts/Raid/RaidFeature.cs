using System;

namespace ProjectFrontier.Raid
{
    /// <summary>
    /// Feature switch for the Day-5 raid (#86: owner put the raid on hold). When off, no raid starts, warns, pays or
    /// shows UI; an in-flight raid from an older save is dropped quietly with no penalty. The raid code stays in place.
    /// </summary>
    public static class RaidFeature
    {
        public const bool Enabled = false;

        /// <summary>
        /// Day-change step for the raid. When <paramref name="enabled"/> is false the planned day is ignored: a
        /// Warned or Active raid from an old save is resolved with no outcome and no aftermath, and nothing new starts.
        /// Returns the phase after the step.
        /// </summary>
        public static RaidPhase OnDay(bool enabled, RaidState state, int day)
        {
            if (state == null) return RaidPhase.Idle;
            if (enabled) return state.OnNewDay(day);
            if (state.Phase == RaidPhase.Warned || state.Phase == RaidPhase.Active)
            {
                state.Resolve(RaidOutcome.None);
                state.aftermathApplied = true;   // quiet drop: no aftermath, not even later
            }
            return state.Phase;
        }
    }
}
