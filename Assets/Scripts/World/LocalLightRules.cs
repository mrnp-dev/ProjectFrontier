using UnityEngine;

namespace ProjectFrontier.World
{
    /// <summary>Pure rules for window glow lights (#166 slice 3): per-tier cap, which props get one, and night strength.</summary>
    public static class LocalLightRules
    {
        public const float MaxIntensity = 0.9f;
        private static readonly string[] WindowPrefixes = { "Cottage_", "HomesteadCottage", "GuildHall_", "Tavern_", "Forge_" };

        /// <summary>Window lights per scene: none on Low, 2 on Medium, 4 on High (the day manager's lanterns are separate).</summary>
        public static int MaxWindowLights(int tier, bool dynamicLights)
        {
            if (!dynamicLights || tier <= 0) return 0;
            return tier == 1 ? 2 : 4;
        }

        public static bool HasWindows(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            for (int i = 0; i < WindowPrefixes.Length; i++) if (objectName.StartsWith(WindowPrefixes[i], System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Window glow strength from the global light intensity: 0 in full daylight, ramping to MaxIntensity at night.</summary>
        public static float WindowIntensity(float globalIntensity)
        {
            const float day = 0.9f, night = 0.45f;
            float k = Mathf.Clamp01((day - globalIntensity) / (day - night));
            return MaxIntensity * k;
        }
    }
}
