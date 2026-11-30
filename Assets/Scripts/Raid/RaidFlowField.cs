using System;

namespace ProjectFrontier.Raid
{
    /// <summary>
    /// Dijkstra flow field toward the town (#24). All buffers are allocated once; <see cref="Compute"/> and
    /// <see cref="NextStep"/> never allocate, so waves can steer every frame at zero GC cost. 8-connected, diagonals cost 14 vs 10
    /// and never cut corners through blocked cells.
    /// </summary>
    public sealed class RaidFlowField
    {
        public const int Unreachable = int.MaxValue;
        private static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] Dy = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public int Width { get; }
        public int Height { get; }
        private readonly bool[] _blocked;
        private readonly int[] _dist;
        private readonly int[] _heap;       // cell indices
        private readonly int[] _heapPos;    // cell -> heap slot, -1 = not in heap
        private int _heapCount;

        public RaidFlowField(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width; Height = height;
            int n = width * height;
            _blocked = new bool[n]; _dist = new int[n]; _heap = new int[n]; _heapPos = new int[n];
            for (int i = 0; i < n; i++) _dist[i] = Unreachable;
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;
        public void SetBlocked(int x, int y, bool blocked) { if (InBounds(x, y)) _blocked[y * Width + x] = blocked; }
        public bool IsBlocked(int x, int y) => !InBounds(x, y) || _blocked[y * Width + x];
        public int Distance(int x, int y) => InBounds(x, y) ? _dist[y * Width + x] : Unreachable;

        /// <summary>Rebuild distances from a single goal cell (the town square). Returns false if the goal is blocked or out of bounds.</summary>
        public bool Compute(int goalX, int goalY)
        {
            int n = Width * Height;
            for (int i = 0; i < n; i++) { _dist[i] = Unreachable; _heapPos[i] = -1; }
            _heapCount = 0;
            if (IsBlocked(goalX, goalY)) return false;
            int g = goalY * Width + goalX;
            _dist[g] = 0;
            Push(g);
            while (_heapCount > 0)
            {
                int cur = Pop();
                int cx = cur % Width, cy = cur / Width;
                int cd = _dist[cur];
                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + Dx[k], ny = cy + Dy[k];
                    if (IsBlocked(nx, ny)) continue;
                    if (k >= 4 && (IsBlocked(cx + Dx[k], cy) || IsBlocked(cx, cy + Dy[k]))) continue;   // no corner cutting
                    int ni = ny * Width + nx;
                    int nd = cd + (k < 4 ? 10 : 14);
                    if (nd >= _dist[ni]) continue;
                    _dist[ni] = nd;
                    if (_heapPos[ni] >= 0) SiftUp(_heapPos[ni]); else Push(ni);
                }
            }
            return true;
        }

        /// <summary>Best neighbouring cell to step into from (x, y). False if (x, y) is the goal, blocked or cannot reach it.</summary>
        public bool NextStep(int x, int y, out int stepDx, out int stepDy)
        {
            stepDx = 0; stepDy = 0;
            if (!InBounds(x, y) || _blocked[y * Width + x]) return false;
            int best = _dist[y * Width + x];
            if (best == Unreachable || best == 0) return false;
            bool found = false;
            for (int k = 0; k < 8; k++)
            {
                int nx = x + Dx[k], ny = y + Dy[k];
                if (IsBlocked(nx, ny)) continue;
                if (k >= 4 && (IsBlocked(x + Dx[k], y) || IsBlocked(x, y + Dy[k]))) continue;
                int d = _dist[ny * Width + nx];
                if (d < best) { best = d; stepDx = Dx[k]; stepDy = Dy[k]; found = true; }
            }
            return found;
        }

        // ---- binary min-heap keyed by _dist, with decrease-key
        private void Push(int cell) { _heap[_heapCount] = cell; _heapPos[cell] = _heapCount; SiftUp(_heapCount++); }

        private int Pop()
        {
            int top = _heap[0];
            _heapPos[top] = -1;
            _heapCount--;
            if (_heapCount > 0) { _heap[0] = _heap[_heapCount]; _heapPos[_heap[0]] = 0; SiftDown(0); }
            return top;
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (_dist[_heap[p]] <= _dist[_heap[i]]) break;
                Swap(i, p); i = p;
            }
        }

        private void SiftDown(int i)
        {
            while (true)
            {
                int l = 2 * i + 1, r = l + 1, m = i;
                if (l < _heapCount && _dist[_heap[l]] < _dist[_heap[m]]) m = l;
                if (r < _heapCount && _dist[_heap[r]] < _dist[_heap[m]]) m = r;
                if (m == i) return;
                Swap(i, m); i = m;
            }
        }

        private void Swap(int a, int b)
        {
            int ca = _heap[a], cb = _heap[b];
            _heap[a] = cb; _heap[b] = ca;
            _heapPos[cb] = a; _heapPos[ca] = b;
        }
    }
}
