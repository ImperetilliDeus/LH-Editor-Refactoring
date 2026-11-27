using System.Collections.Generic;
using UnityEngine;

// One wall piece of a wall line cut around its openings: a solid piece before an opening, the hidden piece
// that spans an opening, or the piece after the last opening. Only the line's outer ends carry vertex ids.
public struct OpeningWallSegmentPlan
{
    public Vector3 start;
    public Vector3 end;
    public int startVertexId;
    public int endVertexId;
    public bool suppressStartHandle;
    public bool suppressEndHandle;
    public bool startSplitPoint;
    public bool endSplitPoint;
    public bool isOpeningSpan;

    // Index into the sorted opening list for an opening span; -1 for solid pieces.
    public int openingIndex;
}

// Splits a wall line into segments around openings sorted by centerDistance. The rebuild keeps every piece
// (the scene side drops pieces that are too short); the drag preview rejects any layout it cannot match.
public static class OpeningSegmentPlanner
{
    private const float LineStartEpsilon = 0.001f;
    private const float OverlapTolerance = 0.0001f;

    public static void PlanRebuild(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> sortedOpenings,
        List<OpeningWallSegmentPlan> output)
    {
        output.Clear();
        int openingCount = sortedOpenings != null ? sortedOpenings.Count : 0;
        if (openingCount == 0)
        {
            output.Add(new OpeningWallSegmentPlan
            {
                start = container.WallStart,
                end = container.WallEnd,
                startVertexId = container.OuterStartVertexId,
                endVertexId = container.OuterEndVertexId,
                suppressStartHandle = container.SuppressOuterStartHandle,
                suppressEndHandle = container.SuppressOuterEndHandle,
                startSplitPoint = container.OuterStartSplitPoint,
                endSplitPoint = container.OuterEndSplitPoint,
                openingIndex = -1,
            });
            return;
        }

        Vector3 startPoint = container.WallStart;
        Vector3 direction = container.WallDirection;
        float currentDistance = 0f;
        for (int i = 0; i < openingCount; i++)
        {
            ResolveOpeningSpan(sortedOpenings[i], out float openingStartDistance, out float openingEndDistance);
            output.Add(BuildPieceBefore(container, startPoint, direction, currentDistance, openingStartDistance));
            output.Add(BuildOpeningSpan(startPoint, direction, openingStartDistance, openingEndDistance, i));
            currentDistance = openingEndDistance;
        }

        output.Add(BuildPieceAfter(container, startPoint, direction, currentDistance));
    }

    // Fails when openings overlap or are not wider than the minimum, or when any piece would be shorter than it.
    // There is no special case for a line without openings: it becomes one "after" piece.
    public static bool TryPlanPreview(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> sortedOpenings,
        float minimumSegmentLength,
        List<OpeningWallSegmentPlan> output)
    {
        if (sortedOpenings == null || output == null)
        {
            return false;
        }

        output.Clear();
        Vector3 startPoint = container.WallStart;
        Vector3 direction = container.WallDirection;
        float currentDistance = 0f;
        for (int i = 0; i < sortedOpenings.Count; i++)
        {
            ResolveOpeningSpan(sortedOpenings[i], out float openingStartDistance, out float openingEndDistance);
            if (openingStartDistance < currentDistance - OverlapTolerance ||
                openingEndDistance <= openingStartDistance + minimumSegmentLength)
            {
                return false;
            }

            if (!TryAdd(output, BuildPieceBefore(container, startPoint, direction, currentDistance, openingStartDistance), minimumSegmentLength) ||
                !TryAdd(output, BuildOpeningSpan(startPoint, direction, openingStartDistance, openingEndDistance, i), minimumSegmentLength))
            {
                return false;
            }

            currentDistance = openingEndDistance;
        }

        return TryAdd(output, BuildPieceAfter(container, startPoint, direction, currentDistance), minimumSegmentLength);
    }

    // An opening a split point drag has carried past the wall end lies wholly outside the wall; it keeps its place
    // until the drag ends and is left out of the segments.
    public static bool LiesOutsideWall(OpeningData opening, float wallLength)
    {
        float halfWidth = opening.width * 0.5f;
        return opening.centerDistance + halfWidth <= 0f || opening.centerDistance - halfWidth >= wallLength;
    }

    private static void ResolveOpeningSpan(OpeningData opening, out float startDistance, out float endDistance)
    {
        float halfWidth = opening.width * 0.5f;
        startDistance = opening.centerDistance - halfWidth;
        endDistance = opening.centerDistance + halfWidth;
    }

    private static OpeningWallSegmentPlan BuildPieceBefore(
        OpeningContainerData container,
        Vector3 startPoint,
        Vector3 direction,
        float currentDistance,
        float openingStartDistance)
    {
        bool atLineStart = currentDistance <= LineStartEpsilon;
        return new OpeningWallSegmentPlan
        {
            start = startPoint + direction * currentDistance,
            end = startPoint + direction * openingStartDistance,
            startVertexId = atLineStart ? container.OuterStartVertexId : 0,
            endVertexId = 0,
            suppressStartHandle = !atLineStart || container.SuppressOuterStartHandle,
            suppressEndHandle = true,
            startSplitPoint = atLineStart && container.OuterStartSplitPoint,
            endSplitPoint = false,
            openingIndex = -1,
        };
    }

    private static OpeningWallSegmentPlan BuildOpeningSpan(
        Vector3 startPoint,
        Vector3 direction,
        float openingStartDistance,
        float openingEndDistance,
        int openingIndex)
    {
        return new OpeningWallSegmentPlan
        {
            start = startPoint + direction * openingStartDistance,
            end = startPoint + direction * openingEndDistance,
            suppressStartHandle = true,
            suppressEndHandle = true,
            isOpeningSpan = true,
            openingIndex = openingIndex,
        };
    }

    private static OpeningWallSegmentPlan BuildPieceAfter(
        OpeningContainerData container,
        Vector3 startPoint,
        Vector3 direction,
        float currentDistance)
    {
        return new OpeningWallSegmentPlan
        {
            start = startPoint + direction * currentDistance,
            end = container.WallEnd,
            startVertexId = 0,
            endVertexId = container.OuterEndVertexId,
            suppressStartHandle = true,
            suppressEndHandle = container.SuppressOuterEndHandle,
            startSplitPoint = false,
            endSplitPoint = container.OuterEndSplitPoint,
            openingIndex = -1,
        };
    }

    private static bool TryAdd(List<OpeningWallSegmentPlan> output, OpeningWallSegmentPlan segment, float minimumSegmentLength)
    {
        Vector3 delta = segment.end - segment.start;
        delta.y = 0f;
        if (delta.magnitude < minimumSegmentLength)
        {
            return false;
        }

        output.Add(segment);
        return true;
    }
}
