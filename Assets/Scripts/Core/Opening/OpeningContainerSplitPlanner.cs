using System.Collections.Generic;
using UnityEngine;

// Where a wall line that holds openings can be split, and which openings end up on each side.
public static class OpeningContainerSplitPlanner
{
    // Distance along the wall line of the point's projection.
    public static bool TryGetSplitDistance(
        OpeningContainerData container,
        Vector3 worldPoint,
        float minimumWallSegmentLength,
        out float splitDistance)
    {
        splitDistance = Vector3.Dot(worldPoint - container.WallStart, container.WallDirection);
        return IsValidSplitDistance(container, splitDistance, minimumWallSegmentLength);
    }

    public static bool IsValidSplitDistance(
        OpeningContainerData container,
        float splitDistance,
        float minimumWallSegmentLength)
    {
        return LinearSpan.IsInterior(splitDistance, container.WallLength, minimumWallSegmentLength);
    }

    public static bool SplitDistanceOverlapsOpeningSpan(
        IReadOnlyList<OpeningData> openings,
        float splitDistance)
    {
        const float splitEpsilon = 0.0001f;
        for (int i = 0; i < openings.Count; i++)
        {
            if (LinearSpan.Covers(splitDistance, openings[i].centerDistance, openings[i].width, splitEpsilon))
            {
                return true;
            }
        }

        return false;
    }

    // Right-side openings get centerDistance measured from the split point.
    public static void PartitionOpeningsForSplit(
        IReadOnlyList<OpeningData> openings,
        float splitDistance,
        List<OpeningData> leftOpenings,
        List<OpeningData> rightOpenings)
    {
        for (int i = 0; i < openings.Count; i++)
        {
            OpeningData opening = openings[i];
            if (opening.centerDistance < splitDistance)
            {
                leftOpenings.Add(opening);
                continue;
            }

            opening.centerDistance -= splitDistance;
            rightOpenings.Add(opening);
        }
    }
}
