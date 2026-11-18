using System.Collections.Generic;
using UnityEngine;

internal static class OpeningContainerSplitPlanner
{
    public static bool TryGetSplitDistance(
        WallOpeningContainer container,
        Wall selectedSegment,
        float minimumWallSegmentLength,
        out float splitDistance)
    {
        Vector3 segmentMidpoint = (selectedSegment.Data.startPoint + selectedSegment.Data.endPoint) * 0.5f;
        splitDistance = Vector3.Dot(segmentMidpoint - container.WallStart, container.WallDirection);
        return IsValidSplitDistance(container, splitDistance, minimumWallSegmentLength);
    }

    public static bool TryGetSplitDistance(
        WallOpeningContainer container,
        Vector3 worldPoint,
        float minimumWallSegmentLength,
        out float splitDistance)
    {
        splitDistance = 0f;
        if (container == null)
        {
            return false;
        }

        splitDistance = Vector3.Dot(worldPoint - container.WallStart, container.WallDirection);
        return IsValidSplitDistance(container, splitDistance, minimumWallSegmentLength);
    }

    public static bool IsValidSplitDistance(
        WallOpeningContainer container,
        float splitDistance,
        float minimumWallSegmentLength)
    {
        if (container == null)
        {
            return false;
        }

        return LinearSpan.IsInterior(splitDistance, container.WallLength, minimumWallSegmentLength);
    }

    public static bool SplitDistanceOverlapsOpeningSpan(
        IReadOnlyList<WallOpening> openings,
        float splitDistance)
    {
        const float splitEpsilon = 0.0001f;
        for (int i = 0; i < openings.Count; i++)
        {
            WallOpening opening = openings[i];
            if (opening == null)
            {
                continue;
            }

            if (LinearSpan.Covers(splitDistance, opening.CenterDistance, opening.Width, splitEpsilon))
            {
                return true;
            }
        }

        return false;
    }

    public static void PartitionOpeningsForSplit(
        IReadOnlyList<WallOpening> openings,
        float splitDistance,
        List<OpeningStateSnapshot> leftOpenings,
        List<OpeningStateSnapshot> rightOpenings)
    {
        for (int i = 0; i < openings.Count; i++)
        {
            WallOpening opening = openings[i];
            if (opening == null)
            {
                continue;
            }

            OpeningStateSnapshot snapshot = new OpeningStateSnapshot
            {
                type = opening.Type,
                doorTypeKey = opening.DoorTypeKey,
                windowTypeKey = opening.WindowTypeKey,
                doorOpensRight = opening.DoorOpensRight,
                doorVerticalFlip = opening.DoorVerticalFlip,
                facingMode = opening.FacingMode,
                centerDistance = opening.CenterDistance,
                width = opening.Width,
                height = opening.Height,
                depth = opening.Depth,
                bottomY = opening.BottomY,
            };

            if (opening.CenterDistance < splitDistance)
            {
                leftOpenings.Add(snapshot);
                continue;
            }

            snapshot.centerDistance -= splitDistance;
            rightOpenings.Add(snapshot);
        }
    }
}
