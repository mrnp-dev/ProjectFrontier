namespace ProjectFrontier.Net
{
    /// <summary>
    /// Start-flow area list (#150). Pure data + rules, no engine types. v0.01 ships one playable map (farm); later areas are listed
    /// as unavailable so the screen shows them greyed with a hint. Rows are static: no allocation when queried.
    /// </summary>
    public static class AreaCatalog
    {
        public sealed class Area
        {
            public readonly string Id, Name, LockedHint;
            public readonly bool Available;   // false: not built yet in this version
            public readonly int MinDay;       // unlock rule once Available
            public Area(string id, string name, bool available, int minDay, string hint) { Id = id; Name = name; Available = available; MinDay = minDay; LockedHint = hint; }
        }

        public const string FarmId = "farm";
        public const string DefaultId = FarmId;

        public static readonly Area[] All =
        {
            new Area(FarmId, "FARM", true, 1, string.Empty),
            new Area("dungeon", "DUNGEON", false, 1, "Coming soon"),
            new Area("woods", "DEEP WOODS", false, 1, "Coming soon"),
        };

        public static Area Find(string id)
        {
            if (!string.IsNullOrEmpty(id)) for (int i = 0; i < All.Length; i++) if (All[i].Id == id) return All[i];
            return null;
        }

        public static bool IsUnlocked(Area a, int day) => a != null && a.Available && day >= a.MinDay;

        public static string Hint(Area a, int day)
        {
            if (a == null) return string.Empty;
            if (IsUnlocked(a, day)) return string.Empty;
            return a.Available ? "Reach day " + a.MinDay : a.LockedHint;
        }

        /// <summary>Saved id if it names a known, unlocked area; otherwise the farm (old saves have no area).</summary>
        public static string ResolveOrDefault(string saved, int day) => IsUnlocked(Find(saved), day) ? saved : DefaultId;
    }
}
