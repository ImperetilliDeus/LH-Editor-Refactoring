using System;
using System.Collections.Generic;
using UnityEngine;

// The rules that tie wall ends together through vertex ids (HandleManager's registry): wall ends with the same
// id form one vertex group whose handle sits at their average, a new end takes the id of a group close enough,
// and a dragged group released near another one takes over that group's id.
public static class WallVertexGraph
{
    // Closest item within the threshold by XZ distance; on equal distance the later item wins.
    public static T FindClosest<T>(IReadOnlyList<T> items, Func<T, Vector3> pointOf, Vector3 point, float thresholdSqr, T exclude)
        where T : class
    {
        T found = null;
        float closestSqr = thresholdSqr;
        for (int i = 0; i < items.Count; i++)
        {
            T item = items[i];
            if (item == null || ReferenceEquals(item, exclude))
            {
                continue;
            }

            float distanceSqr = PointXZ.DistanceSqr(pointOf(item), point);
            if (distanceSqr > closestSqr)
            {
                continue;
            }

            closestSqr = distanceSqr;
            found = item;
        }

        return found;
    }

    // The lowest id from nextId up that is not in use; nextId moves past it.
    public static int AllocateId(Func<int, bool> isUsed, ref int nextId)
    {
        while (isUsed(nextId))
        {
            nextId++;
        }

        return nextId++;
    }

    // Ids for a wall's ends: a visible end without an id takes the nearest group's id (findNearest returns 0 or less
    // when none is close enough) or a new one; the end never shares the start's id.
    public static void ResolveEndpointIds(
        int startId,
        int endId,
        bool suppressStart,
        bool suppressEnd,
        Func<int> findNearestStart,
        Func<int> findNearestEnd,
        Func<int> allocate,
        out int resolvedStart,
        out int resolvedEnd)
    {
        resolvedStart = startId;
        resolvedEnd = endId;
        if (!suppressStart && resolvedStart <= 0)
        {
            resolvedStart = findNearestStart();
            if (resolvedStart <= 0)
            {
                resolvedStart = allocate();
            }
        }

        if (!suppressEnd && resolvedEnd <= 0)
        {
            resolvedEnd = findNearestEnd();
            if (resolvedEnd <= 0 || resolvedEnd == resolvedStart)
            {
                resolvedEnd = allocate();
            }
        }
    }

    // Where a group's handle sits: the average of its finite end points, at the given plane height. False when no
    // point is finite.
    public static bool TryAveragePoint(IEnumerable<Vector3> points, float planeY, out Vector3 average)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (Vector3 point in points)
        {
            if (!PointXZ.IsFinite(point))
            {
                continue;
            }

            sum += point;
            count++;
        }

        average = count > 0 ? sum / count : Vector3.zero;
        average.y = planeY;
        return count > 0;
    }

    // A merge moves every reference to the released group's id onto the target's id.
    public static void Relabel(ref int startId, ref int endId, int oldId, int newId)
    {
        if (startId == oldId)
        {
            startId = newId;
        }

        if (endId == oldId)
        {
            endId = newId;
        }
    }
}
