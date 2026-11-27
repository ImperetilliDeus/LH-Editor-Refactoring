using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins how a wall line is cut into segments around its openings; the same file also runs in core/LH.Core.Tests.
public class OpeningSegmentPlannerTests
{
    private const float MinimumSegment = 0.01f;

    // Line 0 -> 10 on X with outer ids 11/12, start handle shown, end handle hidden, start split point only.
    private static OpeningContainerData MakeContainer()
    {
        OpeningContainerData container = default;
        container.Initialize(Vector3.zero, new Vector3(10f, 0f, 0f), 0.2f, 3f, 1.5f, 11, 12, false, true, true, false);
        return container;
    }

    private static OpeningData MakeOpening(float centerDistance, float width)
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Window, string.Empty, "W001", false, false, centerDistance, width, 1f, 0.2f, 1f);
        return opening;
    }

    [Test]
    public void PlanRebuild_WithoutOpeningsKeepsTheWholeLineAndItsOuterFlags()
    {
        var plans = new List<OpeningWallSegmentPlan>();

        OpeningSegmentPlanner.PlanRebuild(MakeContainer(), new List<OpeningData>(), plans);

        Assert.That(plans, Has.Count.EqualTo(1));
        AssertSegment(plans[0], 0f, 10f, 11, 12, false, true, true, false);
        Assert.That(plans[0].isOpeningSpan, Is.False);
        Assert.That(plans[0].openingIndex, Is.EqualTo(-1));
    }

    [Test]
    public void PlanRebuild_OneOpeningMakesPieceBeforeHiddenSpanAndPieceAfter()
    {
        var plans = new List<OpeningWallSegmentPlan>();

        OpeningSegmentPlanner.PlanRebuild(MakeContainer(), new List<OpeningData> { MakeOpening(3f, 2f) }, plans);

        Assert.That(plans, Has.Count.EqualTo(3));
        AssertSegment(plans[0], 0f, 2f, 11, 0, false, true, true, false);
        AssertSegment(plans[1], 2f, 4f, 0, 0, true, true, false, false);
        Assert.That(plans[1].isOpeningSpan, Is.True);
        Assert.That(plans[1].openingIndex, Is.EqualTo(0));
        AssertSegment(plans[2], 4f, 10f, 0, 12, true, true, false, false);
        Assert.That(plans[2].openingIndex, Is.EqualTo(-1));
    }

    [Test]
    public void PlanRebuild_GapBetweenOpeningsHasNoIdsAndHiddenHandles()
    {
        var plans = new List<OpeningWallSegmentPlan>();

        OpeningSegmentPlanner.PlanRebuild(
            MakeContainer(),
            new List<OpeningData> { MakeOpening(3f, 2f), MakeOpening(7f, 2f) },
            plans);

        Assert.That(plans, Has.Count.EqualTo(5));
        AssertSegment(plans[2], 4f, 6f, 0, 0, true, true, false, false);
        Assert.That(plans[2].isOpeningSpan, Is.False);
        Assert.That(plans[3].openingIndex, Is.EqualTo(1));
    }

    [Test]
    public void PlanRebuild_KeepsZeroLengthPiecesForTheSceneToSkip()
    {
        var plans = new List<OpeningWallSegmentPlan>();

        OpeningSegmentPlanner.PlanRebuild(MakeContainer(), new List<OpeningData> { MakeOpening(1f, 2f) }, plans);

        Assert.That(plans, Has.Count.EqualTo(3));
        AssertSegment(plans[0], 0f, 0f, 11, 0, false, true, true, false);
    }

    [Test]
    public void TryPlanPreview_MatchesTheRebuildForAValidLayout()
    {
        var openings = new List<OpeningData> { MakeOpening(3f, 2f), MakeOpening(7f, 2f) };
        var rebuild = new List<OpeningWallSegmentPlan>();
        var preview = new List<OpeningWallSegmentPlan>();

        OpeningSegmentPlanner.PlanRebuild(MakeContainer(), openings, rebuild);
        bool planned = OpeningSegmentPlanner.TryPlanPreview(MakeContainer(), openings, MinimumSegment, preview);

        Assert.That(planned, Is.True);
        Assert.That(preview, Is.EqualTo(rebuild));
    }

    [Test]
    public void TryPlanPreview_WithoutOpeningsUsesOneAfterPieceWithoutOuterStartFlags()
    {
        var preview = new List<OpeningWallSegmentPlan>();

        bool planned = OpeningSegmentPlanner.TryPlanPreview(MakeContainer(), new List<OpeningData>(), MinimumSegment, preview);

        Assert.That(planned, Is.True);
        Assert.That(preview, Has.Count.EqualTo(1));
        AssertSegment(preview[0], 0f, 10f, 0, 12, true, true, false, false);
    }

    [Test]
    public void TryPlanPreview_RejectsOverlappingOpenings()
    {
        var preview = new List<OpeningWallSegmentPlan>();

        bool planned = OpeningSegmentPlanner.TryPlanPreview(
            MakeContainer(),
            new List<OpeningData> { MakeOpening(3f, 2f), MakeOpening(4.5f, 2f) },
            MinimumSegment,
            preview);

        Assert.That(planned, Is.False);
    }

    // A width exactly at the minimum is a float tie (s + 0.01 vs e) that Unity's Mono and .NET round differently,
    // so the test stays clearly below it.
    [Test]
    public void TryPlanPreview_RejectsAnOpeningNarrowerThanTheMinimum()
    {
        var preview = new List<OpeningWallSegmentPlan>();

        bool planned = OpeningSegmentPlanner.TryPlanPreview(
            MakeContainer(),
            new List<OpeningData> { MakeOpening(5f, MinimumSegment * 0.5f) },
            MinimumSegment,
            preview);

        Assert.That(planned, Is.False);
    }

    [Test]
    public void TryPlanPreview_RejectsAPieceShorterThanTheMinimum()
    {
        var preview = new List<OpeningWallSegmentPlan>();

        bool startPiece = OpeningSegmentPlanner.TryPlanPreview(
            MakeContainer(),
            new List<OpeningData> { MakeOpening(1f, 2f) },
            MinimumSegment,
            preview);
        bool endPiece = OpeningSegmentPlanner.TryPlanPreview(
            MakeContainer(),
            new List<OpeningData> { MakeOpening(9f, 2f) },
            MinimumSegment,
            preview);

        Assert.That(startPiece, Is.False);
        Assert.That(endPiece, Is.False);
    }

    [Test]
    public void LiesOutsideWall_OnlyForAnOpeningWhollyPastAnEnd()
    {
        Assert.That(OpeningSegmentPlanner.LiesOutsideWall(MakeOpening(-1.5f, 2f), 10f), Is.True);
        Assert.That(OpeningSegmentPlanner.LiesOutsideWall(MakeOpening(11.5f, 2f), 10f), Is.True);
        Assert.That(OpeningSegmentPlanner.LiesOutsideWall(MakeOpening(0.5f, 2f), 10f), Is.False);
        Assert.That(OpeningSegmentPlanner.LiesOutsideWall(MakeOpening(5f, 2f), 10f), Is.False);
    }

    private static void AssertSegment(
        OpeningWallSegmentPlan plan,
        float startX,
        float endX,
        int startVertexId,
        int endVertexId,
        bool suppressStart,
        bool suppressEnd,
        bool startSplit,
        bool endSplit)
    {
        Assert.That(plan.start, Is.EqualTo(new Vector3(startX, 0f, 0f)));
        Assert.That(plan.end, Is.EqualTo(new Vector3(endX, 0f, 0f)));
        Assert.That(plan.startVertexId, Is.EqualTo(startVertexId), "start vertex id");
        Assert.That(plan.endVertexId, Is.EqualTo(endVertexId), "end vertex id");
        Assert.That(plan.suppressStartHandle, Is.EqualTo(suppressStart), "suppress start");
        Assert.That(plan.suppressEndHandle, Is.EqualTo(suppressEnd), "suppress end");
        Assert.That(plan.startSplitPoint, Is.EqualTo(startSplit), "start split");
        Assert.That(plan.endSplitPoint, Is.EqualTo(endSplit), "end split");
    }
}
