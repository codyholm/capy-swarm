using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Arc-length utilities for sampling a polyline trail in world space.
///
/// Path convention in this codebase: index 0 is the most recent point (leader position),
/// and increasing indices go further back in time.
///
/// The cumulative distance buffer stores distance from path[0] to path[i] along the polyline.
/// </summary>
public static class TrailArcLength
{
    public static void BuildCumulativeDistances(IReadOnlyList<Vector2> path, float[] cumulativeDistances, int count)
    {
        if (path == null || cumulativeDistances == null) return;
        if (count <= 0) return;

        cumulativeDistances[0] = 0f;
        for (int i = 1; i < count; i++)
        {
            cumulativeDistances[i] = cumulativeDistances[i - 1] + Vector2.Distance(path[i - 1], path[i]);
        }
    }

    public static Vector2 SampleAtDistance(IReadOnlyList<Vector2> path, float[] cumulativeDistances, int count, float distanceBackPx)
    {
        if (path == null || cumulativeDistances == null || count <= 0)
            return Vector2.zero;

        if (count == 1)
            return path[0];

        if (distanceBackPx <= 0f)
            return path[0];

        float total = cumulativeDistances[count - 1];
        if (total <= 0.001f)
            return path[count - 1];

        if (distanceBackPx >= total)
            return path[count - 1];

        // Binary search for first index where cumulative distance >= requested.
        int lo = 1;
        int hi = count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (cumulativeDistances[mid] < distanceBackPx)
                lo = mid + 1;
            else
                hi = mid;
        }

        int iIdx = lo;
        float prev = cumulativeDistances[iIdx - 1];
        float next = cumulativeDistances[iIdx];
        float denom = next - prev;
        if (denom <= 0.001f)
            return path[iIdx];

        float t = (distanceBackPx - prev) / denom;
        return Vector2.Lerp(path[iIdx - 1], path[iIdx], t);
    }
}
