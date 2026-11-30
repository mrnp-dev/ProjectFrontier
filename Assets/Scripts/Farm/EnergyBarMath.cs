using UnityEngine;

namespace ProjectFrontier.Farm
{
    /// <summary>
    /// Pure, allocation-free fill and colour rules for the energy bar (#95), so the HUD logic is EditMode-testable.
    /// </summary>
    public static class EnergyBarMath
    {
        /// <summary>Fill fraction 0..1 for an energy value; out-of-range values are clamped.</summary>
        public static float FillFraction(int current, int max)
        {
            if (max <= 0) return 0f;
            return Mathf.Clamp01(current / (float)max);
        }

        /// <summary>Bar fill width in pixels for a fraction.</summary>
        public static float FillWidth(float barWidth, float fraction) => barWidth * Mathf.Clamp01(fraction);

        /// <summary>Grey when tired, amber when low (under a quarter), green otherwise.</summary>
        public static Color FillColor(bool isTired, float fraction)
        {
            if (isTired) return new Color(0.6f, 0.6f, 0.6f);
            if (fraction < 0.25f) return new Color(0.95f, 0.75f, 0.3f);
            return new Color(0.45f, 0.85f, 0.4f);
        }
    }
}
