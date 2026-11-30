using UnityEngine;

namespace ProjectFrontier.Raid
{
    /// <summary>
    /// JSON round trip for <see cref="RaidState"/> inside the social save (#24). Old saves have no raid field:
    /// null/empty/corrupt JSON loads as a freshly scheduled idle raid, never an exception.
    /// </summary>
    public static class RaidPersistence
    {
        public static string ToJson(RaidState state) => state == null ? null : JsonUtility.ToJson(state);

        public static RaidState Load(string json, int newSeed, RaidScheduleConfig cfg)
        {
            RaidState s = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { s = JsonUtility.FromJson<RaidState>(json); }
                catch (System.ArgumentException) { s = null; }
            }
            if (s == null) return RaidState.Schedule(newSeed, cfg ?? new RaidScheduleConfig());   // Phase Idle
            s.RestoreAfterLoad();
            if (s.plannedDay <= 0 && s.Phase != RaidPhase.Resolved) return RaidState.Schedule(newSeed, cfg ?? new RaidScheduleConfig());
            return s;
        }
    }
}
