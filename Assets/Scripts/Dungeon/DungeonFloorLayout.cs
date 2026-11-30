using System.Collections.Generic;
using UnityEngine;

namespace ProjectFrontier.Dungeon
{
    public enum DungeonCell : byte
    {
        Wall = 0,
        Floor = 1
    }

    /// <summary>
    /// One generated Frontier Ruins floor in tile coordinates (cell (x, y) covers [x, x+1) x [y, y+1) from the floor
    /// origin). Pure data: the Unity side turns it into tilemaps and spawn points, #22 reads the spawn lists.
    /// </summary>
    public sealed class DungeonFloorLayout
    {
        public int Width { get; }
        public int Height { get; }
        public int FloorNumber { get; }
        public int Seed { get; }
        public bool IsBossFloor { get; }
        /// <summary>Generation attempts used (1 unless a connectivity check forced a retry).</summary>
        public int Attempts { get; internal set; } = 1;

        public readonly List<RectInt> Rooms = new List<RectInt>(16);
        public int EntryRoomIndex { get; internal set; } = -1;
        /// <summary>Room holding the stairs down (floors 1-2); -1 on the boss floor.</summary>
        public int ExitRoomIndex { get; internal set; } = -1;

        /// <summary>Arrival cell (the return waystone stands here).</summary>
        public Vector2Int Entry { get; internal set; }
        /// <summary>Stairs down on floors 1-2; on the boss floor, where the way out opens once the mini-boss is beaten.</summary>
        public Vector2Int Exit { get; internal set; }

        public RectInt BossArena { get; internal set; }
        public Vector2Int BossSpawn { get; internal set; }

        /// <summary>Enemy spawn cells for #22 (none in the entry room or the boss arena).</summary>
        public readonly List<Vector2Int> EnemySpawns = new List<Vector2Int>(8);
        /// <summary>Loot spots for #22 (chests, ore), placed in the farthest rooms.</summary>
        public readonly List<Vector2Int> LootSpawns = new List<Vector2Int>(4);

        private readonly DungeonCell[] _cells;

        public DungeonFloorLayout(int width, int height, int floorNumber, int seed, bool isBossFloor)
        {
            Width = width;
            Height = height;
            FloorNumber = floorNumber;
            Seed = seed;
            IsBossFloor = isBossFloor;
            _cells = new DungeonCell[width * height];
        }

        public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        /// <summary>Walkable cell? Out of bounds counts as wall.</summary>
        public bool IsFloor(int x, int y) => InBounds(x, y) && _cells[x + y * Width] == DungeonCell.Floor;

        public DungeonCell Get(int x, int y) => InBounds(x, y) ? _cells[x + y * Width] : DungeonCell.Wall;

        internal void Set(int x, int y, DungeonCell c)
        {
            if (InBounds(x, y)) _cells[x + y * Width] = c;
        }

        public int CountFloor()
        {
            int n = 0;
            for (int i = 0; i < _cells.Length; i++) if (_cells[i] == DungeonCell.Floor) n++;
            return n;
        }

        /// <summary>A wall that borders a walkable cell (8-neighbourhood): the only walls that need a tile and a collider.</summary>
        public bool IsEdgeWall(int x, int y)
        {
            if (IsFloor(x, y)) return false;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && IsFloor(x + dx, y + dy)) return true;
            }
            return false;
        }

        /// <summary>
        /// 4-neighbour walking distances from <paramref name="from"/> (-1 = unreachable) into <paramref name="dist"/>
        /// (resized if needed). Returns the number of reachable cells.
        /// </summary>
        public int Distances(Vector2Int from, ref int[] dist)
        {
            int n = Width * Height;
            if (dist == null || dist.Length < n) dist = new int[n];
            for (int i = 0; i < n; i++) dist[i] = -1;
            if (!IsFloor(from.x, from.y)) return 0;

            int[] d = dist;
            var queue = new int[n];
            int head = 0, tail = 0;
            int start = from.x + from.y * Width;
            d[start] = 0;
            queue[tail++] = start;
            while (head < tail)
            {
                int c = queue[head++];
                int cx = c % Width, cy = c / Width;
                int next = d[c] + 1;
                for (int k = 0; k < 4; k++)
                {
                    int x = cx + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    int y = cy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!IsFloor(x, y)) continue;
                    int i = x + y * Width;
                    if (d[i] >= 0) continue;
                    d[i] = next;
                    queue[tail++] = i;
                }
            }
            return tail;
        }

        public static Vector2Int Center(RectInt r) => new Vector2Int(r.x + r.width / 2, r.y + r.height / 2);
    }
}
