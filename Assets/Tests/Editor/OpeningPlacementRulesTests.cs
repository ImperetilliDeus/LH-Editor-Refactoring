using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the backend rules for splitting, sizing and facing openings; the same file also runs in core/LH.Core.Tests.
public class OpeningPlacementRulesTests
{
    private const float Tolerance = 1e-4f;
    private const float MinimumSegment = 0.1f;

    // Line 0 -> 10 on X, thickness 0.2, height 3 (bottom 0, top 3), outer ids 11/12, start handle hidden,
    // end split point only.
    private static OpeningContainerData MakeContainer()
    {
        OpeningContainerData container = default;
        container.Initialize(Vector3.zero, new Vector3(10f, 0f, 0f), 0.2f, 3f, 1.5f, 11, 12, true, false, false, true);
        return container;
    }

    private static OpeningData MakeOpening(float centerDistance, float width)
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Window, string.Empty, "W001", false, false, centerDistance, width, 1f, 0.2f, 1f);
        return opening;
    }

    private static OpeningSizeDefinition MakeDefinition(string profileKey, bool useParametric, Vector3 referenceSize)
    {
        OpeningSizeDefinition definition = default;
        definition.parametricProfileKey = profileKey;
        definition.useParametricModel = useParametric;
        definition.referenceSize = referenceSize;
        return definition;
    }

    private static bool Partition(
        IReadOnlyList<OpeningData> openings,
        float splitX,
        bool draggingStart,
        List<OpeningData> left,
        List<OpeningData> right,
        float combinedStartX = 0f,
        float combinedEndX = 10f)
    {
        return OpeningContainerSplitPlanner.TryPartitionForRepartition(
            Vector3.zero,
            new Vector3(10f, 0f, 0f),
            openings,
            new Vector3(combinedStartX, 0f, 0f),
            new Vector3(combinedEndX, 0f, 0f),
            new Vector3(splitX, 0f, 0f),
            draggingStart,
            MinimumSegment,
            left,
            right);
    }

    [Test]
    public void TryPartitionForRepartition_AssignsOpeningsToSidesAndRemeasuresRightFromSplit()
    {
        var left = new List<OpeningData>();
        var right = new List<OpeningData>();

        bool ok = Partition(new List<OpeningData> { MakeOpening(3f, 1f), MakeOpening(7f, 1f) }, 5f, false, left, right);

        Assert.That(ok, Is.True);
        Assert.That(left, Has.Count.EqualTo(1));
        Assert.That(right, Has.Count.EqualTo(1));
        Assert.That(left[0].centerDistance, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(right[0].centerDistance, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void TryPartitionForRepartition_MeasuresFromCombinedStartWhenSourceStartsLater()
    {
        var left = new List<OpeningData>();
        var right = new List<OpeningData>();

        // Source line 0 -> 10 inside a combined line that starts 2 units earlier.
        bool ok = Partition(new List<OpeningData> { MakeOpening(3f, 1f) }, 8f, true, left, right, -2f, 10f);

        Assert.That(ok, Is.True);
        Assert.That(left, Has.Count.EqualTo(1));
        Assert.That(left[0].centerDistance, Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void TryPartitionForRepartition_ReturnsFalseWhenSplitIsInsideAnOpening()
    {
        var left = new List<OpeningData>();
        var right = new List<OpeningData>();

        bool ok = Partition(new List<OpeningData> { MakeOpening(5f, 2f) }, 5.3f, false, left, right);

        Assert.That(ok, Is.False);
    }

    [Test]
    public void TryPartitionForRepartition_ReturnsFalseWhenSplitIsTooCloseToAnEnd()
    {
        var left = new List<OpeningData>();
        var right = new List<OpeningData>();
        var openings = new List<OpeningData> { MakeOpening(5f, 1f) };

        Assert.That(Partition(openings, 0.05f, false, left, right), Is.False);
        Assert.That(Partition(openings, 9.95f, true, left, right), Is.False);
    }

    [Test]
    public void TryPartitionForRepartition_ReturnsFalseWhenCombinedLineIsTooShort()
    {
        var left = new List<OpeningData>();
        var right = new List<OpeningData>();

        bool ok = OpeningContainerSplitPlanner.TryPartitionForRepartition(
            Vector3.zero,
            new Vector3(10f, 0f, 0f),
            new List<OpeningData> { MakeOpening(5f, 1f) },
            Vector3.zero,
            new Vector3(0.05f, 0f, 0f),
            new Vector3(0.025f, 0f, 0f),
            false,
            MinimumSegment,
            left,
            right);

        Assert.That(ok, Is.False);
    }

    [Test]
    public void TryPartitionForRepartition_ReturnsFalseWhenNoOpeningMovesToDraggedSide()
    {
        var openings = new List<OpeningData> { MakeOpening(7f, 1f) };

        // The only opening is right of the split: dragging the start moves nothing, dragging the end does.
        bool draggingStart = Partition(openings, 5f, true, new List<OpeningData>(), new List<OpeningData>());
        bool draggingEnd = Partition(openings, 5f, false, new List<OpeningData>(), new List<OpeningData>());

        Assert.That(draggingStart, Is.False);
        Assert.That(draggingEnd, Is.True);
    }

    [Test]
    public void ResolveRepartitionSpans_DraggingStartTakesLeftStartFromNeighbourAndRightEndFromContainer()
    {
        OpeningContainerData container = MakeContainer();
        Vector3 split = new Vector3(4f, 0f, 0f);
        Vector3 adjacent = new Vector3(-3f, 0f, 0f);

        OpeningRepartitionSpans spans = OpeningContainerSplitPlanner.ResolveRepartitionSpans(
            container, true, split, adjacent, 77, true, false);

        Assert.That(spans.leftStart, Is.EqualTo(adjacent));
        Assert.That(spans.leftEnd, Is.EqualTo(split));
        Assert.That(spans.rightStart, Is.EqualTo(split));
        Assert.That(spans.rightEnd, Is.EqualTo(container.WallEnd));
        Assert.That(spans.leftStartVertexId, Is.EqualTo(77));
        Assert.That(spans.rightEndVertexId, Is.EqualTo(12));
        Assert.That(spans.suppressLeftStartHandle, Is.True);
        Assert.That(spans.suppressRightEndHandle, Is.False);
        Assert.That(spans.leftStartSplitPoint, Is.False);
        Assert.That(spans.rightEndSplitPoint, Is.True);
    }

    [Test]
    public void ResolveRepartitionSpans_DraggingEndTakesLeftStartFromContainerAndRightEndFromNeighbour()
    {
        OpeningContainerData container = MakeContainer();
        Vector3 split = new Vector3(6f, 0f, 0f);
        Vector3 adjacent = new Vector3(13f, 0f, 0f);

        OpeningRepartitionSpans spans = OpeningContainerSplitPlanner.ResolveRepartitionSpans(
            container, false, split, adjacent, 88, false, true);

        Assert.That(spans.leftStart, Is.EqualTo(container.WallStart));
        Assert.That(spans.leftEnd, Is.EqualTo(split));
        Assert.That(spans.rightStart, Is.EqualTo(split));
        Assert.That(spans.rightEnd, Is.EqualTo(adjacent));
        Assert.That(spans.leftStartVertexId, Is.EqualTo(11));
        Assert.That(spans.rightEndVertexId, Is.EqualTo(88));
        Assert.That(spans.suppressLeftStartHandle, Is.True);
        Assert.That(spans.suppressRightEndHandle, Is.False);
        Assert.That(spans.leftStartSplitPoint, Is.False);
        Assert.That(spans.rightEndSplitPoint, Is.True);
    }

    [Test]
    public void TryConstrainOuterSplitPoint_ReturnsFalseWhenVertexIsNotAnOuterEnd()
    {
        Vector3 desired = new Vector3(5f, 0f, 0f);

        bool ok = OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), new List<OpeningData> { MakeOpening(5f, 2f) }, 99, desired, 0.1f, out Vector3 point);

        Assert.That(ok, Is.False);
        Assert.That(point, Is.EqualTo(desired));
    }

    [Test]
    public void TryConstrainOuterSplitPoint_WithoutOpeningsLeavesThePointUnchanged()
    {
        Vector3 desired = new Vector3(9.95f, 0.7f, 0.3f);

        bool ok = OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), new List<OpeningData>(), 11, desired, 0.1f, out Vector3 point);

        Assert.That(ok, Is.True);
        Assert.That(point, Is.EqualTo(desired));
    }

    [Test]
    public void TryConstrainOuterSplitPoint_PushesPointOutOfAnOpeningSpan()
    {
        var openings = new List<OpeningData> { MakeOpening(5f, 2f) };

        // Span 4..6 widened by clearance 0.1 is 3.9..6.1; the nearer edge wins.
        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 11, new Vector3(5.2f, 0f, 0f), 0.1f, out Vector3 pushedRight);
        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 12, new Vector3(4.2f, 0f, 0f), 0.1f, out Vector3 pushedLeft);

        Assert.That(pushedRight.x, Is.EqualTo(6.1f).Within(Tolerance));
        Assert.That(pushedLeft.x, Is.EqualTo(3.9f).Within(Tolerance));
    }

    [Test]
    public void TryConstrainOuterSplitPoint_PushesPointOutOfTouchingOpeningsAsOneRun()
    {
        // 6..8 and 4..6 touch, so with clearance 0.1 they form one run 3.9..8.1 whatever their list order; pushing out
        // of only one of them would land inside the other.
        var openings = new List<OpeningData> { MakeOpening(7f, 2f), MakeOpening(5f, 2f) };

        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 11, new Vector3(5.8f, 0f, 0f), 0.1f, out Vector3 nearStart);
        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 11, new Vector3(6.5f, 0f, 0f), 0.1f, out Vector3 nearEnd);

        Assert.That(nearStart.x, Is.EqualTo(3.9f).Within(Tolerance));
        Assert.That(nearEnd.x, Is.EqualTo(8.1f).Within(Tolerance));
    }

    [Test]
    public void TryConstrainOuterSplitPoint_OpeningsWithRoomBetweenArePushedOneAtATime()
    {
        var openings = new List<OpeningData> { MakeOpening(7f, 2f), MakeOpening(3f, 2f) };

        // 2..4 and 6..8 leave room between them, so only the covering opening counts.
        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 11, new Vector3(3.8f, 0f, 0f), 0.1f, out Vector3 point);

        Assert.That(point.x, Is.EqualTo(4.1f).Within(Tolerance));
    }

    [Test]
    public void TryConstrainOuterSplitPoint_PushesPointAwayFromFarEndToClearance()
    {
        var openings = new List<OpeningData> { MakeOpening(2f, 1f) };

        // Dragging the start: the far end is WallEnd at 10.
        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 11, new Vector3(9.95f, 0f, 0f), 0.1f, out Vector3 fromStart);
        // Dragging the end: the far end is WallStart at 0.
        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 12, new Vector3(0.05f, 0f, 0f), 0.1f, out Vector3 fromEnd);

        Assert.That(fromStart.x, Is.EqualTo(9.9f).Within(Tolerance));
        Assert.That(fromEnd.x, Is.EqualTo(0.1f).Within(Tolerance));
    }

    [Test]
    public void TryConstrainOuterSplitPoint_KeepsYOfDesiredPointAndProjectsOntoTheWallLine()
    {
        var openings = new List<OpeningData> { MakeOpening(2f, 1f) };

        OpeningContainerSplitPlanner.TryConstrainOuterSplitPoint(
            MakeContainer(), openings, 11, new Vector3(7f, 0.7f, 0.4f), 0.1f, out Vector3 point);

        Assert.That(point.x, Is.EqualTo(7f).Within(Tolerance));
        Assert.That(point.y, Is.EqualTo(0.7f).Within(Tolerance));
        Assert.That(point.z, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void UsesReferenceSize_IsTrueForAListedParametricProfile()
    {
        OpeningSizeDefinition definition = MakeDefinition(
            ParametricOpeningProfileKeys.ApartmentVentWindow, true, new Vector3(2f, 1.5f, 0.2f));

        Assert.That(OpeningNewSizeRules.UsesReferenceSize(definition, 0.01f), Is.True);
    }

    [Test]
    public void UsesReferenceSize_IsFalseForOtherProfileNonParametricOrTinyReferenceSize()
    {
        Vector3 size = new Vector3(2f, 1.5f, 0.2f);

        Assert.That(OpeningNewSizeRules.UsesReferenceSize(MakeDefinition("SOME_OTHER_PROFILE", true, size), 0.01f), Is.False);
        Assert.That(OpeningNewSizeRules.UsesReferenceSize(
            MakeDefinition(ParametricOpeningProfileKeys.PantryDoubleSwing, false, size), 0.01f), Is.False);
        Assert.That(OpeningNewSizeRules.UsesReferenceSize(
            MakeDefinition(ParametricOpeningProfileKeys.PantryDoubleSwing, true, new Vector3(2f, 1.5f, 0.005f)), 0.01f), Is.False);
    }

    [Test]
    public void TryResolve_WithoutDefinitionUsesDefaultsAndClampsDepthToWallThickness()
    {
        bool ok = OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 2f, 0.5f, 0.1f, false, default, 0.01f,
            out float width, out float height, out float depth, out float bottomY);

        Assert.That(ok, Is.True);
        Assert.That(width, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(height, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(depth, Is.EqualTo(0.2f).Within(Tolerance));
        Assert.That(bottomY, Is.EqualTo(0.1f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_ReferenceSizeProfileReplacesDefaultsAndClampsDepthToWall()
    {
        OpeningSizeDefinition definition = MakeDefinition(
            ParametricOpeningProfileKeys.TripleSlidingPartition, true, new Vector3(2.4f, 1.8f, 0.5f));

        bool ok = OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 2f, 0.1f, 0.1f, true, definition, 0.01f,
            out float width, out float height, out float depth, out float bottomY);

        Assert.That(ok, Is.True);
        Assert.That(width, Is.EqualTo(2.4f).Within(Tolerance));
        Assert.That(height, Is.EqualTo(1.8f).Within(Tolerance));
        Assert.That(depth, Is.EqualTo(0.2f).Within(Tolerance));
        Assert.That(bottomY, Is.EqualTo(0.1f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_IvoryEntranceStartsAtItsReferenceSize()
    {
        OpeningSizeDefinition definition = MakeDefinition(
            ParametricOpeningProfileKeys.IvoryEntranceKeypad, true, new Vector3(0.95f, 1.5f, 0.1f));

        bool ok = OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 2f, 0.1f, 0.1f, true, definition, 0.01f,
            out float width, out float height, out float depth, out _);

        Assert.That(ok, Is.True);
        Assert.That(width, Is.EqualTo(0.95f).Within(Tolerance));
        Assert.That(height, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(depth, Is.EqualTo(0.1f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_NonReferenceProfileKeepsDefaultSizes()
    {
        OpeningSizeDefinition definition = MakeDefinition("SOME_OTHER_PROFILE", true, new Vector3(2.4f, 1.8f, 0.1f));

        OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 2f, 0.1f, 0.1f, true, definition, 0.01f,
            out float width, out float height, out float depth, out _);

        Assert.That(width, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(height, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(depth, Is.EqualTo(0.1f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_SizeLimitsClampWidthHeightAndDepth()
    {
        OpeningSizeDefinition definition = default;
        definition.sizeLimits = new OpeningSizeLimits(new Vector3(1.5f, 0f, 0f), new Vector3(0f, 1.2f, 0.15f));

        OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 2f, 0.5f, 0.1f, true, definition, 0.01f,
            out float width, out float height, out float depth, out _);

        Assert.That(width, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(height, Is.EqualTo(1.2f).Within(Tolerance));
        Assert.That(depth, Is.EqualTo(0.15f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_UseDefaultBottomOffsetReplacesTheCallerOffset()
    {
        OpeningSizeDefinition definition = default;
        definition.useDefaultBottomOffset = true;
        definition.defaultBottomOffset = 0.9f;

        OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 1f, 0.2f, 0.1f, true, definition, 0.01f,
            out _, out _, out _, out float bottomY);

        Assert.That(bottomY, Is.EqualTo(0.9f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_ClipsHeightToTheWallTop()
    {
        bool ok = OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 2.9f, 0.2f, 0.5f, false, default, 0.01f,
            out _, out float height, out _, out float bottomY);

        Assert.That(ok, Is.True);
        Assert.That(bottomY, Is.EqualTo(0.5f).Within(Tolerance));
        Assert.That(height, Is.EqualTo(2.5f).Within(Tolerance));
    }

    [Test]
    public void TryResolve_ReturnsFalseWhenNoHeightIsLeftUnderTheWallTop()
    {
        bool ok = OpeningNewSizeRules.TryResolve(
            MakeContainer(), 1f, 1f, 0.2f, 3f, false, default, 0.01f,
            out _, out float height, out _, out _);

        Assert.That(ok, Is.False);
        Assert.That(height, Is.LessThanOrEqualTo(0.01f));
    }

    // Wall 0 -> 10 on X: its right-hand side is -Z.
    private static IReadOnlyList<IReadOnlyList<Vector3>> MakeRoom(float zMin, float zMax)
    {
        var polygon = new List<Vector3>
        {
            new Vector3(2f, 0f, zMin),
            new Vector3(8f, 0f, zMin),
            new Vector3(8f, 0f, zMax),
            new Vector3(2f, 0f, zMax),
        };
        return new List<IReadOnlyList<Vector3>> { polygon };
    }

    [Test]
    public void ResolveFlipped_NormalAndFlippedIgnoreRooms()
    {
        var rightRoom = MakeRoom(-3f, -0.05f);

        Assert.That(OpeningFacing.ResolveFlipped(MakeContainer(), OpeningFacingMode.Normal, 5f, rightRoom), Is.False);
        Assert.That(OpeningFacing.ResolveFlipped(MakeContainer(), OpeningFacingMode.Flipped, 5f, rightRoom), Is.True);
        Assert.That(OpeningFacing.ResolveFlipped(MakeContainer(), OpeningFacingMode.Flipped, 5f, null), Is.True);
    }

    [Test]
    public void ResolveFlipped_AutoFlipsOnlyWhenTheRoomIsOnTheRightOfTheWall()
    {
        Assert.That(OpeningFacing.ResolveFlipped(MakeContainer(), OpeningFacingMode.Auto, 5f, MakeRoom(-3f, -0.05f)), Is.True);
        Assert.That(OpeningFacing.ResolveFlipped(MakeContainer(), OpeningFacingMode.Auto, 5f, MakeRoom(0.05f, 3f)), Is.False);
    }

    [Test]
    public void ResolveFlipped_AutoWithoutRoomsDoesNotFlip()
    {
        Assert.That(OpeningFacing.ResolveFlipped(MakeContainer(), OpeningFacingMode.Auto, 5f, null), Is.False);
        Assert.That(OpeningFacing.ResolveFlipped(
            MakeContainer(), OpeningFacingMode.Auto, 5f, new List<IReadOnlyList<Vector3>>()), Is.False);
    }

    [Test]
    public void MidpointDistanceAlong_MeasuresTheSegmentMidpointFromOriginAlongDirection()
    {
        float distance = SegmentXZ.MidpointDistanceAlong(
            new Vector3(2f, 0f, 1f),
            new Vector3(6f, 0f, 3f),
            new Vector3(1f, 0f, 0f),
            new Vector3(1f, 0f, 0f));

        // Midpoint (4, 0, 2) minus origin (1, 0, 0) projected on +X.
        Assert.That(distance, Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void MidpointDistanceAlong_IsNegativeBehindTheOrigin()
    {
        float distance = SegmentXZ.MidpointDistanceAlong(
            new Vector3(0f, 0f, 0f),
            new Vector3(2f, 0f, 0f),
            new Vector3(5f, 0f, 0f),
            new Vector3(1f, 0f, 0f));

        Assert.That(distance, Is.EqualTo(-4f).Within(Tolerance));
    }
}
