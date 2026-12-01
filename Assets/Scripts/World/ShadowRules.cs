using UnityEngine;

namespace ProjectFrontier.World
{
    /// <summary>Pure rules for sun shadows (#166 slice 2): which tiers cast, which props are casters, and the caster footprint.</summary>
    public static class ShadowRules
    {
        public const int HighTier = 2;
        public const float SunShadowIntensity = 0.45f;

        private static readonly string[] CasterPrefixes =
        {
            "PineTree_", "HomesteadPine_", "Cottage_", "HomesteadCottage", "GuildHall_", "Tavern_", "Forge_", "HerbStall_", "Barrel_", "QuestBoard",
        };

        /// <summary>Sun shadows only on High with dynamic lights on; Low and Medium never pay for shadow passes.</summary>
        public static bool SunShadowsEnabled(int tier, bool dynamicLights) => dynamicLights && tier >= HighTier;

        public static bool IsCaster(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            for (int i = 0; i < CasterPrefixes.Length; i++) if (objectName.StartsWith(CasterPrefixes[i], System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Footprint box for a sprite of the given world size: a squat box at the base, not the whole sprite, so shadows stay soft and cheap.</summary>
        public static void Footprint(float spriteW, float spriteH, out Vector2 scale, out Vector2 localOffset)
        {
            float w = Mathf.Max(0.1f, spriteW), h = Mathf.Max(0.1f, spriteH);
            scale = new Vector2(w * 0.6f, h * 0.3f);
            localOffset = new Vector2(0f, -h * 0.35f);
        }
    }
}
