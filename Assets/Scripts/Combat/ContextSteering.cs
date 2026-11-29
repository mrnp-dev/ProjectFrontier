using ProjectFrontier.Dungeon;
using UnityEngine;

namespace ProjectFrontier.Combat
{
    /// <summary>
    /// Context steering (#22): 12 directions each get an interest (toward the goal) and a danger (walls ahead, other
    /// enemies too close); the chosen direction is the best interest minus danger. Enemies flow around pillars and spread
    /// out instead of stacking. One shared instance is reused by every agent in turn, so it allocates nothing.
    /// Positions are floor-local (the <see cref="DungeonFloorLayout"/> grid).
    /// </summary>
    public sealed class ContextSteering
    {
        public const int Slots = 12;
        private static readonly Vector2[] Dirs = BuildDirs();

        private readonly float[] _interest = new float[Slots];
        private readonly float[] _danger = new float[Slots];

        public static Vector2 Direction(int slot) => Dirs[slot];

        public void Clear()
        {
            for (int i = 0; i < Slots; i++) { _interest[i] = 0f; _danger[i] = 0f; }
        }

        /// <summary>Wants to go toward <paramref name="dir"/> (need not be normalized).</summary>
        public void AddInterest(Vector2 dir, float weight)
        {
            float len = dir.magnitude;
            if (len < 1e-5f || weight <= 0f) return;
            dir /= len;
            for (int i = 0; i < Slots; i++)
            {
                float d = Vector2.Dot(Dirs[i], dir);
                // shaped so the side slots still score (lets agents slide around obstacles)
                float v = (d + 0.5f) / 1.5f * weight;
                if (v > _interest[i]) _interest[i] = v;
            }
        }

        /// <summary>Something to keep away from in direction <paramref name="dir"/> (e.g. a crowding neighbour).</summary>
        public void AddDanger(Vector2 dir, float weight)
        {
            float len = dir.magnitude;
            if (len < 1e-5f || weight <= 0f) return;
            dir /= len;
            for (int i = 0; i < Slots; i++)
            {
                float d = Vector2.Dot(Dirs[i], dir);
                if (d <= 0f) continue;
                float v = d * weight;
                if (v > _danger[i]) _danger[i] = v;
            }
        }

        /// <summary>Probes each direction against the floor grid at three distances; the closer the wall, the higher the danger.</summary>
        public void AddWallDanger(DungeonFloorLayout layout, Vector2 localPos, float probeDistance, float radius)
        {
            if (layout == null) return;
            for (int i = 0; i < Slots; i++)
            {
                Vector2 d = Dirs[i];
                float v = 0f;
                if (Blocked(layout, localPos + d * (radius + 0.15f))) v = 1f;
                else if (Blocked(layout, localPos + d * (radius + probeDistance * 0.5f))) v = 0.85f;
                else if (Blocked(layout, localPos + d * (radius + probeDistance))) v = 0.5f;
                if (v > _danger[i]) _danger[i] = v;
            }
        }

        private static bool Blocked(DungeonFloorLayout layout, Vector2 p) =>
            !layout.IsFloor(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));

        /// <summary>Best direction (unit length), or zero when nothing is worth moving for.</summary>
        public Vector2 Resolve()
        {
            int best = -1;
            float bestV = 0.02f;
            for (int i = 0; i < Slots; i++)
            {
                float v = _interest[i] - _danger[i];
                if (v > bestV) { bestV = v; best = i; }
            }
            return best >= 0 ? Dirs[best] : Vector2.zero;
        }

        public float InterestAt(int slot) => _interest[slot];
        public float DangerAt(int slot) => _danger[slot];

        private static Vector2[] BuildDirs()
        {
            var d = new Vector2[Slots];
            for (int i = 0; i < Slots; i++)
            {
                float a = i * Mathf.PI * 2f / Slots;
                d[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            return d;
        }
    }
}
