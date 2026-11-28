using System;

namespace ProjectFrontier.World
{
    /// <summary>Axis-aligned view rectangle in world units (the orthographic camera's visible area).</summary>
    public readonly struct ViewRect
    {
        public readonly float MinX, MinY, MaxX, MaxY;

        public ViewRect(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX; MinY = minY; MaxX = maxX; MaxY = maxY;
        }

        /// <summary>Visible area of an orthographic camera centred on (cx, cy).</summary>
        public static ViewRect FromOrthographic(float cx, float cy, float orthographicSize, float aspect)
        {
            float halfH = orthographicSize;
            float halfW = orthographicSize * aspect;
            return new ViewRect(cx - halfW, cy - halfH, cx + halfW, cy + halfH);
        }
    }

    /// <summary>Receives enter/exit events from <see cref="VisibilityTracker.Evaluate"/> (an interface, so no delegate allocations).</summary>
    public interface IVisibilitySink
    {
        void OnVisibilityChanged(int handle, bool visible);
    }

    /// <summary>
    /// Central off-screen culling bookkeeping (#39): bounding circles tested against the camera rectangle plus a margin.
    /// <para>Hysteresis: an object becomes visible when its circle overlaps the view grown by <see cref="EnterMargin"/> and
    /// only becomes hidden once it leaves the view grown by the larger <see cref="ExitMargin"/>, so things near the edge
    /// don't flicker between modes.</para>
    /// <para>New entries start visible (the safe default: full update until the first evaluation says otherwise).
    /// Storage grows only in <see cref="Register"/>; <see cref="Evaluate"/>, <see cref="SetPosition"/> and queries never allocate.</para>
    /// Pure C# so it is EditMode-testable; the MonoBehaviour shell is <c>FrontierCullingService</c>.
    /// </summary>
    public sealed class VisibilityTracker
    {
        public float EnterMargin { get; }
        public float ExitMargin { get; }

        /// <summary>When false, every entry is reported visible (culling off, for before/after comparison).</summary>
        public bool Enabled { get; set; } = true;

        public int Count { get; private set; }
        public int VisibleCount { get; private set; }

        private float[] _x, _y, _r;
        private bool[] _visible, _used;
        private int[] _free;
        private int _freeCount;
        private int _highWater;

        public VisibilityTracker(int initialCapacity = 32, float enterMargin = 1.5f, float exitMargin = 2.5f)
        {
            if (enterMargin < 0f) throw new ArgumentOutOfRangeException(nameof(enterMargin));
            if (exitMargin < enterMargin) throw new ArgumentOutOfRangeException(nameof(exitMargin), "exit margin must be >= enter margin");
            EnterMargin = enterMargin;
            ExitMargin = exitMargin;
            Allocate(Math.Max(4, initialCapacity));
        }

        public int Capacity => _x.Length;

        /// <summary>Adds a bounding circle; returns its handle. Starts visible.</summary>
        public int Register(float x, float y, float radius)
        {
            int h;
            if (_freeCount > 0) h = _free[--_freeCount];
            else
            {
                if (_highWater == _x.Length) Grow();
                h = _highWater++;
            }
            _x[h] = x; _y[h] = y; _r[h] = Math.Max(0f, radius);
            _used[h] = true;
            _visible[h] = true;
            Count++;
            VisibleCount++;
            return h;
        }

        public void Unregister(int handle)
        {
            if (!IsValid(handle)) return;
            if (_visible[handle]) VisibleCount--;
            _used[handle] = false;
            _visible[handle] = false;
            _free[_freeCount++] = handle;
            Count--;
        }

        public bool IsValid(int handle) => handle >= 0 && handle < _highWater && _used[handle];

        public void SetPosition(int handle, float x, float y)
        {
            if (!IsValid(handle)) return;
            _x[handle] = x; _y[handle] = y;
        }

        public void SetRadius(int handle, float radius)
        {
            if (!IsValid(handle)) return;
            _r[handle] = Math.Max(0f, radius);
        }

        public bool IsVisible(int handle) => IsValid(handle) && _visible[handle];

        /// <summary>Re-tests every entry against <paramref name="view"/>; reports each change to <paramref name="sink"/>. Returns the number of changes.</summary>
        public int Evaluate(in ViewRect view, IVisibilitySink sink)
        {
            int changes = 0;
            for (int h = 0; h < _highWater; h++)
            {
                if (!_used[h]) continue;
                bool was = _visible[h];
                bool now = !Enabled || Overlaps(view, _x[h], _y[h], _r[h], was ? ExitMargin : EnterMargin);
                if (now == was) continue;
                _visible[h] = now;
                VisibleCount += now ? 1 : -1;
                changes++;
                sink?.OnVisibilityChanged(h, now);
            }
            return changes;
        }

        /// <summary>True when the circle (x, y, radius) overlaps <paramref name="view"/> grown by <paramref name="margin"/> on every side.</summary>
        public static bool Overlaps(in ViewRect view, float x, float y, float radius, float margin)
        {
            float minX = view.MinX - margin, maxX = view.MaxX + margin;
            float minY = view.MinY - margin, maxY = view.MaxY + margin;
            float cx = x < minX ? minX : (x > maxX ? maxX : x);
            float cy = y < minY ? minY : (y > maxY ? maxY : y);
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= radius * radius;
        }

        private void Allocate(int capacity)
        {
            _x = new float[capacity]; _y = new float[capacity]; _r = new float[capacity];
            _visible = new bool[capacity]; _used = new bool[capacity];
            _free = new int[capacity];
        }

        private void Grow()
        {
            int n = _x.Length * 2;
            Array.Resize(ref _x, n); Array.Resize(ref _y, n); Array.Resize(ref _r, n);
            Array.Resize(ref _visible, n); Array.Resize(ref _used, n);
            Array.Resize(ref _free, n);
        }
    }
}
