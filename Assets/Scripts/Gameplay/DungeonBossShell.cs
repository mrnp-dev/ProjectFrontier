using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Visual presence of the floor-3 mini-boss (#21 shell, driven by #22): idle breathing while dormant, a heavier heave
    /// and teal pulse once engaged, a red flash when hit and a bright swell while an attack winds up. The fight itself is
    /// run by <see cref="FrontierCombatManager"/>, which moves this transform and reports the result through
    /// <see cref="FrontierDungeonManager.ReportBossDefeated"/>. Pauses off screen via the #39 culling hook.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class DungeonBossShell : MonoBehaviour, IOffscreenAware
    {
        public SpriteRenderer body;

        public bool Engaged { get; private set; }
        /// <summary>0..1 attack wind-up swell, set by the combat manager each frame (#22).</summary>
        public float Telegraph { get; set; }

        private Vector3 _baseScale = Vector3.one;
        private float _phase;
        private float _flash;
        private static readonly Color Calm = Color.white;
        private static readonly Color Glow = new Color(0.78f, 1f, 0.96f, 1f);
        private static readonly Color HitTint = new Color(1f, 0.55f, 0.5f, 1f);
        private static readonly Color WindupTint = new Color(1f, 1f, 0.7f, 1f);

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (body == null) body = GetComponent<SpriteRenderer>();
            // #22: the boss walks now, so its culling position is re-read each frame.
            OffscreenCullable.Ensure(gameObject, 1.8f, isStatic: false);
        }

        public void SetEngaged(bool engaged)
        {
            Engaged = engaged;
            Telegraph = 0f;
            _flash = 0f;
            if (!engaged)
            {
                transform.localScale = _baseScale;
                if (body != null) body.color = Calm;
            }
        }

        /// <summary>Red hit flash for a moment (#22).</summary>
        public void Flash(float seconds = 0.1f) => _flash = Mathf.Max(_flash, seconds);

        /// <summary>#39: the breathing is purely visual, so skip it off screen.</summary>
        public void SetOnScreen(bool onScreen) => enabled = onScreen;

        private void Update()
        {
            if (FrontierGameLoop.AtMenuStage) return;   // menu stage (#208)
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _phase += dt * (Engaged ? 5.5f : 1.6f);
            float heave = Mathf.Sin(_phase) * (Engaged ? 0.06f : 0.025f);
            float raise = Telegraph * 0.12f;
            transform.localScale = new Vector3(_baseScale.x * (1f - heave * 0.5f - raise * 0.3f), _baseScale.y * (1f + heave + raise), _baseScale.z);
            if (body == null) return;
            if (_flash > 0f)
            {
                _flash -= dt;
                body.color = HitTint;
            }
            else if (Telegraph > 0f) body.color = Color.Lerp(Glow, WindupTint, Telegraph);
            else if (Engaged) body.color = Color.Lerp(Calm, Glow, 0.5f + 0.5f * Mathf.Sin(_phase * 0.5f));
        }
    }
}
