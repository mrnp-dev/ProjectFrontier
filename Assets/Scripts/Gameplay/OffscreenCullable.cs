using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Registers this GameObject with <see cref="FrontierCullingService"/> as a bounding circle and forwards on/off-screen
    /// changes to every <see cref="IOffscreenAware"/> component on it (#39). Mark <see cref="isStatic"/> for things that
    /// never move so their position isn't re-read each frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OffscreenCullable : MonoBehaviour
    {
        [Tooltip("Bounding circle radius in world units (cover the sprite plus anything drawn around it).")]
        public float radius = 1.2f;
        [Tooltip("Never moves: position is captured on enable only.")]
        public bool isStatic;

        public bool IsOnScreen { get; private set; } = true;
        internal Transform CachedTransform { get; private set; }

        private IOffscreenAware[] _listeners;
        private int _handle = -1;

        /// <summary>Adds (or returns) the component; for runtime-built objects and Awake of culled components.</summary>
        public static OffscreenCullable Ensure(GameObject go, float radius, bool isStatic)
        {
            var c = go.GetComponent<OffscreenCullable>();
            if (c != null) return c;
            c = go.AddComponent<OffscreenCullable>();
            c.radius = radius;
            c.isStatic = isStatic;
            return c;
        }

        private void Awake()
        {
            CachedTransform = transform;
        }

        private void OnEnable()
        {
            // Listeners are collected here (not Awake) so components added in the same frame are included.
            _listeners = GetComponents<IOffscreenAware>();
            var service = FrontierCullingService.EnsureInstance();
            if (service == null) return;
            if (CachedTransform == null) CachedTransform = transform;
            _handle = service.Register(this, CachedTransform.position, radius);
        }

        private void OnDisable()
        {
            if (_handle >= 0) FrontierCullingService.Instance?.Unregister(_handle);
            _handle = -1;
            Notify(true);   // leave components in their normal (full-update) state
        }

        internal void Notify(bool onScreen)
        {
            if (IsOnScreen == onScreen) return;
            IsOnScreen = onScreen;
            if (_listeners == null) return;
            for (int i = 0; i < _listeners.Length; i++)
            {
                if (_listeners[i] is Object o && o == null) continue;
                _listeners[i].SetOnScreen(onScreen);
            }
        }
    }
}
