using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Placeholder presence of the floor-3 mini-boss (#21): idle breathing while dormant, a heavier, faster heave and a
    /// teal pulse once engaged. #22 replaces or extends this with the real fight (health, attacks, hit feedback) and
    /// reports the result through <see cref="FrontierDungeonManager.ReportBossDefeated"/>. Pauses off screen via the
    /// #39 culling hook. Zero per-frame allocations.
    /// </summary>
    public sealed class DungeonBossShell : MonoBehaviour, IOffscreenAware
    {
        public SpriteRenderer body;

        public bool Engaged { get; private set; }

        private Vector3 _baseScale = Vector3.one;
        private float _phase;
        private static readonly Color Calm = Color.white;
        private static readonly Color Glow = new Color(0.78f, 1f, 0.96f, 1f);

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (body == null) body = GetComponent<SpriteRenderer>();
            OffscreenCullable.Ensure(gameObject, 1.8f, isStatic: true);
        }

        public void SetEngaged(bool engaged)
        {
            Engaged = engaged;
            if (!engaged)
            {
                transform.localScale = _baseScale;
                if (body != null) body.color = Calm;
            }
        }

        /// <summary>#39: the breathing is purely visual, so skip it off screen.</summary>
        public void SetOnScreen(bool onScreen) => enabled = onScreen;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _phase += dt * (Engaged ? 5.5f : 1.6f);
            float heave = Mathf.Sin(_phase) * (Engaged ? 0.06f : 0.025f);
            transform.localScale = new Vector3(_baseScale.x * (1f - heave * 0.5f), _baseScale.y * (1f + heave), _baseScale.z);
            if (Engaged && body != null) body.color = Color.Lerp(Calm, Glow, 0.5f + 0.5f * Mathf.Sin(_phase * 0.5f));
        }
    }
}
