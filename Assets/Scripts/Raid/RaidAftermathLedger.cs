namespace ProjectFrontier.Raid
{
    /// <summary>
    /// Exactly-once rule for the raid aftermath coins (#75). The coins live in the farm save, the raid result in the
    /// social save, and the two files cannot be written atomically. The farm save therefore carries a marker
    /// (the raid key it last paid out); the coins are applied and the farm saved FIRST, only then does the raid
    /// state record <c>aftermathApplied</c>. A kill at any point leaves the payout applied exactly once:
    /// before the farm write nothing is paid and the flag is false (pay on resume); after the farm write the marker
    /// matches (skip on resume, even though the flag is still false).
    /// </summary>
    public static class RaidAftermathLedger
    {
        /// <summary>One key per raid: its planned day (always at least 1; one raid per day).</summary>
        public static int KeyFor(RaidState state) => state == null || state.plannedDay < 1 ? 1 : state.plannedDay;

        /// <param name="stateApplied">RaidState.aftermathApplied from the social save.</param>
        /// <param name="farmMarker">Raid key stored in the farm save (0 = none, e.g. old saves).</param>
        public static bool ShouldApply(bool stateApplied, int farmMarker, int raidKey) => !stateApplied && farmMarker != raidKey;
    }
}
