using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the LH.Core opening layout rules; the same file also runs in core/LH.Core.Tests.
public class OpeningLayoutRulesTests
{
    private const float Tolerance = 0.0001f;
    private const float SideWall = 0.1f;
    private const float MinSegment = 0.2f;

    private static OpeningContainerData MakeContainer(float length, float height = 3f, float center = 1.5f)
    {
        OpeningContainerData container = default;
        container.Initialize(Vector3.zero, new Vector3(length, 0f, 0f), 0.2f, height, center, 1, 2, false, false, false, false);
        return container;
    }

    private static OpeningData MakeOpening(float centerDistance, float width)
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Door, "DOOR", string.Empty, false, false, centerDistance, width, 2f, 0.2f, 0f);
        return opening;
    }

    private static OpeningSizeLimits MakeLimits(float minW, float maxW, float minH, float maxH)
    {
        return new OpeningSizeLimits(new Vector3(minW, minH, 0f), new Vector3(maxW, maxH, 0f));
    }

    [Test]
    public void OpeningDataInitialize_WindowClearsDoorKeyAndDoorFlags()
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Window, "DOOR", "WINDOW", true, true, 3f, 1.2f, 1.1f, 0.2f, 0.9f);

        Assert.That(opening.type, Is.EqualTo(OpeningPlacementType.Window));
        Assert.That(opening.doorTypeKey, Is.EqualTo(string.Empty));
        Assert.That(opening.windowTypeKey, Is.EqualTo("WINDOW"));
        Assert.That(opening.doorOpensRight, Is.False);
        Assert.That(opening.doorVerticalFlip, Is.False);
        Assert.That(opening.centerDistance, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(opening.width, Is.EqualTo(1.2f).Within(Tolerance));
        Assert.That(opening.height, Is.EqualTo(1.1f).Within(Tolerance));
        Assert.That(opening.depth, Is.EqualTo(0.2f).Within(Tolerance));
        Assert.That(opening.bottomY, Is.EqualTo(0.9f).Within(Tolerance));
    }

    [Test]
    public void OpeningDataInitialize_DoorClearsWindowKeyAndKeepsDoorFlags()
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Door, "DOOR", "WINDOW", true, true, 3f, 0.9f, 2f, 0.2f, 0f);

        Assert.That(opening.doorTypeKey, Is.EqualTo("DOOR"));
        Assert.That(opening.windowTypeKey, Is.EqualTo(string.Empty));
        Assert.That(opening.doorOpensRight, Is.True);
        Assert.That(opening.doorVerticalFlip, Is.True);
    }

    [Test]
    public void OpeningDataInitialize_NullKeysBecomeEmpty()
    {
        OpeningData door = default;
        door.Initialize(OpeningPlacementType.Door, null, null, false, false, 1f, 1f, 1f, 1f, 0f);
        OpeningData window = default;
        window.Initialize(OpeningPlacementType.Window, null, null, false, false, 1f, 1f, 1f, 1f, 0f);

        Assert.That(door.doorTypeKey, Is.EqualTo(string.Empty));
        Assert.That(door.windowTypeKey, Is.EqualTo(string.Empty));
        Assert.That(window.doorTypeKey, Is.EqualTo(string.Empty));
        Assert.That(window.windowTypeKey, Is.EqualTo(string.Empty));
    }

    [Test]
    public void OpeningDataInitialize_LeavesFacingModeUnchanged()
    {
        OpeningData opening = default;
        opening.facingMode = OpeningFacingMode.Flipped;
        opening.Initialize(OpeningPlacementType.Door, "DOOR", string.Empty, false, false, 1f, 1f, 1f, 1f, 0f);

        Assert.That(opening.facingMode, Is.EqualTo(OpeningFacingMode.Flipped));
    }

    [Test]
    public void OpeningDataSetters_DoorOnlyFieldsStayClearOnWindow()
    {
        OpeningData window = default;
        window.Initialize(OpeningPlacementType.Window, string.Empty, "WINDOW", false, false, 1f, 1f, 1f, 1f, 0f);

        window.SetDoorTypeKey("DOOR");
        window.SetDoorOpensRight(true);
        window.SetDoorVerticalFlip(true);

        Assert.That(window.doorTypeKey, Is.EqualTo(string.Empty));
        Assert.That(window.doorOpensRight, Is.False);
        Assert.That(window.doorVerticalFlip, Is.False);
    }

    [Test]
    public void OpeningDataSetters_WindowKeyStaysClearOnDoorAndNullBecomesEmpty()
    {
        OpeningData door = MakeOpening(1f, 1f);

        door.SetWindowTypeKey("WINDOW");
        Assert.That(door.windowTypeKey, Is.EqualTo(string.Empty));

        door.SetDoorTypeKey("OTHER");
        Assert.That(door.doorTypeKey, Is.EqualTo("OTHER"));
        door.SetDoorTypeKey(null);
        Assert.That(door.doorTypeKey, Is.EqualTo(string.Empty));

        door.SetDoorOpensRight(true);
        door.SetDoorVerticalFlip(true);
        Assert.That(door.doorOpensRight, Is.True);
        Assert.That(door.doorVerticalFlip, Is.True);
    }

    [Test]
    public void OpeningContainerDataInitialize_DerivesBottomAndTopFromCenterAndHeight()
    {
        OpeningContainerData container = MakeContainer(10f, 2f, 3f);

        Assert.That(container.WallBottomY, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(container.WallTopY, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(container.CenterY, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(container.WallHeight, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void OpeningContainerData_WallLengthAndDirectionIgnoreHeight()
    {
        OpeningContainerData container = default;
        container.Initialize(new Vector3(1f, 5f, 1f), new Vector3(4f, 9f, 5f), 0.2f, 3f, 1.5f, 0, 0, false, false, false, false);

        Assert.That(container.WallLength, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(container.WallDirection.x, Is.EqualTo(0.6f).Within(Tolerance));
        Assert.That(container.WallDirection.y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(container.WallDirection.z, Is.EqualTo(0.8f).Within(Tolerance));
        Assert.That(container.WallPlaneY, Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void OpeningContainerData_ZeroLengthWallDirectionIsForward()
    {
        OpeningContainerData container = default;
        container.Initialize(new Vector3(2f, 0f, 2f), new Vector3(2f, 3f, 2f), 0.2f, 3f, 1.5f, 0, 0, false, false, false, false);

        Assert.That(container.WallLength, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(container.WallDirection.x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(container.WallDirection.y, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(container.WallDirection.z, Is.EqualTo(1f).Within(Tolerance));
    }

    [Test]
    public void OpeningContainerData_SetWallHeightKeepingBottomMovesCenterAndTop()
    {
        OpeningContainerData container = MakeContainer(10f, 2f, 3f);

        container.SetWallHeightKeepingBottom(4f);

        Assert.That(container.WallBottomY, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(container.WallHeight, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(container.CenterY, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(container.WallTopY, Is.EqualTo(6f).Within(Tolerance));
    }

    [Test]
    public void OpeningContainerData_PersistentWallIdIsEmptyByDefaultAndForNull()
    {
        OpeningContainerData container = default;
        Assert.That(container.PersistentWallId, Is.EqualTo(string.Empty));

        container.SetPersistentWallId("wall-1");
        Assert.That(container.PersistentWallId, Is.EqualTo("wall-1"));

        container.SetPersistentWallId(null);
        Assert.That(container.PersistentWallId, Is.EqualTo(string.Empty));
    }

    [TestCase(0.5f, 1f)]
    [TestCase(2f, 2f)]
    [TestCase(5f, 3f)]
    public void OpeningSizeLimitsClampWidth_UsesMinAndMax(float value, float expected)
    {
        OpeningSizeLimits limits = new OpeningSizeLimits(new Vector3(1f, 0f, 0f), new Vector3(3f, 0f, 0f));

        Assert.That(limits.ClampWidth(value), Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void OpeningSizeLimits_ClampsEachAxisSeparately()
    {
        OpeningSizeLimits limits = new OpeningSizeLimits(new Vector3(1f, 2f, 3f), new Vector3(4f, 5f, 6f));

        Assert.That(limits.ClampWidth(10f), Is.EqualTo(4f).Within(Tolerance));
        Assert.That(limits.ClampHeight(0f), Is.EqualTo(2f).Within(Tolerance));
        Assert.That(limits.ClampDepth(4.5f), Is.EqualTo(4.5f).Within(Tolerance));
        Assert.That(limits.ClampDepth(10f), Is.EqualTo(6f).Within(Tolerance));
    }

    [TestCase(0f)]
    [TestCase(-1f)]
    public void OpeningSizeLimits_ZeroOrNegativeLimitMeansUnlimited(float limit)
    {
        OpeningSizeLimits limits = new OpeningSizeLimits(new Vector3(limit, limit, limit), new Vector3(limit, limit, limit));

        Assert.That(limits.ClampWidth(0.001f), Is.EqualTo(0.001f).Within(Tolerance));
        Assert.That(limits.ClampHeight(1000f), Is.EqualTo(1000f).Within(Tolerance));
        Assert.That(limits.ClampDepth(-5f), Is.EqualTo(-5f).Within(Tolerance));
    }

    [TestCase(0f, 1.1f)]
    [TestCase(5f, 5f)]
    [TestCase(20f, 8.9f)]
    public void ClampCenterDistance_KeepsOpeningInsideWallEnds(float desired, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);

        float result = OpeningLayoutService.ClampCenterDistance(container, null, -1, 2f, desired, SideWall);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [TestCase(4f, 2.9f)]
    [TestCase(6f, 7.1f)]
    public void ClampCenterDistance_NeighbourPushesOpeningAway(float desired, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(5f, 2f) };

        float result = OpeningLayoutService.ClampCenterDistance(container, openings, -1, 2f, desired, SideWall);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void ClampCenterDistance_ExcludeIndexIgnoresTheEditedOpening()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(5f, 2f) };

        float result = OpeningLayoutService.ClampCenterDistance(container, openings, 0, 2f, 5f, SideWall);

        Assert.That(result, Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void ClampCenterDistance_ImpossibleRangeReturnsMidpoint()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(3f, 2f), MakeOpening(6.5f, 2f) };

        float result = OpeningLayoutService.ClampCenterDistance(container, openings, -1, 2f, 5f, SideWall);

        // min = 3 + 2.1 = 5.1, max = 6.5 - 2.1 = 4.4
        Assert.That(result, Is.EqualTo(4.75f).Within(Tolerance));
    }

    [TestCase(20f, 9.8f)]
    [TestCase(0.05f, 0.2f)]
    [TestCase(2f, 2f)]
    public void ClampWidth_WithoutNeighboursIsLimitedByWallEndsAndMinimum(float desired, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);

        float result = OpeningLayoutService.ClampWidth(container, null, -1, 5f, desired, SideWall, MinSegment, null);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void ClampWidth_OffCenterOpeningIsLimitedByNearerWallEnd()
    {
        OpeningContainerData container = MakeContainer(10f);

        float result = OpeningLayoutService.ClampWidth(container, null, -1, 2f, 20f, SideWall, MinSegment, null);

        Assert.That(result, Is.EqualTo(3.8f).Within(Tolerance));
    }

    [Test]
    public void ClampWidth_RightNeighbourLimitsWidth()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(7f, 2f) };

        float result = OpeningLayoutService.ClampWidth(container, openings, -1, 5f, 4f, SideWall, MinSegment, null);

        // right limit = 7 - 1 - 0.1 = 5.9, so max width = (5.9 - 5) * 2
        Assert.That(result, Is.EqualTo(1.8f).Within(Tolerance));
    }

    [Test]
    public void ClampWidth_LeftNeighbourLimitsWidth()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(2f, 2f) };

        float result = OpeningLayoutService.ClampWidth(container, openings, -1, 5f, 20f, SideWall, MinSegment, null);

        // left limit = 2 + 1 + 0.1 = 3.1, so max width = (5 - 3.1) * 2
        Assert.That(result, Is.EqualTo(3.8f).Within(Tolerance));
    }

    [Test]
    public void ClampWidth_ExcludeIndexIgnoresTheEditedOpening()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(5f, 2f) };

        float result = OpeningLayoutService.ClampWidth(container, openings, 0, 5f, 20f, SideWall, MinSegment, null);

        Assert.That(result, Is.EqualTo(9.8f).Within(Tolerance));
    }

    [TestCase(5f, 3f)]
    [TestCase(1f, 1.5f)]
    [TestCase(2f, 2f)]
    public void ClampWidth_SizeLimitsApplyAfterNeighbourClamp(float desired, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);
        OpeningSizeLimits limits = MakeLimits(1.5f, 3f, 0f, 0f);

        float result = OpeningLayoutService.ClampWidth(container, null, -1, 5f, desired, SideWall, MinSegment, limits);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void ClampWidth_SizeLimitsCannotExceedSpaceAvailable()
    {
        OpeningContainerData container = MakeContainer(10f);
        OpeningSizeLimits limits = MakeLimits(20f, 0f, 0f, 0f);

        float result = OpeningLayoutService.ClampWidth(container, null, -1, 5f, 5f, SideWall, MinSegment, limits);

        Assert.That(result, Is.EqualTo(9.8f).Within(Tolerance));
    }

    [TestCase(5f, 2.1f)]
    [TestCase(0.1f, 0.2f)]
    [TestCase(1.5f, 1.5f)]
    public void ClampHeight_IsBoundByWallTopAndMinimum(float desired, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);

        float result = OpeningLayoutService.ClampHeight(container, desired, 0.9f, MinSegment, null);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void ClampHeight_BottomNearTopFallsBackToMinimum()
    {
        OpeningContainerData container = MakeContainer(10f);

        float result = OpeningLayoutService.ClampHeight(container, 2f, 2.9f, MinSegment, null);

        Assert.That(result, Is.EqualTo(0.2f).Within(Tolerance));
    }

    [TestCase(1.5f, 1.5f)]
    [TestCase(2f, 1.8f)]
    [TestCase(0.5f, 1f)]
    public void ClampHeight_SizeLimitsApply(float desired, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);
        OpeningSizeLimits limits = MakeLimits(0f, 0f, 1f, 1.8f);

        float result = OpeningLayoutService.ClampHeight(container, desired, 0.9f, MinSegment, limits);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void ClampHeight_SizeLimitsCannotExceedSpaceAvailable()
    {
        OpeningContainerData container = MakeContainer(10f);
        OpeningSizeLimits limits = MakeLimits(0f, 0f, 2.5f, 0f);

        float result = OpeningLayoutService.ClampHeight(container, 1.5f, 0.9f, MinSegment, limits);

        Assert.That(result, Is.EqualTo(2.1f).Within(Tolerance));
    }

    [TestCase(-1f, 2f, 0f)]
    [TestCase(0.5f, 2f, 0.5f)]
    [TestCase(5f, 2f, 1f)]
    [TestCase(1f, 4f, 0f)]
    public void ClampBottomY_KeepsOpeningBetweenWallBottomAndTop(float desired, float height, float expected)
    {
        OpeningContainerData container = MakeContainer(10f);

        float result = OpeningLayoutService.ClampBottomY(container, height, desired);

        Assert.That(result, Is.EqualTo(expected).Within(Tolerance));
    }

    [Test]
    public void TryResolveNewOpeningSpan_EmptyWallCentersTheOpening()
    {
        OpeningContainerData container = MakeContainer(10f);

        bool ok = OpeningLayoutService.TryResolveNewOpeningSpan(container, null, 2f, SideWall, MinSegment, out float center, out float width);

        Assert.That(ok, Is.True);
        Assert.That(center, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(width, Is.EqualTo(2f).Within(Tolerance));
    }

    [TestCase(20f, 9.8f)]
    [TestCase(0.05f, 0.2f)]
    public void TryResolveNewOpeningSpan_WidthIsLimitedToGapAndMinimum(float desired, float expectedWidth)
    {
        OpeningContainerData container = MakeContainer(10f);

        bool ok = OpeningLayoutService.TryResolveNewOpeningSpan(container, null, desired, SideWall, MinSegment, out float center, out float width);

        Assert.That(ok, Is.True);
        Assert.That(center, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(width, Is.EqualTo(expectedWidth).Within(Tolerance));
    }

    [Test]
    public void TryResolveNewOpeningSpan_PicksGapClosestToWallMiddle()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(1f, 1f), MakeOpening(8f, 1f) };

        bool ok = OpeningLayoutService.TryResolveNewOpeningSpan(container, openings, 3f, SideWall, MinSegment, out float center, out float width);

        // gaps: [0.1, 0.4], [1.6, 7.4], [8.6, 9.9]
        Assert.That(ok, Is.True);
        Assert.That(center, Is.EqualTo(4.5f).Within(Tolerance));
        Assert.That(width, Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void TryResolveNewOpeningSpan_WidthShrinksToChosenGap()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(1f, 1f), MakeOpening(8f, 1f) };

        bool ok = OpeningLayoutService.TryResolveNewOpeningSpan(container, openings, 10f, SideWall, MinSegment, out float center, out float width);

        Assert.That(ok, Is.True);
        Assert.That(center, Is.EqualTo(4.5f).Within(Tolerance));
        Assert.That(width, Is.EqualTo(5.8f).Within(Tolerance));
    }

    [Test]
    public void TryResolveNewOpeningSpan_ReturnsFalseWhenWallIsTooShort()
    {
        OpeningContainerData container = MakeContainer(0.4f);

        bool ok = OpeningLayoutService.TryResolveNewOpeningSpan(container, null, 1f, SideWall, MinSegment, out float center, out float width);

        Assert.That(ok, Is.False);
        Assert.That(center, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(width, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void TryResolveNewOpeningSpan_ReturnsFalseWhenNoGapFits()
    {
        OpeningContainerData container = MakeContainer(10f);
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(5f, 9.6f) };

        bool ok = OpeningLayoutService.TryResolveNewOpeningSpan(container, openings, 1f, SideWall, MinSegment, out float center, out float width);

        Assert.That(ok, Is.False);
        Assert.That(center, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(width, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void TryGetSplitDistance_ProjectsPointOntoWallLineIgnoringHeightAndSideOffset()
    {
        OpeningContainerData container = MakeContainer(10f);

        bool ok = OpeningContainerSplitPlanner.TryGetSplitDistance(container, new Vector3(4f, 5f, 3f), MinSegment, out float distance);

        Assert.That(ok, Is.True);
        Assert.That(distance, Is.EqualTo(4f).Within(Tolerance));
    }

    [Test]
    public void TryGetSplitDistance_WorksOnDiagonalWall()
    {
        OpeningContainerData container = default;
        container.Initialize(new Vector3(1f, 0f, 1f), new Vector3(4f, 0f, 5f), 0.2f, 3f, 1.5f, 0, 0, false, false, false, false);

        bool ok = OpeningContainerSplitPlanner.TryGetSplitDistance(container, new Vector3(2.5f, 0f, 3f), MinSegment, out float distance);

        Assert.That(ok, Is.True);
        Assert.That(distance, Is.EqualTo(2.5f).Within(Tolerance));
    }

    [TestCase(0.1f)]
    [TestCase(9.9f)]
    [TestCase(-1f)]
    [TestCase(11f)]
    public void TryGetSplitDistance_RejectsPointsTooCloseToOrBeyondTheEnds(float x)
    {
        OpeningContainerData container = MakeContainer(10f);

        bool ok = OpeningContainerSplitPlanner.TryGetSplitDistance(container, new Vector3(x, 0f, 0f), MinSegment, out float distance);

        Assert.That(ok, Is.False);
        Assert.That(distance, Is.EqualTo(x).Within(Tolerance));
    }

    [Test]
    public void IsValidSplitDistance_RequiresStrictInterior()
    {
        OpeningContainerData container = MakeContainer(10f);

        Assert.That(OpeningContainerSplitPlanner.IsValidSplitDistance(container, 5f, MinSegment), Is.True);
        Assert.That(OpeningContainerSplitPlanner.IsValidSplitDistance(container, 0.2f, MinSegment), Is.False);
        Assert.That(OpeningContainerSplitPlanner.IsValidSplitDistance(container, 9.8f, MinSegment), Is.False);
    }

    [TestCase(3f, true)]
    [TestCase(2.00005f, true)]
    [TestCase(4.00005f, true)]
    [TestCase(1.5f, false)]
    [TestCase(4.001f, false)]
    [TestCase(5f, false)]
    public void SplitDistanceOverlapsOpeningSpan_DetectsDistanceInsideSpan(float splitDistance, bool expected)
    {
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(3f, 2f), MakeOpening(7f, 2f) };

        Assert.That(OpeningContainerSplitPlanner.SplitDistanceOverlapsOpeningSpan(openings, splitDistance), Is.EqualTo(expected));
    }

    [Test]
    public void PartitionOpeningsForSplit_RightOpeningsAreMeasuredFromSplitPoint()
    {
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(2f, 1f), MakeOpening(5f, 1.5f), MakeOpening(8f, 1f) };
        List<OpeningData> left = new List<OpeningData>();
        List<OpeningData> right = new List<OpeningData>();

        OpeningContainerSplitPlanner.PartitionOpeningsForSplit(openings, 5f, left, right);

        Assert.That(left.Count, Is.EqualTo(1));
        Assert.That(left[0].centerDistance, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(right.Count, Is.EqualTo(2));
        Assert.That(right[0].centerDistance, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(right[0].width, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(right[1].centerDistance, Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void PartitionOpeningsForSplit_DoesNotModifyTheInputOpenings()
    {
        List<OpeningData> openings = new List<OpeningData> { MakeOpening(2f, 1f), MakeOpening(8f, 1f) };

        OpeningContainerSplitPlanner.PartitionOpeningsForSplit(openings, 5f, new List<OpeningData>(), new List<OpeningData>());

        Assert.That(openings[0].centerDistance, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(openings[1].centerDistance, Is.EqualTo(8f).Within(Tolerance));
    }
}
