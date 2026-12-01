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
        private Color _tint = Color.white;
        private float _strength;

        // Existing scenes were built before this component existed; add it after every scene load (slot switch and run start reload the scene).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            TryCreate();
        }

        private static void HandleSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => TryCreate();

        private static void TryCreate()
        {
            if (FindFirstObjectByType<FrontierDayCycleManager>() == null || FindFirstObjectByType<FrontierSunLight>() != null) return;
            new GameObject("SunLight", typeof(FrontierSunLight));
        }

        // The Sun light is created lazily on the first throttled tick, after FrontierDayCycleManager.Start has cached its scene
        // lights, so the manager never rewrites the sun's intensity.
        private void EnsureSun()
        {
            if (_sun != null) return;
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
            var day = FrontierDayCycleManager.Instance;
            if (day == null) return;

            if (Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + Interval;
                EnsureSun();
                var gfx = GraphicsSettingsManager.Instance;
                bool dyn = gfx != null && gfx.CurrentConfig.dynamicLights2D;
                int tier = gfx != null ? (int)gfx.CurrentTier : 0;
                float t = day.NormalizedTime;
                var farm = FrontierFarmManager.Instance;
                if (farm != null) _area = farm.LastArea;
                _tint = SunLighting.AreaTint(_area);
                _strength = SunLighting.TintStrength(tier);

                bool on = SunLighting.SunLightEnabled(t, dyn);
                if (_sun.enabled != on) _sun.enabled = on;
                if (on)
                {
                    SunState s = SunLighting.Evaluate(t);
                    if (_sun.color != s.Color) _sun.color = s.Color;
                    if (!Mathf.Approximately(s.Intensity, _lastIntensity)) { _sun.intensity = s.Intensity; _lastIntensity = s.Intensity; }
                    _sun.transform.localPosition = new Vector3(s.Offset.x * 14f, s.Offset.y * 10f, 0f);
                }
            }

            // Every frame: the day manager rewrites the global colour each frame, so the tint is re-applied after it (no allocation).
            var g = day.GlobalLight;
            if (g != null)
            {
                Color target = SunLighting.ApplyTint(day.CurrentLightGrade.Color, _tint, _strength);
                if (g.color != target) g.color = target;
            }
        }
    }
}
