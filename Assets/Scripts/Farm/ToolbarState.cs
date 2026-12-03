using System;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Tool slots of the bottom toolbar (#96). Pure state, no engine types. Slot contents are placeholder data
    /// until the item model (docs/ITEM_MODEL.md) exists; only the selection is saved (optional field, no version bump).
    /// Tapping the selected slot clears the selection. Empty slots cannot be selected.
    /// </summary>
    public sealed class ToolbarState
    {
        public const int SlotCount = 8;
        public const int None = -1;

        /// <summary>Placeholder tools per slot ("" = empty slot). Keeps 8 tool slots (#197 owner decision #3).</summary>
        private static readonly string[] ToolIds =
        {
            "hoe", "watering can", "sickle",
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty
        };
        private static readonly string[] ToolLabels =
        {
            "HOE", "WATER", "SICKLE",
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty
        };

        public int SelectedSlot { get; private set; } = None;
        public bool HasSelection => SelectedSlot != None;
        public event Action Changed;

        public static string ToolId(int slot) => slot >= 0 && slot < SlotCount ? ToolIds[slot] : string.Empty;
        public static string Label(int slot) => slot >= 0 && slot < SlotCount ? ToolLabels[slot] : string.Empty;
        public static bool IsEmpty(int slot) => ToolId(slot).Length == 0;

        public string SelectedToolId => HasSelection ? ToolIds[SelectedSlot] : string.Empty;

        /// <summary>Toggles the slot. Returns false (no change) for an empty or out-of-range slot.</summary>
        public bool Select(int slot)
        {
            if (IsEmpty(slot)) return false;
            SelectedSlot = SelectedSlot == slot ? None : slot;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Saved as selection + 1 so that old saves (field missing = 0) load as "nothing selected".</summary>
        public int ToSaved() => SelectedSlot + 1;

        public void LoadSaved(int saved)
        {
            int slot = saved - 1;
            SelectedSlot = IsEmpty(slot) ? None : slot;   // out-of-range or empty slot clamps to none
        }
    }
}
