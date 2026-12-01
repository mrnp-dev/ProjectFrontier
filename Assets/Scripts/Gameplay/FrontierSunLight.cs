using ProjectFrontier.Net;
using ProjectFrontier.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectFrontier
{
    /// <summary>
    /// Scene sun (#166 slice 1): one large soft Point Light2D moved along the day arc, plus an area warm/cool tint on the global
    /// light. Presentation only: reads the day clock, saves nothing. Works at 4 Hz and only writes values that changed, so no
    /// per-frame allocation. Low tier: no sun light and no tint.
    /// </summary>
    public sealed class FrontierSunLight : MonoBehaviour
    {
        private const float Interval = 0.25f;
        private Light2D _sun;
        private float _next;
        private float _lastIntensity = -1f;
        private Color _lastGlobal;
        private string _area = AreaCatalog.DefaultId;

        // Existing scenes were built before this component existed; add it once after load so no scene rebuild is required.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<FrontierDayCycleManager>() == null || FindFirstObjectByType<FrontierSunLight>() != null) return;
            new GameObject("SunLight", typeof(FrontierSunLight));
        }

        private void Awake()
        {
            var go = new GameObject("Sun", typeof(Light2D));
            go.transform.SetParent(transform, false);
            _sun = go.GetComponent<Light2D>();
            _sun.lightType = Light2D.LightType.Point;
            _sun.pointLightOuterRadius = 40f;
            _sun.pointLightInnerRadius = 6f;
            _sun.falloffIntensity = 0.3f;
            _sun.shadowsEnabled = false;   // shadows come in slice 2
            _sun.enabled = false;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Interval;
            var day = FrontierDayCycleManager.Instance;
            if (day == null) return;
            var gfx = GraphicsSettingsManager.Instance;
            bool dyn = gfx != null && gfx.CurrentConfig.dynamicLights2D;
            int tier = gfx != null ? (int)gfx.CurrentTier : 0;
            float t = day.NormalizedTime;
            var farm = FrontierFarmManager.Instance;
            if (farm != null) _area = farm.LastArea;

            bool on = SunLighting.SunLightEnabled(t, dyn);
            if (_sun.enabled != on) _sun.enabled = on;
            if (on)
            {
                SunState s = SunLighting.Evaluate(t);
                _sun.color = s.Color;
                if (!Mathf.Approximately(s.Intensity, _lastIntensity)) { _sun.intensity = s.Intensity; _lastIntensity = s.Intensity; }
                _sun.transform.localPosition = new Vector3(s.Offset.x * 14f, s.Offset.y * 10f, 0f);
            }

            var g = day.GlobalLight;
            if (g != null)
            {
                Color target = SunLighting.ApplyTint(day.CurrentLightGrade.Color, SunLighting.AreaTint(_area), SunLighting.TintStrength(tier));
                if (g.color != target) g.color = target;
            }
        }
    }
}
