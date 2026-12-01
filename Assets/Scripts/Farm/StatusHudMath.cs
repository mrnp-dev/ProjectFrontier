using UnityEngine;

namespace ProjectFrontier.Farm
{
    /// <summary>Pure rules for the top-left status module (#143): HP fill, colour, and label text. Allocation only when the label is rebuilt.</summary>
    public static class StatusHudMath
    {
        public const int MaxNameChars = 12;

        public static float HpFraction(int hp, int max) => max <= 0 ? 0f : Mathf.Clamp01(hp / (float)max);

        public static float HpFillWidth(float barWidth, int hp, int max) => barWidth * HpFraction(hp, max);

        /// <summary>Red when under a quarter, amber under half, green otherwise.</summary>
        public static Color HpColor(float fraction)
        {
            if (fraction < 0.25f) return new Color(0.9f, 0.3f, 0.3f);
            if (fraction < 0.5f) return new Color(0.95f, 0.75f, 0.3f);
            return new Color(0.35f, 0.85f, 0.4f);
        }

        /// <summary>"HP 12/20", values clamped to 0..max. Call only when HP changed.</summary>
        public static string HpLabel(int hp, int max)
        {
            if (max < 1) max = 1;
            return "HP " + Mathf.Clamp(hp, 0, max) + "/" + max;
        }

        /// <summary>Name for display: blank falls back to the given default, capped length.</summary>
        public static string DisplayName(string name, string fallback)
        {
            string n = string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
            return n.Length > MaxNameChars ? n.Substring(0, MaxNameChars) : n;
        }

        /// <summary>True when the shown values differ from the new ones, so the HUD redraws only on change.</summary>
        public static bool Changed(int shownHp, int shownMax, int hp, int max) => shownHp != hp || shownMax != max;
    }
}
