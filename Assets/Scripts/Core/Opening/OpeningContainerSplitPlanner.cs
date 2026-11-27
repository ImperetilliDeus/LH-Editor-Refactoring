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

    // Splits the openings of the container as it was when the drag started onto the two walls that replace it and
    // its neighbour. Fails when the combined or source line is too short, the split sits within the minimum length
    // of an end or inside an opening, or no opening ends up on the dragged side.
    public static bool TryPartitionForRepartition(
        Vector3 sourceStart,
        Vector3 sourceEnd,
        IReadOnlyList<OpeningData> sourceOpenings,
        Vector3 combinedStart,
        Vector3 combinedEnd,
        Vector3 splitPoint,
        bool draggingStart,
        float minimumSegmentLength,
        List<OpeningData> leftOpenings,
        List<OpeningData> rightOpenings)
    {
        Vector3 combinedDirection = combinedEnd - combinedStart;
        combinedDirection.y = 0f;
        float combinedLength = combinedDirection.magnitude;
        if (combinedLength <= minimumSegmentLength)
        {
            return false;
        }

        combinedDirection /= combinedLength;
        float splitDistance = Vector3.Dot(splitPoint - combinedStart, combinedDirection);
        if (splitDistance <= minimumSegmentLength || splitDistance >= combinedLength - minimumSegmentLength)
        {
            return false;
        }

        Vector3 sourceDirection = sourceEnd - sourceStart;
        sourceDirection.y = 0f;
        float sourceLength = sourceDirection.magnitude;
        if (sourceLength <= minimumSegmentLength)
        {
            return false;
        }

        sourceDirection /= sourceLength;

        bool movedOpeningAcrossSplit = false;
        for (int i = 0; i < sourceOpenings.Count; i++)
        {
            OpeningData openingSnapshot = sourceOpenings[i];
            Vector3 openingWorldPoint = sourceStart + sourceDirection * openingSnapshot.centerDistance;
            float openingDistance = Vector3.Dot(openingWorldPoint - combinedStart, combinedDirection);
            if (LinearSpan.Covers(splitDistance, openingDistance, openingSnapshot.width, 0.0001f))
            {
                return false;
            }

            OpeningData nextSnapshot = openingSnapshot;
            if (openingDistance < splitDistance)
            {
                nextSnapshot.centerDistance = openingDistance;
                leftOpenings.Add(nextSnapshot);
                movedOpeningAcrossSplit |= draggingStart;
                continue;
            }

            nextSnapshot.centerDistance = openingDistance - splitDistance;
            rightOpenings.Add(nextSnapshot);
            movedOpeningAcrossSplit |= !draggingStart;
        }

        return movedOpeningAcrossSplit;
    }

    // The two lines that replace a container and the plain wall next to its dragged outer end. The far end of the
    // neighbour and the other outer end of the container keep their vertex ids and flags.
    public static OpeningRepartitionSpans ResolveRepartitionSpans(
        OpeningContainerData container,
        bool draggingStart,
        Vector3 splitPoint,
        Vector3 adjacentOuterPoint,
        int adjacentOuterVertexId,
        bool suppressAdjacentOuterHandle,
        bool adjacentOuterSplitPoint)
    {
        if (draggingStart)
        {
            return new OpeningRepartitionSpans
            {
                leftStart = adjacentOuterPoint,
                leftEnd = splitPoint,
                rightStart = splitPoint,
                rightEnd = container.WallEnd,
                leftStartVertexId = adjacentOuterVertexId,
                rightEndVertexId = container.OuterEndVertexId,
                suppressLeftStartHandle = suppressAdjacentOuterHandle,
                suppressRightEndHandle = container.SuppressOuterEndHandle,
                leftStartSplitPoint = adjacentOuterSplitPoint,
                rightEndSplitPoint = container.OuterEndSplitPoint,
            };
        }

        return new OpeningRepartitionSpans
        {
            leftStart = container.WallStart,
            leftEnd = splitPoint,
            rightStart = splitPoint,
            rightEnd = adjacentOuterPoint,
            leftStartVertexId = container.OuterStartVertexId,
            rightEndVertexId = adjacentOuterVertexId,
            suppressLeftStartHandle = container.SuppressOuterStartHandle,
            suppressRightEndHandle = suppressAdjacentOuterHandle,
            leftStartSplitPoint = container.OuterStartSplitPoint,
            rightEndSplitPoint = adjacentOuterSplitPoint,
        };
    }

    // Keeps a dragged outer split point at least clearance away from the far end and outside every opening.
    // Returns false when the vertex is neither outer end; with no openings the point is left as it is.
    public static bool TryConstrainOuterSplitPoint(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> openings,
        int draggedVertexId,
        Vector3 desiredPoint,
        float clearance,
        out Vector3 constrainedPoint)
    {
        constrainedPoint = desiredPoint;
        bool draggingStart = draggedVertexId == container.OuterStartVertexId;
        if (!draggingStart && draggedVertexId != container.OuterEndVertexId)
        {
            return false;
        }

        if (openings.Count == 0)
        {
            return true;
        }

        if (!SegmentXZ.TryPushFromAnchorToMinimumLength(
                desiredPoint,
                draggingStart ? container.WallEnd : container.WallStart,
                draggingStart ? container.WallStart - container.WallEnd : container.WallEnd - container.WallStart,
                clearance,
                out constrainedPoint))
        {
            constrainedPoint = desiredPoint;
        }

        Vector3 wallDirection = container.WallDirection;
        float desiredDistance = Vector3.Dot(constrainedPoint - container.WallStart, wallDirection);
        desiredDistance = PushOutsideOpeningRun(desiredDistance, openings, clearance);

        Vector3 result = container.WallStart + wallDirection * desiredDistance;
        result.y = desiredPoint.y;
        constrainedPoint = result;
        return true;
    }

    // Openings closer together than twice the clearance leave no room for the point between them, so it is pushed
    // out of the whole run of such openings, to whichever end of the run is nearer. A distance covered by no
    // opening is returned unchanged; the order of the list does not matter.
    private static float PushOutsideOpeningRun(float distance, IReadOnlyList<OpeningData> openings, float clearance)
    {
        float runStart = 0f;
        float runEnd = 0f;
        bool covered = false;
        for (int i = 0; i < openings.Count; i++)
        {
            if (LinearSpan.Covers(distance, openings[i].centerDistance, openings[i].width, clearance))
            {
                GetClearedSpan(openings[i], clearance, out runStart, out runEnd);
                covered = true;
                break;
            }
        }

        if (!covered)
        {
            return distance;
        }

        bool grown = true;
        while (grown)
        {
            grown = false;
            for (int i = 0; i < openings.Count; i++)
            {
                GetClearedSpan(openings[i], clearance, out float spanStart, out float spanEnd);
                if (spanStart > runEnd || spanEnd < runStart || (spanStart >= runStart && spanEnd <= runEnd))
                {
                    continue;
                }

                runStart = Mathf.Min(runStart, spanStart);
                runEnd = Mathf.Max(runEnd, spanEnd);
                grown = true;
            }
        }

        return distance - runStart < runEnd - distance ? runStart : runEnd;
    }

    private static void GetClearedSpan(OpeningData opening, float clearance, out float spanStart, out float spanEnd)
    {
        float halfWidth = opening.width * 0.5f;
        spanStart = opening.centerDistance - halfWidth - clearance;
        spanEnd = opening.centerDistance + halfWidth + clearance;
    }
}
