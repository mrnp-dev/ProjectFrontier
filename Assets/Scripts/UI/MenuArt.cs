using System.Collections.Generic;
using ProjectFrontier.Net;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Swappable art slots for the menu stage (#208). A sprite named like a slot (MenuStageRules.ArtLogo, ArtSky, ...) in
/// Assets/Resources/MenuArt replaces the procedural placeholder with no code change. In the Editor, Assets/Art/Menu is searched too
/// (a player build can only load Resources, so ship the final PNGs under Resources/MenuArt). Frames need a 9-slice border set on import.
/// Lookups are cached (including misses), so nothing loads after the first call.
/// </summary>
public static class MenuArt
{
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    /// <summary>The art sprite for a slot name, or null when none was supplied (caller falls back to its placeholder).</summary>
    public static Sprite Load(string slot)
    {
        if (string.IsNullOrEmpty(slot)) return null;
        if (Cache.TryGetValue(slot, out Sprite s)) return s;   // a cached miss is a null entry
        s = Resources.Load<Sprite>(MenuStageRules.ResourcePath(slot));
#if UNITY_EDITOR
        if (s == null) s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(MenuStageRules.EditorFolder + "/" + slot + ".png");
#endif
        Cache[slot] = s;
        return s;
    }

    /// <summary>Plank button frame: swaps the sprite when menu_button_frame exists, else leaves the UiKit placeholder alone.</summary>
    public static void ApplyButtonFrame(Image img) => ApplyFrame(img, MenuStageRules.ArtButtonFrame);

    /// <summary>Panel frame (logo plank backing, creation card): swaps the sprite when menu_panel_frame exists.</summary>
    public static void ApplyPanelFrame(Image img) => ApplyFrame(img, MenuStageRules.ArtPanelFrame);

    private static void ApplyFrame(Image img, string slot)
    {
        if (img == null) return;
        Sprite s = Load(slot);
        if (s == null) return;
        img.sprite = s;
        img.type = s.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        img.color = Color.white;
    }
}
