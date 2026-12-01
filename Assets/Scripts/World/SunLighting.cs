using UnityEngine;

namespace ProjectFrontier.World
{
    /// <summary>Sun state for a time of day: position on a sky arc, light colour and intensity (0 at night).</summary>
    public readonly struct SunState
    {
        public readonly float Angle;      // degrees: 0 = due east (sunrise), 90 = overhead, 180 = due west (sunset)
        public readonly Vector2 Offset;   // unit offset from the scene centre along the arc (x east-west, y height)
        public readonly Color Color;
        public readonly float Intensity;
        public SunState(float angle, Vector2 offset, Color color, float intensity) { Angle = angle; Offset = offset; Color = color; Intensity = intensity; }
    }

    /// <summary>
    /// Pure sun + area colour mood logic (#166 slice 1). No allocations: structs only. The global light grade itself stays in
    /// DayLightingGrading; this adds a directional-feeling sun light and a per-area warm/cool tint on top.
    /// </summary>
    public static class SunLighting
    {
        public const float SunriseTime = 0.02f;   // normalized day time
        public const float SunsetTime = 0.80f;

        private static readonly Color Dawn = new Color(1.00f, 0.72f, 0.48f);
        private static readonly Color Noon = new Color(1.00f, 0.97f, 0.88f);
        private static readonly Color Dusk = new Color(1.00f, 0.55f, 0.35f);
        public const float MaxIntensity = 0.55f;

        public static bool IsSunUp(float t) => t >= SunriseTime && t <= SunsetTime;

        public static SunState Evaluate(float normalizedTime)
        {
            float t = Mathf.Clamp01(normalizedTime);
            if (!IsSunUp(t)) return new SunState(t < SunriseTime ? 0f : 180f, new Vector2(t < SunriseTime ? -1f : 1f, 0f), Dawn, 0f);
            float u = (t - SunriseTime) / (SunsetTime - SunriseTime);          // 0 sunrise .. 1 sunset
            float angle = 180f * u;
            float rad = angle * Mathf.Deg2Rad;
            Vector2 offset = new Vector2(-Mathf.Cos(rad), Mathf.Sin(rad));      // east (-x) -> overhead -> west (+x)
            float height = Mathf.Sin(rad);                                       // 0 at horizon, 1 overhead
            Color c = u < 0.5f ? Color.Lerp(Dawn, Noon, u * 2f) : Color.Lerp(Noon, Dusk, (u - 0.5f) * 2f);
            // fade in/out near the horizon so the sun never pops
            float fade = Mathf.Clamp01(height * 4f);
            return new SunState(angle, offset, c, MaxIntensity * fade);
        }

        /// <summary>Per-area multiplier on the global light colour: farm warm, town neutral, dungeon cool.</summary>
        public static Color AreaTint(string areaId)
        {
            switch (areaId)
            {
                case "farm": return new Color(1.04f, 1.00f, 0.92f);
                case "town": return Color.white;
                case "dungeon": return new Color(0.80f, 0.88f, 1.05f);
                default: return Color.white;
            }
        }

        /// <summary>Tint applied at full strength on High, halved on Medium, none on Low (tier: 0 Low, 1 Medium, 2 High).</summary>
        public static float TintStrength(int tier) => tier >= 2 ? 1f : tier == 1 ? 0.5f : 0f;

        /// <summary>Whether the sun Light2D may be on: only when the sun is up and the tier allows dynamic lights.</summary>
        public static bool SunLightEnabled(float t, bool dynamicLights) => dynamicLights && IsSunUp(t);

        public static Color ApplyTint(Color grade, Color areaTint, float strength)
        {
            Color tint = Color.Lerp(Color.white, areaTint, Mathf.Clamp01(strength));
            return new Color(Mathf.Clamp01(grade.r * tint.r), Mathf.Clamp01(grade.g * tint.g), Mathf.Clamp01(grade.b * tint.b), grade.a);
        }
    }
}
