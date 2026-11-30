using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectFrontier.Dungeon
{
    /// <summary>Tunables for <see cref="DungeonGenerator"/>. Sizes are in tiles (1 tile = 1 world unit = 16 px).</summary>
    public sealed class DungeonGenSettings
    {
        public int Width = 56;
        public int Height = 36;
        public int MinLeafWidth = 12;
        public int MinLeafHeight = 9;
        public int MinRoomWidth = 5;
        public int MinRoomHeight = 4;
        /// <summary>Corridors are this many tiles wide (2 leaves room to fight and pass in #22).</summary>
        public int CorridorWidth = 2;
        /// <summary>Extra room-to-room links on top of the BSP spanning tree, so floors have loops, not just dead ends.</summary>
        public int ExtraLoops = 2;
        public int DrunkardWalkers = 3;
        public int DrunkardSteps = 60;
        public int ArenaWidth = 14;
        public int ArenaHeight = 10;
        /// <summary>Enemy spawns on floor 1; +1 per floor below.</summary>
        public int EnemiesOnFirstFloor = 3;
        public int LootPerFloor = 2;
        /// <summary>No enemy spawns within this walking distance of the arrival point (a calm start).</summary>
        public int SafeRadius = 8;
        public int MaxAttempts = 8;
        public int FloorCount = 3;

        public static DungeonGenSettings Default => new DungeonGenSettings();
    }

    /// <summary>
    /// Frontier Ruins floor generator (#21): BSP rooms joined along the BSP tree (a spanning tree, so every room is
    /// connected) plus a few loop links, drunkard-walk side passages, then a flood fill from the arrival point that
    /// removes anything unreachable and verifies the stairs / boss arena are reachable (retrying with a derived seed if
    /// not). The last floor reserves a walled arena on the east side with a single corridor in, for the mini-boss.
    /// Deterministic for a given seed. Runs once per floor load (allocates then, never per frame).
    /// </summary>
    public static class DungeonGenerator
    {
        public static DungeonFloorLayout Generate(DungeonGenSettings settings, int floorNumber, int seed)
        {
            if (settings == null) settings = DungeonGenSettings.Default;
            if (floorNumber < 1 || floorNumber > settings.FloorCount) throw new ArgumentOutOfRangeException(nameof(floorNumber));

            DungeonFloorLayout layout = null;
            for (int attempt = 1; attempt <= Math.Max(1, settings.MaxAttempts); attempt++)
            {
                int attemptSeed = attempt == 1 ? seed : DungeonSeeds.ForFloor(seed, attempt, 0x7E7121);
                layout = TryGenerate(settings, floorNumber, attemptSeed, seed);
                if (layout != null)
                {
                    layout.Attempts = attempt;
                    return layout;
                }
            }
            throw new InvalidOperationException($"Dungeon floor {floorNumber} (seed {seed}) failed connectivity after {settings.MaxAttempts} attempts");
        }

        private static DungeonFloorLayout TryGenerate(DungeonGenSettings s, int floorNumber, int rngSeed, int reportedSeed)
        {
            bool boss = floorNumber == s.FloorCount;
            var rng = new DungeonRng(rngSeed);
            var layout = new DungeonFloorLayout(s.Width, s.Height, floorNumber, reportedSeed, boss);

            // 1) Reserve the boss arena on the east side; the BSP fills the rest.
            RectInt region = new RectInt(1, 1, s.Width - 2, s.Height - 2);
            RectInt arena = default;
            if (boss)
            {
                int ax = s.Width - 1 - s.ArenaWidth;
                int ay = (s.Height - s.ArenaHeight) / 2;
                arena = new RectInt(ax, ay, s.ArenaWidth, s.ArenaHeight);
                region = new RectInt(1, 1, ax - 4, s.Height - 2);   // 3-tile rock gap between the rooms and the arena
            }

            // 2) BSP rooms, connected along the tree.
            BuildRegion(layout, s, rng, region);
            if (layout.Rooms.Count < 2) return null;

            // 3) Loops: link a few random rooms to their nearest unlinked neighbour.
            for (int i = 0; i < s.ExtraLoops; i++)
            {
                int a = rng.Range(0, layout.Rooms.Count);
                int b = NearestRoom(layout, a, skip: -1, secondNearest: true);
                if (b >= 0) CarveCorridor(layout, s, rng, DungeonFloorLayout.Center(layout.Rooms[a]), DungeonFloorLayout.Center(layout.Rooms[b]));
            }

            // 4) The arena and its single corridor from the nearest room.
            if (boss)
            {
                Carve(layout, arena);
                Vector2Int door = new Vector2Int(arena.xMin, arena.y + arena.height / 2);
                int nearest = NearestRoomTo(layout, door);
                CarveCorridor(layout, s, rng, DungeonFloorLayout.Center(layout.Rooms[nearest]), door, horizontalLast: true);
                layout.BossArena = arena;
                layout.BossSpawn = new Vector2Int(arena.x + arena.width / 2 + 1, arena.y + arena.height / 2);
                layout.Exit = new Vector2Int(arena.xMax - 2, arena.y + arena.height / 2);
            }

            // 5) Drunkard walks for organic side passages (kept away from the arena so it has one way in).
            RectInt noDig = boss ? new RectInt(arena.x - 3, arena.y - 3, arena.width + 6, arena.height + 6) : new RectInt(-10, -10, 0, 0);
            for (int w = 0; w < s.DrunkardWalkers; w++)
            {
                Vector2Int p = DungeonFloorLayout.Center(layout.Rooms[rng.Range(0, layout.Rooms.Count)]);
                for (int step = 0; step < s.DrunkardSteps; step++)
                {
                    int dir = rng.Range(0, 4);
                    Vector2Int n = p + (dir == 0 ? Vector2Int.right : dir == 1 ? Vector2Int.left : dir == 2 ? Vector2Int.up : Vector2Int.down);
                    if (n.x < 1 || n.y < 1 || n.x > s.Width - 2 || n.y > s.Height - 2 || noDig.Contains(n)) continue;
                    p = n;
                    layout.Set(p.x, p.y, DungeonCell.Floor);
                }
            }

            // 6) Entry: the westernmost room.
            int entryRoom = 0;
            for (int i = 1; i < layout.Rooms.Count; i++)
            {
                if (layout.Rooms[i].center.x < layout.Rooms[entryRoom].center.x) entryRoom = i;
            }
            layout.EntryRoomIndex = entryRoom;
            layout.Entry = DungeonFloorLayout.Center(layout.Rooms[entryRoom]);

            // 7) Flood fill: drop unreachable floor, verify the goal is reachable.
            int[] dist = null;
            layout.Distances(layout.Entry, ref dist);
            for (int y = 0; y < s.Height; y++)
            for (int x = 0; x < s.Width; x++)
            {
                if (layout.IsFloor(x, y) && dist[x + y * s.Width] < 0) layout.Set(x, y, DungeonCell.Wall);
            }

            if (!boss)
            {
                int far = -1, farDist = -1;
                for (int i = 0; i < layout.Rooms.Count; i++)
                {
                    if (i == entryRoom) continue;
                    Vector2Int c = DungeonFloorLayout.Center(layout.Rooms[i]);
                    int d = dist[c.x + c.y * s.Width];
                    if (d > farDist) { farDist = d; far = i; }
                }
                if (far < 0 || farDist <= 0) return null;
                layout.ExitRoomIndex = far;
                layout.Exit = DungeonFloorLayout.Center(layout.Rooms[far]);
            }
            else
            {
                if (dist[layout.BossSpawn.x + layout.BossSpawn.y * s.Width] < 0) return null;
                if (dist[layout.Exit.x + layout.Exit.y * s.Width] < 0) return null;
            }

            // 8) Spawn points for #22.
            PlaceEnemySpawns(layout, s, rng, dist);
            PlaceLootSpawns(layout, s, rng, dist);
            return layout;
        }

        private static List<int> BuildRegion(DungeonFloorLayout layout, DungeonGenSettings s, DungeonRng rng, RectInt r)
        {
            bool canSplitX = r.width >= s.MinLeafWidth * 2;
            bool canSplitY = r.height >= s.MinLeafHeight * 2;
            // Stop early now and then on mid-sized regions so room sizes vary.
            bool stop = (!canSplitX && !canSplitY)
                || (r.width < s.MinLeafWidth * 3 && r.height < s.MinLeafHeight * 3 && rng.Chance(20));
            if (stop)
            {
                var single = new List<int>(1) { AddRoom(layout, s, rng, r) };
                return single;
            }

            bool splitX;
            if (canSplitX && !canSplitY) splitX = true;
            else if (!canSplitX) splitX = false;
            else if (r.width > r.height * 5 / 4) splitX = true;
            else if (r.height > r.width * 5 / 4) splitX = false;
            else splitX = rng.Chance(50);

            RectInt a, b;
            if (splitX)
            {
                int cut = rng.Range(r.xMin + s.MinLeafWidth, r.xMax - s.MinLeafWidth + 1);
                a = new RectInt(r.x, r.y, cut - r.x, r.height);
                b = new RectInt(cut, r.y, r.xMax - cut, r.height);
            }
            else
            {
                int cut = rng.Range(r.yMin + s.MinLeafHeight, r.yMax - s.MinLeafHeight + 1);
                a = new RectInt(r.x, r.y, r.width, cut - r.y);
                b = new RectInt(r.x, cut, r.width, r.yMax - cut);
            }

            List<int> left = BuildRegion(layout, s, rng, a);
            List<int> right = BuildRegion(layout, s, rng, b);

            // Join the two halves through their closest pair of rooms: the BSP tree becomes a spanning tree.
            int bestA = left[0], bestB = right[0], best = int.MaxValue;
            for (int i = 0; i < left.Count; i++)
            for (int j = 0; j < right.Count; j++)
            {
                Vector2Int ca = DungeonFloorLayout.Center(layout.Rooms[left[i]]);
                Vector2Int cb = DungeonFloorLayout.Center(layout.Rooms[right[j]]);
                int d = (ca - cb).sqrMagnitude;
                if (d < best) { best = d; bestA = left[i]; bestB = right[j]; }
            }
            CarveCorridor(layout, s, rng, DungeonFloorLayout.Center(layout.Rooms[bestA]), DungeonFloorLayout.Center(layout.Rooms[bestB]));

            left.AddRange(right);
            return left;
        }

        private static int AddRoom(DungeonFloorLayout layout, DungeonGenSettings s, DungeonRng rng, RectInt leaf)
        {
            int availW = Math.Max(1, leaf.width - 2);
            int availH = Math.Max(1, leaf.height - 2);
            int w = rng.Range(Math.Min(s.MinRoomWidth, availW), availW + 1);
            int h = rng.Range(Math.Min(s.MinRoomHeight, availH), availH + 1);
            int x = rng.Range(leaf.x + 1, leaf.x + 1 + availW - w + 1);
            int y = rng.Range(leaf.y + 1, leaf.y + 1 + availH - h + 1);
            var room = new RectInt(x, y, w, h);
            layout.Rooms.Add(room);
            Carve(layout, room);
            return layout.Rooms.Count - 1;
        }

        private static void Carve(DungeonFloorLayout layout, RectInt r)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                if (x >= 1 && y >= 1 && x <= layout.Width - 2 && y <= layout.Height - 2) layout.Set(x, y, DungeonCell.Floor);
            }
        }

        /// <summary>L-shaped corridor of <see cref="DungeonGenSettings.CorridorWidth"/> between two cells.</summary>
        private static void CarveCorridor(DungeonFloorLayout layout, DungeonGenSettings s, DungeonRng rng, Vector2Int from, Vector2Int to, bool? horizontalLast = null)
        {
            bool horizontalFirst = horizontalLast.HasValue ? !horizontalLast.Value : rng.Chance(50);
            Vector2Int corner = horizontalFirst ? new Vector2Int(to.x, from.y) : new Vector2Int(from.x, to.y);
            CarveLine(layout, s, from, corner);
            CarveLine(layout, s, corner, to);
        }

        private static void CarveLine(DungeonFloorLayout layout, DungeonGenSettings s, Vector2Int a, Vector2Int b)
        {
            int dx = Math.Sign(b.x - a.x), dy = Math.Sign(b.y - a.y);
            Vector2Int p = a;
            while (true)
            {
                Carve(layout, new RectInt(p.x, p.y, s.CorridorWidth, s.CorridorWidth));
                if (p == b) break;
                p += new Vector2Int(dx, dy);
            }
        }

        private static int NearestRoom(DungeonFloorLayout layout, int room, int skip, bool secondNearest)
        {
            Vector2Int c = DungeonFloorLayout.Center(layout.Rooms[room]);
            int first = -1, second = -1, d1 = int.MaxValue, d2 = int.MaxValue;
            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                if (i == room || i == skip) continue;
                int d = (DungeonFloorLayout.Center(layout.Rooms[i]) - c).sqrMagnitude;
                if (d < d1) { second = first; d2 = d1; first = i; d1 = d; }
                else if (d < d2) { second = i; d2 = d; }
            }
            return secondNearest && second >= 0 ? second : first;
        }

        private static int NearestRoomTo(DungeonFloorLayout layout, Vector2Int cell)
        {
            int best = 0, bestD = int.MaxValue;
            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                int d = (DungeonFloorLayout.Center(layout.Rooms[i]) - cell).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        private static void PlaceEnemySpawns(DungeonFloorLayout layout, DungeonGenSettings s, DungeonRng rng, int[] dist)
        {
            int wanted = s.EnemiesOnFirstFloor + layout.FloorNumber - 1;
            var candidates = new List<int>(layout.Rooms.Count);
            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                if (i != layout.EntryRoomIndex) candidates.Add(i);
            }
            if (candidates.Count == 0) return;

            for (int tries = 0; tries < wanted * 20 && layout.EnemySpawns.Count < wanted; tries++)
            {
                RectInt room = layout.Rooms[candidates[rng.Range(0, candidates.Count)]];
                var c = new Vector2Int(rng.Range(room.xMin, room.xMax), rng.Range(room.yMin, room.yMax));
                if (!IsGoodSpot(layout, c, dist, s.SafeRadius)) continue;
                if (Manhattan(c, layout.Exit) < 3) continue;
                if (layout.IsBossFloor && layout.BossArena.Contains(c)) continue;
                layout.EnemySpawns.Add(c);
            }
        }

        private static void PlaceLootSpawns(DungeonFloorLayout layout, DungeonGenSettings s, DungeonRng rng, int[] dist)
        {
            // Farthest rooms first: exploring off the main route pays.
            var order = new List<int>(layout.Rooms.Count);
            for (int i = 0; i < layout.Rooms.Count; i++)
            {
                if (i != layout.EntryRoomIndex) order.Add(i);
            }
            order.Sort((a, b) =>
            {
                Vector2Int ca = DungeonFloorLayout.Center(layout.Rooms[a]), cb = DungeonFloorLayout.Center(layout.Rooms[b]);
                int cmp = dist[cb.x + cb.y * layout.Width].CompareTo(dist[ca.x + ca.y * layout.Width]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });

            for (int k = 0; k < order.Count && layout.LootSpawns.Count < s.LootPerFloor; k++)
            {
                RectInt room = layout.Rooms[order[k]];
                for (int tries = 0; tries < 12; tries++)
                {
                    var c = new Vector2Int(rng.Range(room.xMin, room.xMax), rng.Range(room.yMin, room.yMax));
                    if (!IsGoodSpot(layout, c, dist, 2) || c == layout.Exit || layout.EnemySpawns.Contains(c)) continue;
                    layout.LootSpawns.Add(c);
                    break;
                }
            }
        }

        private static bool IsGoodSpot(DungeonFloorLayout layout, Vector2Int c, int[] dist, int minDistFromEntry)
        {
            if (!layout.IsFloor(c.x, c.y)) return false;
            int d = dist[c.x + c.y * layout.Width];
            if (d < minDistFromEntry) return false;   // also rejects unreachable (-1)
            return !layout.EnemySpawns.Contains(c) && !layout.LootSpawns.Contains(c);
        }

        private static int Manhattan(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
    }
}
