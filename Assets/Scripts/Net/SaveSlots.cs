using System;

namespace ProjectFrontier.Net
{
    /// <summary>
    /// Save slot naming and summaries (#148). Pure, no engine types. Slot 1 uses exactly the file names and Cloud Save keys that
    /// existed before slots, so the existing save simply is slot 1 (no migration, no version bump). Slots 2..Count add a
    /// "_slotN" suffix. Managers capture <see cref="Active"/> once in Awake; the slot screen changes it and reloads the scene.
    /// </summary>
    public static class SaveSlots
    {
        public const int Count = 3;
        public const string NewGameLabel = "NEW GAME";
        public const string LoadLabel = "LOAD";
        public const string EmptyText = "Empty";

        /// <summary>Slot the managers load on the next scene load (1-based).</summary>
        public static int Active = 1;

        /// <summary>Signed-in slot to return to after a signed-out session (#191).</summary>
        public static int RememberedSignedSlot = 1;
        /// <summary>Set by the slot screen before a reload so Home starts the run as soon as the gate passes.</summary>
        public static bool AutoStartAfterReload;

        /// <summary>Character creation result waiting for the next Farm Awake when the slot has to be reloaded (#149). Consumed once.</summary>
        public static string PendingName;
        public static int PendingLook;

        /// <summary>Slot whose saves must not be written (it was just deleted, #148 review). 0 = none. Cleared when a run starts.</summary>
        public static int SaveBlockedSlot;
        public static bool IsSaveBlocked(int slot) => SaveBlockedSlot != 0 && SaveBlockedSlot == Clamp(slot);

        /// <summary>Local-only slot for signed-out play (#191): never cloud-written, not shown in the slot list. CloudKey still returns "_slot4"; the write guard is FrontierLiveManager.CloudWritesAllowedFor -> LocalPlayRules.CloudWritesAllowed (!IsLocalOnly), used as the CloudSyncGate writesAllowed predicate by the Farm/Guild/Social managers.</summary>
        public const int LocalSlot = Count + 1;
        public static bool IsLocalOnly(int slot) => slot >= LocalSlot;

        public static int Clamp(int slot) => slot < 1 ? 1 : (slot > LocalSlot ? LocalSlot : slot);

        /// <summary>"frontier_farm.json" -> slot 1 unchanged, slot 2 "frontier_farm_slot2.json".</summary>
        public static string LocalFile(string baseFile, int slot)
        {
            slot = Clamp(slot);
            if (slot == 1) return baseFile;
            int dot = baseFile.LastIndexOf('.');
            return dot < 0 ? baseFile + "_slot" + slot : baseFile.Substring(0, dot) + "_slot" + slot + baseFile.Substring(dot);
        }

        /// <summary>"farm" -> slot 1 unchanged, slot 2 "farm_slot2".</summary>
        public static string CloudKey(string baseKey, int slot)
        {
            slot = Clamp(slot);
            return slot == 1 ? baseKey : baseKey + "_slot" + slot;
        }

        public static string Title(int slot) => "SLOT " + Clamp(slot);

        public static string Describe(bool exists, int day) => exists ? "Day " + Math.Max(1, day) : EmptyText;

        public static string ActionLabel(bool exists) => exists ? LoadLabel : NewGameLabel;

        public static bool AnyProgress(bool[] exists)
        {
            if (exists == null) return false;
            for (int i = 0; i < exists.Length; i++) if (exists[i]) return true;
            return false;
        }

        /// <summary>The slot that is already loaded in the managers can start at once; any other slot needs a scene reload.</summary>
        public static bool NeedsReload(int loadedSlot, int chosenSlot) => Clamp(loadedSlot) != Clamp(chosenSlot);
    }
}
