using System.Collections.Generic;
using UnityEngine;

namespace ProjectFrontier.World
{
    /// <summary>
    /// Moves a point a given distance along a waypoint path, carrying leftover distance past each waypoint (#39 logic LOD).
    /// Off-screen villagers tick a few times a second with a large step; carrying the remainder means they cover the same
    /// ground as the per-frame walker and reach their schedule spot no later, so schedules stay correct.
    /// </summary>
    public static class PathStepper
    {
        /// <summary>
        /// Advances <paramref name="pos"/> by up to <paramref name="distance"/> along <paramref name="waypoints"/> from
        /// <paramref name="index"/>. A waypoint counts as reached within <paramref name="waypointTolerance"/> (the final one
        /// within <paramref name="arrivalTolerance"/>, and then <paramref name="pos"/> snaps onto it).
        /// Returns true once the final waypoint is reached (<paramref name="index"/> == Count). Never allocates.
        /// </summary>
        public static bool Advance(List<Vector2> waypoints, ref int index, ref Vector2 pos, float distance,
            float waypointTolerance, float arrivalTolerance)
        {
            if (waypoints == null) return true;
            int count = waypoints.Count;
            while (index < count)
            {
                bool isFinal = index == count - 1;
                Vector2 target = waypoints[index];
                Vector2 to = target - pos;
                float d = to.magnitude;
                float tol = isFinal ? arrivalTolerance : waypointTolerance;
                if (d <= tol)
                {
                    index++;
                    if (isFinal)
                    {
                        pos = target;
                        return true;
                    }
                    continue;
                }
                if (distance <= 0f) return false;
                float step = distance < d ? distance : d;
                pos += to * (step / d);
                distance -= step;
            }
            return true;
        }
    }
}
