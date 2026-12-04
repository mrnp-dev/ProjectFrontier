using System.Collections.Generic;
using ProjectFrontier.World;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Implemented by components that should go quiet off screen (#39). Called by <see cref="OffscreenCullable"/> on the
    /// same GameObject when the object enters or leaves the camera view (plus margin). Keep gameplay state correct while
    /// off screen: only skip visuals, or switch to a cheaper update that reaches the same result.
    /// </summary>
    public interface IOffscreenAware
    {
        void SetOnScreen(bool onScreen);
    }

    /// <summary>
    /// Off-screen culling service (#39): one <see cref="VisibilityTracker"/> evaluated once per frame against the main
    /// orthographic camera. Objects take part through <see cref="OffscreenCullable"/>; nothing polls
    /// <c>OnBecameVisible</c>. Self-bootstraps (no scene object needed). Zero per-frame allocations.
    /// <para>New systems (#21 dungeon, #22 enemies, #23 pets, #24 raid): add <see cref="OffscreenCullable"/> to the root
    /// (or call <c>OffscreenCullable.Ensure</c> in Awake) and implement <see cref="IOffscreenAware"/> on the components
    /// that animate or tick. Give Animators <c>AnimatorCullingMode.CullCompletely</c> and looping particle systems
    /// <c>ParticleSystemCullingMode.Pause</c> as well.</para>
    /// </summary>
    [DefaultExecutionOrder(1000)]   // after the camera rig and the movers, so this frame's positions are tested
    public sealed class FrontierCullingService : MonoBehaviour, IVisibilitySink
    {
        public const float EnterMargin = 1.5f;   // world units (24 px at 16 PPU)
        public const float ExitMargin = 2.5f;
        private const string PrefKey = "frontier_culling_off";

        public static FrontierCullingService Instance { get; private set; }

        private readonly VisibilityTracker _tracker = new VisibilityTracker(32, EnterMargin, ExitMargin);
        private readonly List<OffscreenCullable> _members = new List<OffscreenCullable>(32);   // index = handle
        private Camera _camera;

        public int TrackedCount => _tracker.Count;
        public int VisibleCount => _tracker.VisibleCount;
        public int CulledCount => _tracker.Count - _tracker.VisibleCount;

        /// <summary>Culling on/off (persisted). Off = everything runs at full rate, for before/after profiling.</summary>
        public bool CullingEnabled
        {
            get => _tracker.Enabled;
            set
            {
                _tracker.Enabled = value;
                PlayerPrefs.SetInt(PrefKey, value ? 0 : 1);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static FrontierCullingService EnsureInstance()
        {
            if (Instance != null) return Instance;
            if (!Application.isPlaying) return null;
            var go = new GameObject("FrontierCullingService");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FrontierCullingService>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _tracker.Enabled = PlayerPrefs.GetInt(PrefKey, 0) == 0;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal int Register(OffscreenCullable member, Vector3 pos, float radius)
        {
            int h = _tracker.Register(pos.x, pos.y, radius);
            while (_members.Count <= h) _members.Add(null);
            _members[h] = member;
            return h;
        }

        internal void Unregister(int handle)
        {
            if (!_tracker.IsValid(handle)) return;
            _tracker.Unregister(handle);
            _members[handle] = null;
        }

        /// <summary>Is a world point (with radius) inside the current view plus the enter margin? True when culling is off or no camera.</summary>
        public static bool IsInView(Vector3 pos, float radius = 0.5f)
        {
            var s = Instance;
            if (s == null || !s._tracker.Enabled || !s.TryGetView(out ViewRect view)) return true;
            return VisibilityTracker.Overlaps(view, pos.x, pos.y, radius, EnterMargin);
        }

        private void LateUpdate()
        {
            if (FrontierGameLoop.AtMenuStage) return;   // menu stage (#208)
            if (!TryGetView(out ViewRect view)) return;
            for (int h = 0; h < _members.Count; h++)
            {
                OffscreenCullable m = _members[h];
                if (m == null || m.isStatic) continue;
                Vector3 p = m.CachedTransform.position;
                _tracker.SetPosition(h, p.x, p.y);
            }
            _tracker.Evaluate(view, this);
        }

        private bool TryGetView(out ViewRect view)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null || !_camera.orthographic)
            {
                view = default;
                return false;
            }
            Vector3 c = _camera.transform.position;
            view = ViewRect.FromOrthographic(c.x, c.y, _camera.orthographicSize, _camera.aspect);
            return true;
        }

        void IVisibilitySink.OnVisibilityChanged(int handle, bool visible)
        {
            if (handle < _members.Count) _members[handle]?.Notify(visible);
        }
    }
}
