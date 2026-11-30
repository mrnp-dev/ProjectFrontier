using System;
using UnityEngine;

namespace ProjectFrontier.World
{
    /// <summary>
    /// Uniform spatial hash grid for O(1) "who is near here" queries (#22: hit detection, aggro, loot pickup, interact;
    /// reused by pets #23 and the raid #24). Entries live in hashed buckets as intrusive linked lists over preallocated
    /// arrays, so Insert/Move/Remove/Query allocate nothing once capacity is reached (arrays only grow when more entries
    /// than the initial capacity are inserted). Each entry carries a layer bit mask and an int payload (e.g. an index
    /// into the caller's own array). Replaces scene scans and <c>FindObjectsOfType</c>.
    /// </summary>
    public sealed class SpatialHashGrid
    {
        public float CellSize { get; }
        public int Count { get; private set; }
        public int Capacity => _x.Length;

        private readonly float _invCell;
        private readonly int _bucketMask;
        private readonly int[] _bucketHead;

        private float[] _x, _y;
        private int[] _cellX, _cellY, _layer, _payload, _next, _prev;
        private bool[] _alive;
        private int[] _free;
        private int _freeCount, _highWater;

        /// <param name="cellSize">World units per cell; about the largest common query radius works well.</param>
        /// <param name="capacity">Entries before the arrays grow.</param>
        /// <param name="bucketCount">Hash buckets, rounded up to a power of two.</param>
        public SpatialHashGrid(float cellSize, int capacity = 64, int bucketCount = 256)
        {
            if (cellSize <= 0f) throw new ArgumentOutOfRangeException(nameof(cellSize));
            CellSize = cellSize;
            _invCell = 1f / cellSize;
            int buckets = 1;
            while (buckets < Math.Max(16, bucketCount)) buckets <<= 1;
            _bucketMask = buckets - 1;
            _bucketHead = new int[buckets];
            for (int i = 0; i < buckets; i++) _bucketHead[i] = -1;
            Allocate(Math.Max(4, capacity));
        }

        /// <summary>Adds an entry; returns its handle (stable until <see cref="Remove"/>, then reused).</summary>
        public int Insert(Vector2 position, int layerMask, int payload)
        {
            int h;
            if (_freeCount > 0) h = _free[--_freeCount];
            else
            {
                if (_highWater == _x.Length) Grow();
                h = _highWater++;
            }
            _alive[h] = true;
            _layer[h] = layerMask;
            _payload[h] = payload;
            _x[h] = position.x;
            _y[h] = position.y;
            _cellX[h] = CellOf(position.x);
            _cellY[h] = CellOf(position.y);
            Link(h);
            Count++;
            return h;
        }

        public void Move(int handle, Vector2 position)
        {
            if (!IsValid(handle)) return;
            _x[handle] = position.x;
            _y[handle] = position.y;
            int cx = CellOf(position.x), cy = CellOf(position.y);
            if (cx == _cellX[handle] && cy == _cellY[handle]) return;
            Unlink(handle);
            _cellX[handle] = cx;
            _cellY[handle] = cy;
            Link(handle);
        }

        public void Remove(int handle)
        {
            if (!IsValid(handle)) return;
            Unlink(handle);
            _alive[handle] = false;
            if (_freeCount == _free.Length) Array.Resize(ref _free, _free.Length * 2);
            _free[_freeCount++] = handle;
            Count--;
        }

        public void Clear()
        {
            for (int i = 0; i < _bucketHead.Length; i++) _bucketHead[i] = -1;
            for (int i = 0; i < _highWater; i++) _alive[i] = false;
            _highWater = 0;
            _freeCount = 0;
            Count = 0;
        }

        public bool IsValid(int handle) => handle >= 0 && handle < _highWater && _alive[handle];
        public Vector2 GetPosition(int handle) => new Vector2(_x[handle], _y[handle]);
        public int GetPayload(int handle) => _payload[handle];
        public int GetLayer(int handle) => _layer[handle];

        /// <summary>
        /// Writes the handles of entries within <paramref name="radius"/> of <paramref name="center"/> whose layer mask
        /// overlaps <paramref name="layerMask"/> into <paramref name="results"/>; returns how many were written (stops when
        /// the buffer is full). Each entry is reported once.
        /// </summary>
        public int Query(Vector2 center, float radius, int layerMask, int[] results)
        {
            if (results == null || results.Length == 0) return 0;
            float r2 = radius * radius;
            int x0 = CellOf(center.x - radius), x1 = CellOf(center.x + radius);
            int y0 = CellOf(center.y - radius), y1 = CellOf(center.y + radius);
            int n = 0;
            for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
            {
                for (int h = _bucketHead[Bucket(cx, cy)]; h >= 0; h = _next[h])
                {
                    // Several cells can share a bucket: only take entries that really live in this cell (no duplicates).
                    if (_cellX[h] != cx || _cellY[h] != cy || (_layer[h] & layerMask) == 0) continue;
                    float dx = _x[h] - center.x, dy = _y[h] - center.y;
                    if (dx * dx + dy * dy > r2) continue;
                    results[n++] = h;
                    if (n == results.Length) return n;
                }
            }
            return n;
        }

        /// <summary>Closest entry within the radius on the given layers, or -1.</summary>
        public int QueryNearest(Vector2 center, float radius, int layerMask, int excludeHandle = -1)
        {
            float best = radius * radius;
            int bestH = -1;
            int x0 = CellOf(center.x - radius), x1 = CellOf(center.x + radius);
            int y0 = CellOf(center.y - radius), y1 = CellOf(center.y + radius);
            for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
            {
                for (int h = _bucketHead[Bucket(cx, cy)]; h >= 0; h = _next[h])
                {
                    if (h == excludeHandle || _cellX[h] != cx || _cellY[h] != cy || (_layer[h] & layerMask) == 0) continue;
                    float dx = _x[h] - center.x, dy = _y[h] - center.y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= best) { best = d2; bestH = h; }
                }
            }
            return bestH;
        }

        private int CellOf(float v) => (int)Math.Floor(v * _invCell);

        private int Bucket(int cx, int cy)
        {
            unchecked
            {
                int h = cx * 73856093 ^ cy * 19349663;
                return h & _bucketMask;
            }
        }

        private void Link(int h)
        {
            int b = Bucket(_cellX[h], _cellY[h]);
            int head = _bucketHead[b];
            _prev[h] = -1;
            _next[h] = head;
            if (head >= 0) _prev[head] = h;
            _bucketHead[b] = h;
        }

        private void Unlink(int h)
        {
            int p = _prev[h], n = _next[h];
            if (p >= 0) _next[p] = n;
            else _bucketHead[Bucket(_cellX[h], _cellY[h])] = n;
            if (n >= 0) _prev[n] = p;
            _prev[h] = _next[h] = -1;
        }

        private void Allocate(int cap)
        {
            _x = new float[cap]; _y = new float[cap];
            _cellX = new int[cap]; _cellY = new int[cap];
            _layer = new int[cap]; _payload = new int[cap];
            _next = new int[cap]; _prev = new int[cap];
            _alive = new bool[cap];
            _free = new int[cap];
        }

        private void Grow()
        {
            int cap = _x.Length * 2;
            Array.Resize(ref _x, cap); Array.Resize(ref _y, cap);
            Array.Resize(ref _cellX, cap); Array.Resize(ref _cellY, cap);
            Array.Resize(ref _layer, cap); Array.Resize(ref _payload, cap);
            Array.Resize(ref _next, cap); Array.Resize(ref _prev, cap);
            Array.Resize(ref _alive, cap);
            Array.Resize(ref _free, cap);
        }
    }

    /// <summary>
    /// Fixed-capacity object pool created up front (#22: enemies, projectiles, damage numbers, hit sparks, loot), so
    /// combat never calls Instantiate/Destroy. <see cref="Get"/>/<see cref="Release"/> allocate nothing; when the pool is
    /// empty it creates one more (logged by the caller via <see cref="CountAll"/>), up to <see cref="MaxSize"/>.
    /// </summary>
    public sealed class PrewarmedPool<T> where T : class
    {
        private readonly Func<T> _create;
        private readonly Action<T> _onGet, _onRelease;
        private readonly T[] _items;
        private int _count;

        public int MaxSize { get; }
        public int CountAll { get; private set; }
        public int CountInactive => _count;
        public int CountActive => CountAll - _count;

        public PrewarmedPool(Func<T> create, Action<T> onGet, Action<T> onRelease, int prewarm, int maxSize)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _onGet = onGet;
            _onRelease = onRelease;
            MaxSize = Math.Max(1, Math.Max(prewarm, maxSize));
            _items = new T[MaxSize];
            for (int i = 0; i < prewarm; i++)
            {
                T item = _create();
                _onRelease?.Invoke(item);
                _items[_count++] = item;
                CountAll++;
            }
        }

        /// <summary>An inactive item, or a newly created one; null when <see cref="MaxSize"/> items are already out.</summary>
        public T Get()
        {
            T item;
            if (_count > 0)
            {
                item = _items[--_count];
                _items[_count] = null;
            }
            else
            {
                if (CountAll >= MaxSize) return null;
                item = _create();
                CountAll++;
            }
            _onGet?.Invoke(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            for (int i = 0; i < _count; i++)
            {
                if (ReferenceEquals(_items[i], item)) return;   // already back in the pool
            }
            if (_count >= _items.Length) return;
            _onRelease?.Invoke(item);
            _items[_count++] = item;
        }
    }
}
