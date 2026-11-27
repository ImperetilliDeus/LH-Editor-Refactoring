using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the backend rules for dragging wall vertices and opening container ends; the same file also runs in
// core/LH.Core.Tests.
public class WallDragRulesTests
{
    private const float Tolerance = 1e-4f;
    private const float MinimumWall = 0.1f;
    private const float PlaneHeight = 2f;

    private static LinearChainElementData MakeElement(
        int startId,
        int endId,
        Vector3 startPoint,
        Vector3 endPoint,
        bool isContainer = false,
        bool startSplit = false,
        bool endSplit = false)
    {
        return new LinearChainElementData
        {
            startVertexId = startId,
            endVertexId = endId,
            startPoint = startPoint,
            endPoint = endPoint,
            isContainer = isContainer,
            startSplitPoint = startSplit,
            endSplitPoint = endSplit
        };
    }

    // Line 0 -> 10 on X, outer ids 11/12, start split point only.
    private static OpeningContainerData MakeContainer()
    {
        OpeningContainerData container = default;
        container.Initialize(Vector3.zero, new Vector3(10f, 0f, 0f), 0.2f, 3f, 1.5f, 11, 12, false, false, true, false);
        return container;
    }

    private static void AssertPoint(Vector3 actual, float x, float y, float z)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(actual.y, Is.EqualTo(y).Within(Tolerance));
        Assert.That(actual.z, Is.EqualTo(z).Within(Tolerance));
    }

    // PointXZ

    [Test]
    public void IsFinite_AcceptsOrdinaryPoint()
    {
        Assert.That(PointXZ.IsFinite(new Vector3(1f, -2f, 3f)), Is.True);
    }

    [Test]
    public void IsFinite_RejectsNaNAndInfinityInAnyComponent()
    {
        Assert.That(PointXZ.IsFinite(new Vector3(float.NaN, 0f, 0f)), Is.False);
        Assert.That(PointXZ.IsFinite(new Vector3(0f, float.NaN, 0f)), Is.False);
        Assert.That(PointXZ.IsFinite(new Vector3(0f, 0f, float.NaN)), Is.False);
        Assert.That(PointXZ.IsFinite(new Vector3(float.PositiveInfinity, 0f, 0f)), Is.False);
        Assert.That(PointXZ.IsFinite(new Vector3(0f, float.NegativeInfinity, 0f)), Is.False);
        Assert.That(PointXZ.IsFinite(new Vector3(0f, 0f, float.PositiveInfinity)), Is.False);
    }

    [Test]
    public void DistanceSqr_UsesXAndZOnly()
    {
        float distance = PointXZ.DistanceSqr(new Vector3(1f, 100f, 2f), new Vector3(4f, -50f, 6f));

        Assert.That(distance, Is.EqualTo(25f).Within(Tolerance));
    }

    [Test]
    public void DistanceSqr_IsZeroForSameXZ()
    {
        Assert.That(PointXZ.DistanceSqr(new Vector3(3f, 0f, 3f), new Vector3(3f, 9f, 3f)), Is.EqualTo(0f).Within(Tolerance));
    }

    // SegmentXZ.ConstrainToInterior

    [Test]
    public void ConstrainToInterior_ProjectsInteriorPointOntoSegmentAtPlaneHeight()
    {
        Vector3 result = SegmentXZ.ConstrainToInterior(
            new Vector3(5f, 7f, 3f), Vector3.zero, new Vector3(10f, 0f, 0f), 1f, PlaneHeight);

        AssertPoint(result, 5f, PlaneHeight, 0f);
    }

    [Test]
    public void ConstrainToInterior_ClampsPointBeforeStart()
    {
        Vector3 result = SegmentXZ.ConstrainToInterior(
            new Vector3(0.2f, 0f, 1f), Vector3.zero, new Vector3(10f, 0f, 0f), 1f, PlaneHeight);

        AssertPoint(result, 1f, PlaneHeight, 0f);
    }

    [Test]
    public void ConstrainToInterior_ClampsPointPastEnd()
    {
        Vector3 result = SegmentXZ.ConstrainToInterior(
            new Vector3(14f, 0f, 1f), Vector3.zero, new Vector3(10f, 0f, 0f), 1f, PlaneHeight);

        AssertPoint(result, 9f, PlaneHeight, 0f);
    }

    [Test]
    public void ConstrainToInterior_UsesMidpointWhenMinimumDistanceExceedsHalfLength()
    {
        Vector3 result = SegmentXZ.ConstrainToInterior(
            new Vector3(1f, 0f, 0f), Vector3.zero, new Vector3(10f, 0f, 0f), 8f, PlaneHeight);

        AssertPoint(result, 5f, PlaneHeight, 0f);
    }

    [Test]
    public void ConstrainToInterior_ReturnsStartForDegenerateSegment()
    {
        Vector3 start = new Vector3(3f, 1f, 4f);

        Vector3 result = SegmentXZ.ConstrainToInterior(new Vector3(9f, 0f, 9f), start, start, 1f, PlaneHeight);

        AssertPoint(result, 3f, PlaneHeight, 4f);
    }

    // LinearChainElementData

    [Test]
    public void ElementData_ContainsVertexId_MatchesEitherEndOnly()
    {
        LinearChainElementData element = MakeElement(1, 2, Vector3.zero, Vector3.right);

        Assert.That(element.ContainsVertexId(1), Is.True);
        Assert.That(element.ContainsVertexId(2), Is.True);
        Assert.That(element.ContainsVertexId(3), Is.False);
    }

    [Test]
    public void ElementData_GetOppositeVertexId_ReturnsOtherEndOrZero()
    {
        LinearChainElementData element = MakeElement(1, 2, Vector3.zero, Vector3.right);

        Assert.That(element.GetOppositeVertexId(1), Is.EqualTo(2));
        Assert.That(element.GetOppositeVertexId(2), Is.EqualTo(1));
        Assert.That(element.GetOppositeVertexId(3), Is.EqualTo(0));
    }

    [Test]
    public void ElementData_GetPointForVertex_ReturnsEndPointOrZero()
    {
        LinearChainElementData element = MakeElement(1, 2, new Vector3(1f, 0f, 2f), new Vector3(5f, 0f, 6f));

        AssertPoint(element.GetPointForVertex(1), 1f, 0f, 2f);
        AssertPoint(element.GetPointForVertex(2), 5f, 0f, 6f);
        Assert.That(element.GetPointForVertex(3), Is.EqualTo(Vector3.zero));
    }

    [Test]
    public void ElementData_IsSplitPointVertex_RequiresMatchingFlag()
    {
        LinearChainElementData element = MakeElement(1, 2, Vector3.zero, Vector3.right, true, true, false);

        Assert.That(element.IsSplitPointVertex(1), Is.True);
        Assert.That(element.IsSplitPointVertex(2), Is.False);
        Assert.That(element.IsSplitPointVertex(3), Is.False);
    }

    // LinearSplitChainPlanner

    [Test]
    public void ResolvePrimarySplitDragIndex_PrefersContainerWithSplitFlagAtVertex()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f)),
            MakeElement(2, 3, new Vector3(4f, 0f, 0f), new Vector3(9f, 0f, 0f), true, true, false)
        };

        Assert.That(LinearSplitChainPlanner.ResolvePrimarySplitDragIndex(2, elements), Is.EqualTo(1));
    }

    [Test]
    public void ResolvePrimarySplitDragIndex_FallsBackToFirstElementContainingVertex()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f)),
            MakeElement(2, 3, new Vector3(4f, 0f, 0f), new Vector3(9f, 0f, 0f), true, false, true)
        };

        Assert.That(LinearSplitChainPlanner.ResolvePrimarySplitDragIndex(2, elements), Is.EqualTo(0));
    }

    [Test]
    public void ResolvePrimarySplitDragIndex_ReturnsMinusOneWhenNoElementHasVertex()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f))
        };

        Assert.That(LinearSplitChainPlanner.ResolvePrimarySplitDragIndex(9, elements), Is.EqualTo(-1));
        Assert.That(LinearSplitChainPlanner.ResolvePrimarySplitDragIndex(1, new List<LinearChainElementData>()), Is.EqualTo(-1));
    }

    [Test]
    public void TryGetSplitPointDragSegment_CollinearWallsGiveTheirUnion()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f)),
            MakeElement(2, 3, new Vector3(4f, 0f, 0f), new Vector3(9f, 0f, 0f))
        };

        bool ok = LinearSplitChainPlanner.TryGetSplitPointDragSegment(
            2, elements, MinimumWall, PlaneHeight, out Vector3 segmentStart, out Vector3 segmentEnd);

        Assert.That(ok, Is.True);
        AssertPoint(segmentStart, 0f, PlaneHeight, 0f);
        AssertPoint(segmentEnd, 9f, PlaneHeight, 0f);
    }

    [Test]
    public void TryGetSplitPointDragSegment_IgnoresNonCollinearElement()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f)),
            MakeElement(2, 3, new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 3f))
        };

        bool ok = LinearSplitChainPlanner.TryGetSplitPointDragSegment(
            2, elements, MinimumWall, PlaneHeight, out Vector3 segmentStart, out Vector3 segmentEnd);

        Assert.That(ok, Is.True);
        AssertPoint(segmentStart, 0f, PlaneHeight, 0f);
        AssertPoint(segmentEnd, 4f, PlaneHeight, 0f);
    }

    [Test]
    public void TryGetSplitPointDragSegment_CountsReversedElementDirection()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f)),
            MakeElement(3, 2, new Vector3(9f, 0f, 0f), new Vector3(4f, 0f, 0f))
        };

        bool ok = LinearSplitChainPlanner.TryGetSplitPointDragSegment(
            2, elements, MinimumWall, PlaneHeight, out Vector3 segmentStart, out Vector3 segmentEnd);

        Assert.That(ok, Is.True);
        AssertPoint(segmentStart, 0f, PlaneHeight, 0f);
        AssertPoint(segmentEnd, 9f, PlaneHeight, 0f);
    }

    [Test]
    public void TryGetSplitPointDragSegment_FailsWhenPrimaryElementIsTooShort()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(0.05f, 0f, 0f)),
            MakeElement(2, 3, new Vector3(0.05f, 0f, 0f), new Vector3(9f, 0f, 0f))
        };

        bool ok = LinearSplitChainPlanner.TryGetSplitPointDragSegment(
            2, elements, MinimumWall, PlaneHeight, out Vector3 segmentStart, out Vector3 segmentEnd);

        Assert.That(ok, Is.False);
        Assert.That(segmentStart, Is.EqualTo(Vector3.zero));
        Assert.That(segmentEnd, Is.EqualTo(Vector3.zero));
    }

    [Test]
    public void TryGetSplitPointDragSegment_FailsWhenVertexIsMissing()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(4f, 0f, 0f))
        };

        Assert.That(
            LinearSplitChainPlanner.TryGetSplitPointDragSegment(9, elements, MinimumWall, PlaneHeight, out _, out _),
            Is.False);
    }

    [Test]
    public void TryGetSplitPointDragSegment_FailsWhenCoveredRangeIsTooShort()
    {
        var elements = new List<LinearChainElementData>
        {
            MakeElement(1, 2, Vector3.zero, new Vector3(0.15f, 0f, 0f))
        };

        Assert.That(
            LinearSplitChainPlanner.TryGetSplitPointDragSegment(2, elements, MinimumWall, PlaneHeight, out _, out _),
            Is.False);
    }

    [Test]
    public void TryResolveSpan_ForwardKeepsOrder()
    {
        LinearChainElementData element = MakeElement(1, 2, Vector3.zero, Vector3.right);

        bool ok = LinearSplitChainPlanner.TryResolveSpan(
            element, 1, 2, new Vector3(1f, 0f, 0f), new Vector3(2f, 0f, 0f), out Vector3 start, out Vector3 end);

        Assert.That(ok, Is.True);
        AssertPoint(start, 1f, 0f, 0f);
        AssertPoint(end, 2f, 0f, 0f);
    }

    [Test]
    public void TryResolveSpan_ReverseSwapsPoints()
    {
        LinearChainElementData element = MakeElement(1, 2, Vector3.zero, Vector3.right);

        bool ok = LinearSplitChainPlanner.TryResolveSpan(
            element, 2, 1, new Vector3(2f, 0f, 0f), new Vector3(1f, 0f, 0f), out Vector3 start, out Vector3 end);

        Assert.That(ok, Is.True);
        AssertPoint(start, 1f, 0f, 0f);
        AssertPoint(end, 2f, 0f, 0f);
    }

    [Test]
    public void TryResolveSpan_MismatchReturnsFalseAndZeroPoints()
    {
        LinearChainElementData element = MakeElement(1, 2, Vector3.zero, Vector3.right);

        bool ok = LinearSplitChainPlanner.TryResolveSpan(
            element, 1, 3, new Vector3(1f, 0f, 0f), new Vector3(2f, 0f, 0f), out Vector3 start, out Vector3 end);

        Assert.That(ok, Is.False);
        Assert.That(start, Is.EqualTo(Vector3.zero));
        Assert.That(end, Is.EqualTo(Vector3.zero));
    }

    [Test]
    public void MoveVertex_MovesStartEnd()
    {
        LinearChainElementData element = MakeElement(1, 2, new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f));
        Vector3 moved = new Vector3(7f, 0f, 7f);

        LinearSplitChainPlanner.MoveVertex(element, 1, moved, out Vector3 start, out Vector3 end);
        AssertPoint(start, 7f, 0f, 7f);
        AssertPoint(end, 4f, 0f, 0f);

        LinearSplitChainPlanner.MoveVertex(element, 2, moved, out start, out end);
        AssertPoint(start, 0f, 0f, 0f);
        AssertPoint(end, 7f, 0f, 7f);
    }

    [Test]
    public void MoveVertex_MovesBothEndsWhenTheyShareTheVertexId()
    {
        LinearChainElementData element = MakeElement(5, 5, new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f));

        LinearSplitChainPlanner.MoveVertex(element, 5, new Vector3(1f, 0f, 1f), out Vector3 start, out Vector3 end);

        AssertPoint(start, 1f, 0f, 1f);
        AssertPoint(end, 1f, 0f, 1f);
    }

    [Test]
    public void MoveVertex_LeavesSpanUnchangedForUnrelatedVertex()
    {
        LinearChainElementData element = MakeElement(1, 2, new Vector3(0f, 0f, 0f), new Vector3(4f, 0f, 0f));

        LinearSplitChainPlanner.MoveVertex(element, 9, new Vector3(7f, 0f, 7f), out Vector3 start, out Vector3 end);

        AssertPoint(start, 0f, 0f, 0f);
        AssertPoint(end, 4f, 0f, 0f);
    }

    // OpeningContainerEndpointDrag

    [Test]
    public void TryGetSpan_ReturnsPlaneHeightSpanAndDirection()
    {
        bool ok = OpeningContainerEndpointDrag.TryGetSpan(
            new Vector3(0f, 5f, 0f), new Vector3(4f, -3f, 0f), PlaneHeight, MinimumWall,
            out Vector3 spanStart, out Vector3 spanEnd, out Vector3 direction);

        Assert.That(ok, Is.True);
        AssertPoint(spanStart, 0f, PlaneHeight, 0f);
        AssertPoint(spanEnd, 4f, PlaneHeight, 0f);
        AssertPoint(direction, 1f, 0f, 0f);
    }

    [Test]
    public void TryGetSpan_FailsWhenShorterThanMinimumWallLength()
    {
        bool ok = OpeningContainerEndpointDrag.TryGetSpan(
            Vector3.zero, new Vector3(0.05f, 0f, 0f), PlaneHeight, MinimumWall, out _, out _, out _);

        Assert.That(ok, Is.False);
    }

    [Test]
    public void DraggedLength_MeasuresFromTheFixedEndIgnoringY()
    {
        Vector3 spanStart = Vector3.zero;
        Vector3 spanEnd = new Vector3(10f, 0f, 0f);

        float draggingStart = OpeningContainerEndpointDrag.DraggedLength(spanStart, spanEnd, true, new Vector3(7f, 50f, 4f));
        float draggingEnd = OpeningContainerEndpointDrag.DraggedLength(spanStart, spanEnd, false, new Vector3(3f, -50f, 4f));

        Assert.That(draggingStart, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(draggingEnd, Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void TryResolveDraggedSpan_DraggingStartMovesStartAndKeepsEnd()
    {
        bool ok = OpeningContainerEndpointDrag.TryResolveDraggedSpan(
            Vector3.zero, new Vector3(10f, 0f, 0f), true, new Vector3(6f, 0f, 0f), MinimumWall, 1f,
            out Vector3 newStart, out Vector3 newEnd);

        Assert.That(ok, Is.True);
        AssertPoint(newStart, 6f, 0f, 0f);
        AssertPoint(newEnd, 10f, 0f, 0f);
    }

    [Test]
    public void TryResolveDraggedSpan_DraggingEndMovesEndAndKeepsStart()
    {
        bool ok = OpeningContainerEndpointDrag.TryResolveDraggedSpan(
            Vector3.zero, new Vector3(10f, 0f, 0f), false, new Vector3(6f, 0f, 0f), MinimumWall, 1f,
            out Vector3 newStart, out Vector3 newEnd);

        Assert.That(ok, Is.True);
        AssertPoint(newStart, 0f, 0f, 0f);
        AssertPoint(newEnd, 6f, 0f, 0f);
    }

    [Test]
    public void TryResolveDraggedSpan_PushesDraggedStartOutToMinimumContainerLength()
    {
        bool ok = OpeningContainerEndpointDrag.TryResolveDraggedSpan(
            Vector3.zero, new Vector3(10f, 0f, 0f), true, new Vector3(9.7f, 0f, 0f), MinimumWall, 1f,
            out Vector3 newStart, out Vector3 newEnd);

        Assert.That(ok, Is.True);
        AssertPoint(newStart, 9f, 0f, 0f);
        AssertPoint(newEnd, 10f, 0f, 0f);
    }

    [Test]
    public void TryResolveDraggedSpan_PushesDraggedEndOutToMinimumContainerLength()
    {
        bool ok = OpeningContainerEndpointDrag.TryResolveDraggedSpan(
            Vector3.zero, new Vector3(10f, 0f, 0f), false, new Vector3(0.3f, 0f, 0f), MinimumWall, 1f,
            out Vector3 newStart, out Vector3 newEnd);

        Assert.That(ok, Is.True);
        AssertPoint(newStart, 0f, 0f, 0f);
        AssertPoint(newEnd, 1f, 0f, 0f);
    }

    [Test]
    public void TryResolveDraggedSpan_RejectsBelowMinimumWallLengthAndKeepsSpan()
    {
        bool ok = OpeningContainerEndpointDrag.TryResolveDraggedSpan(
            Vector3.zero, new Vector3(10f, 0f, 0f), true, new Vector3(9.95f, 0f, 0f), MinimumWall, 1f,
            out Vector3 newStart, out Vector3 newEnd);

        Assert.That(ok, Is.False);
        AssertPoint(newStart, 0f, 0f, 0f);
        AssertPoint(newEnd, 10f, 0f, 0f);
    }

    [Test]
    public void MinimumLengthForOpenings_WithoutOpeningsOnlyNeedsMinimumWallLength()
    {
        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthForOpenings(new OpeningData[0], 10f, true, MinimumWall),
            Is.EqualTo(MinimumWall).Within(Tolerance));
        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthForOpenings(null, 10f, false, MinimumWall),
            Is.EqualTo(MinimumWall).Within(Tolerance));
    }

    [Test]
    public void MinimumLengthForOpenings_DraggedEndStopsPastTheLastOpening()
    {
        var openings = new[] { MakeOpening(2f, 1f), MakeOpening(5f, 2f) };

        float length = OpeningContainerEndpointDrag.MinimumLengthForOpenings(openings, 10f, false, MinimumWall);

        Assert.That(length, Is.EqualTo(6.1f).Within(Tolerance));
    }

    [Test]
    public void MinimumLengthForOpenings_DraggedStartStopsBeforeTheFirstOpening()
    {
        var openings = new[] { MakeOpening(5f, 2f), MakeOpening(2f, 1f) };

        // The opening at 2 starts at 1.5, which is 8.5 from the fixed end at 10.
        float length = OpeningContainerEndpointDrag.MinimumLengthForOpenings(openings, 10f, true, MinimumWall);

        Assert.That(length, Is.EqualTo(8.6f).Within(Tolerance));
    }

    [Test]
    public void MinimumLengthToHoldOpenings_AddsAWallAroundEveryOpening()
    {
        var openings = new[] { MakeOpening(8f, 1f), MakeOpening(2f, 2f) };

        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthToHoldOpenings(openings, MinimumWall),
            Is.EqualTo(3.3f).Within(Tolerance));
        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthToHoldOpenings(null, MinimumWall),
            Is.EqualTo(MinimumWall).Within(Tolerance));
    }

    [Test]
    public void MinimumLengthToHoldOpeningsPast_LeavesOutTheOpeningsTheSplitPointPassed()
    {
        var openings = new[] { MakeOpening(8f, 1f), MakeOpening(2f, 2f) };

        // Dragging the start to 5 passes the opening at 2; dragging the end to 5 passes the one at 8.
        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthToHoldOpeningsPast(openings, 5f, true, MinimumWall),
            Is.EqualTo(1.2f).Within(Tolerance));
        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthToHoldOpeningsPast(openings, 5f, false, MinimumWall),
            Is.EqualTo(2.2f).Within(Tolerance));
        Assert.That(
            OpeningContainerEndpointDrag.MinimumLengthToHoldOpeningsPast(openings, 9f, true, MinimumWall),
            Is.EqualTo(MinimumWall).Within(Tolerance));
    }

    private static OpeningData MakeOpening(float centerDistance, float width)
    {
        return new OpeningData { centerDistance = centerDistance, width = width };
    }

    [Test]
    public void ContinuesThroughOppositeSplitPoint_ChecksTheOtherEndFlag()
    {
        OpeningContainerData container = MakeContainer();

        Assert.That(OpeningContainerEndpointDrag.ContinuesThroughOppositeSplitPoint(container, 11), Is.False);
        Assert.That(OpeningContainerEndpointDrag.ContinuesThroughOppositeSplitPoint(container, 12), Is.True);
    }

    [Test]
    public void ContinuesThroughOppositeSplitPoint_RejectsUnknownOrNonPositiveVertex()
    {
        OpeningContainerData container = MakeContainer();

        Assert.That(OpeningContainerEndpointDrag.ContinuesThroughOppositeSplitPoint(container, 99), Is.False);
        Assert.That(OpeningContainerEndpointDrag.ContinuesThroughOppositeSplitPoint(container, 0), Is.False);
        Assert.That(OpeningContainerEndpointDrag.ContinuesThroughOppositeSplitPoint(container, -1), Is.False);
    }

    [Test]
    public void IsDraggingOuterSplitPoint_ChecksTheDraggedEndFlag()
    {
        OpeningContainerData container = MakeContainer();

        Assert.That(OpeningContainerEndpointDrag.IsDraggingOuterSplitPoint(container, 11), Is.True);
        Assert.That(OpeningContainerEndpointDrag.IsDraggingOuterSplitPoint(container, 12), Is.False);
        Assert.That(OpeningContainerEndpointDrag.IsDraggingOuterSplitPoint(container, 99), Is.False);
    }

    [Test]
    public void PreferredSelectionDistance_DraggedOuterEndsSnapToContainerEnds()
    {
        OpeningContainerData container = MakeContainer();
        Vector3 released = new Vector3(4f, 0f, 3f);

        Assert.That(OpeningContainerEndpointDrag.PreferredSelectionDistance(container, 11, released), Is.EqualTo(0f).Within(Tolerance));
        Assert.That(OpeningContainerEndpointDrag.PreferredSelectionDistance(container, 12, released), Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void PreferredSelectionDistance_InnerVertexUsesClampedProjection()
    {
        OpeningContainerData container = MakeContainer();

        Assert.That(OpeningContainerEndpointDrag.PreferredSelectionDistance(container, 50, new Vector3(4f, 0f, 3f)), Is.EqualTo(4f).Within(Tolerance));
        Assert.That(OpeningContainerEndpointDrag.PreferredSelectionDistance(container, 50, new Vector3(-3f, 0f, 1f)), Is.EqualTo(0f).Within(Tolerance));
        Assert.That(OpeningContainerEndpointDrag.PreferredSelectionDistance(container, 50, new Vector3(15f, 0f, 1f)), Is.EqualTo(10f).Within(Tolerance));
    }
}
