using System;

namespace ProjectFrontier.Raid
{
    public enum RaidPhase { Idle = 0, Warned = 1, Active = 2, Resolved = 3 }

    /// <summary>
    /// Saved raid state (#24). Plain serializable fields so it rides inside the existing social/guild save (older saves without it
    /// load as Idle with Seed 0 and are scheduled fresh by the manager). An in-progress raid is not resumed mid-wave: enemies are
    /// not saved, so on load the current wave restarts with the saved morale (<see cref="RestoreAfterLoad"/>).
    /// </summary>
    [Serializable]
    public sealed class RaidState
    {
        public int seed;
        public int plannedDay;
        public bool warned;
        public int phase;               // RaidPhase
        public int wave;                // 0-based wave in progress
        public int wavesTotal = 3;
        public int townIntegrity = 100;
        public int outcome;             // RaidOutcome, valid once Resolved
        public string[] fighterIds = Array.Empty<string>();
        public int[] morale = Array.Empty<int>();
        public int damagedBuildings;    // repaired overnight; cosmetic/toast only, never costs the player anything
        public bool aftermathApplied;   // guards against paying the aftermath twice across save/load

        public RaidPhase Phase { get => (RaidPhase)phase; set => phase = (int)value; }
        public RaidOutcome Outcome { get => (RaidOutcome)outcome; set => outcome = (int)value; }

        public static RaidState Schedule(int seed, RaidScheduleConfig cfg)
        {
            var plan = RaidScheduler.Plan(seed, cfg);
            return new RaidState { seed = seed, plannedDay = plan.Day, warned = plan.Warned };
        }

        /// <summary>Advance phase for a new in-game day. Returns the phase after the update.</summary>
        public RaidPhase OnNewDay(int day)
        {
            if (Phase == RaidPhase.Resolved || plannedDay <= 0) return Phase;
            if (day == plannedDay) Phase = RaidPhase.Active;
            else if (warned && day == plannedDay - 1 && Phase == RaidPhase.Idle) Phase = RaidPhase.Warned;
            else if (day > plannedDay) Phase = RaidPhase.Resolved;   // slept through / skipped: resolves cleanly, no penalty
            return Phase;
        }

        public void Begin(string[] ids, int[] startMorale)
        {
            if (ids == null || startMorale == null || ids.Length != startMorale.Length) throw new ArgumentException("fighters/morale mismatch");
            fighterIds = (string[])ids.Clone(); morale = (int[])startMorale.Clone();
            wave = 0; townIntegrity = 100; Phase = RaidPhase.Active;
        }

        public void Resolve(RaidOutcome o) { Outcome = o; Phase = RaidPhase.Resolved; }

        /// <summary>Sanitize after deserialising: clamp values, keep arrays consistent, restart the current wave.</summary>
        public void RestoreAfterLoad()
        {
            fighterIds ??= Array.Empty<string>();
            morale ??= Array.Empty<int>();
            if (morale.Length != fighterIds.Length)
            {
                var fixedMorale = new int[fighterIds.Length];
                for (int i = 0; i < fixedMorale.Length; i++) fixedMorale[i] = i < morale.Length ? morale[i] : 50;
                morale = fixedMorale;
            }
            for (int i = 0; i < morale.Length; i++) morale[i] = RaidMoraleRules.ClampMorale(morale[i]);
            damagedBuildings = Math.Clamp(damagedBuildings, 0, RaidOutcomeRules.MaxDamagedBuildings);
            wavesTotal = Math.Max(1, wavesTotal);
            wave = Math.Clamp(wave, 0, wavesTotal - 1);
            townIntegrity = Math.Clamp(townIntegrity, 0, 100);
            if (phase < 0 || phase > (int)RaidPhase.Resolved) phase = (int)RaidPhase.Idle;
            if (outcome < 0 || outcome > (int)RaidOutcome.Overrun) outcome = 0;
            if (Phase == RaidPhase.Active && fighterIds.Length == 0) Phase = RaidPhase.Warned;   // nothing to resume: start cleanly again
        }
    }
}
