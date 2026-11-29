using UnityEngine;

namespace ProjectFrontier.Dungeon
{
    /// <summary>
    /// Wall collision for the player against a <see cref="DungeonFloorLayout"/> (#21). The player's body is a kinematic
    /// Rigidbody2D that physics never pushes, so it is kept out of wall tiles here: an axis-aligned box (at the feet)
    /// moved one axis at a time and stopped flush against the first wall. Pure arithmetic on the tile grid: no physics
    /// queries, no allocations. Positions are in floor-local units (cell (x, y) spans [x, x+1) x [y, y+1)).
    /// </summary>
    public static class DungeonGridCollision
    {
        private const float Skin = 0.001f;
        private const float MaxStep = 0.45f;

        /// <summary>Moves a box centred at <paramref name="pos"/> by <paramref name="delta"/>, sliding along walls.</summary>
        public static Vector2 Move(DungeonFloorLayout layout, Vector2 pos, Vector2 delta, Vector2 halfExtents)
        {
            if (layout == null) return pos + delta;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)) / MaxStep));
            Vector2 step = delta / steps;
            for (int i = 0; i < steps; i++)
            {
                pos.x = MoveAxis(layout, pos, step.x, halfExtents, xAxis: true);
                pos.y = MoveAxis(layout, pos, step.y, halfExtents, xAxis: false);
            }
            return pos;
        }

        /// <summary>Does a box centred at (cx, cy) touch any wall (or the outside of the floor)?</summary>
        public static bool Overlaps(DungeonFloorLayout layout, float cx, float cy, Vector2 he)
        {
            int x0 = Mathf.FloorToInt(cx - he.x), x1 = Mathf.FloorToInt(cx + he.x - Skin);
            int y0 = Mathf.FloorToInt(cy - he.y), y1 = Mathf.FloorToInt(cy + he.y - Skin);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                if (!layout.IsFloor(x, y)) return true;
            }
            return false;
        }

        private static float MoveAxis(DungeonFloorLayout layout, Vector2 pos, float d, Vector2 he, bool xAxis)
        {
            float from = xAxis ? pos.x : pos.y;
            if (d == 0f) return from;
            float to = from + d;
            if (!(xAxis ? Overlaps(layout, to, pos.y, he) : Overlaps(layout, pos.x, to, he))) return to;

            float h = xAxis ? he.x : he.y;
            // Stop flush against the wall cell the leading edge entered.
            float flush = d > 0f
                ? Mathf.Floor(to + h) - h - Skin
                : Mathf.Floor(to - h) + 1f + h + Skin;
            if ((d > 0f && flush < from) || (d < 0f && flush > from)) return from;   // never move backwards
            bool blocked = xAxis ? Overlaps(layout, flush, pos.y, he) : Overlaps(layout, pos.x, flush, he);
            return blocked ? from : flush;
        }
    }

    /// <summary>Camera anchor range for a floor: keeps the view on the map, centres it when the map is smaller than the view.</summary>
    public static class DungeonCameraBounds
    {
        public static void Axis(float origin, float size, float halfView, out float min, out float max)
        {
            if (size <= halfView * 2f)
            {
                min = max = origin + size * 0.5f;
                return;
            }
            min = origin + halfView;
            max = origin + size - halfView;
        }
    }
}
