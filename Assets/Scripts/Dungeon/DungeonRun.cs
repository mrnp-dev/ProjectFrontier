using System;

namespace ProjectFrontier.Dungeon
{
    public enum DungeonExitReason
    {
        /// <summary>The player used the return waystone.</summary>
        Voluntary = 0,
        /// <summary>The mini-boss was beaten and the player took the way out.</summary>
        BossCleared = 1,
        /// <summary>The player was knocked out (#22 reports it).</summary>
        Downed = 2,
        /// <summary>Midnight came while below; the day rolled over.</summary>
        DayEnded = 3
    }

    public enum DungeonReturnSpot
    {
        RuinsGate = 0,
        Homestead = 1
    }

    /// <summary>What happens after a run ends. The cozy rule is structural: nothing here can take anything away.</summary>
    public readonly struct DungeonAftermath
    {
        public readonly DungeonReturnSpot ReturnSpot;
        public readonly string Banner;

        public DungeonAftermath(DungeonReturnSpot returnSpot, string banner)
        {
            ReturnSpot = returnSpot;
            Banner = banner;
        }

        /// <summary>Always true: leaving the ruins, for any reason, keeps inventory, gold, loot, bounty progress and the farm.</summary>
        public bool KeepsAllProgress => true;
    }

    /// <summary>Low-pressure dungeon rules (owner principle for #21/#22/#24: failing must not cost progress).</summary>
    public static class DungeonRules
    {
        public static DungeonAftermath Aftermath(DungeonExitReason reason) => reason switch
        {
            DungeonExitReason.BossCleared => new DungeonAftermath(DungeonReturnSpot.RuinsGate, "RUINS CLEARED!"),
            DungeonExitReason.Downed => new DungeonAftermath(DungeonReturnSpot.Homestead, "SAFE AT HOME · NOTHING LOST"),
            DungeonExitReason.DayEnded => new DungeonAftermath(DungeonReturnSpot.Homestead, "HOME FOR THE NIGHT"),
            _ => new DungeonAftermath(DungeonReturnSpot.RuinsGate, "BACK IN OAKHAVEN")
        };
    }

    public readonly struct DungeonRunResult
    {
        public readonly DungeonExitReason Reason;
        public readonly int DeepestFloor;
        public readonly int FloorsCleared;
        public readonly bool BossDefeated;

        public DungeonRunResult(DungeonExitReason reason, int deepestFloor, int floorsCleared, bool bossDefeated)
        {
            Reason = reason;
            DeepestFloor = deepestFloor;
            FloorsCleared = floorsCleared;
            BossDefeated = bossDefeated;
        }
    }

    /// <summary>
    /// One delve into the Frontier Ruins: floor 1 to <see cref="FloorCount"/>, the mini-boss on the last floor.
    /// A floor counts as cleared when the player takes its stairs down (floors 1-2) or beats the mini-boss (last floor);
    /// #22 can tighten "cleared" later (e.g. all enemies down) without changing callers.
    /// Not persisted: an interrupted run simply restarts at the ruins gate (nothing is carried in a run yet; loot from #22
    /// goes straight into the saved inventory).
    /// </summary>
    public sealed class DungeonRun
    {
        public int FloorCount { get; }
        public bool Active { get; private set; }
        public int Day { get; private set; }
        /// <summary>1-based floor the player is on; 0 when not in the ruins.</summary>
        public int CurrentFloor { get; private set; }
        public int DeepestFloor { get; private set; }
        public int FloorsCleared { get; private set; }
        public bool BossDefeated { get; private set; }
        public bool OnBossFloor => Active && CurrentFloor == FloorCount;
        public bool CanDescend => Active && CurrentFloor < FloorCount;
        public bool CanTakeBossExit => OnBossFloor && BossDefeated;

        public DungeonRun(int floorCount = 3)
        {
            if (floorCount < 1) throw new ArgumentOutOfRangeException(nameof(floorCount));
            FloorCount = floorCount;
        }

        public bool Begin(int day)
        {
            if (Active) return false;
            Active = true;
            Day = day;
            CurrentFloor = 1;
            DeepestFloor = 1;
            FloorsCleared = 0;
            BossDefeated = false;
            return true;
        }

        /// <summary>Takes the stairs: the current floor counts as cleared. Returns false on the last floor or when inactive.</summary>
        public bool Descend()
        {
            if (!CanDescend) return false;
            FloorsCleared++;
            CurrentFloor++;
            if (CurrentFloor > DeepestFloor) DeepestFloor = CurrentFloor;
            return true;
        }

        /// <summary>The mini-boss was beaten (once per run): the last floor counts as cleared.</summary>
        public bool MarkBossDefeated()
        {
            if (!OnBossFloor || BossDefeated) return false;
            BossDefeated = true;
            FloorsCleared++;
            return true;
        }

        public DungeonRunResult End(DungeonExitReason reason)
        {
            var result = new DungeonRunResult(reason, DeepestFloor, FloorsCleared, BossDefeated);
            Active = false;
            CurrentFloor = 0;
            return result;
        }
    }
}
