using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the split point rules shared by the editor and the web version: which ends a split gives which ids and
// flags, how a container and its plain neighbour are repartitioned on release, and where a dragged split point may
// go. The numbers match HandleManagerDragTests. The same file also runs in core/LH.Core.Tests.
public class SplitPointRulesTests
{
    private const float Tolerance = 1e-4f;
    private const float MinimumWallLength = 0.01f;

    private static OpeningContainerData Line(float x1, float x2, int startId, int endId, bool startSplit = false, bool endSplit = false)
    {
        OpeningContainerData line = default;
        line.Initialize(new Vector3(x1, 0f, 0f), new Vector3(x2, 0f, 0f), 1.5f, 22f, 11.01f, startId, endId, false, false, startSplit, endSplit);
        return line;
    }

    private static OpeningData Opening(float centerDistance, float width)
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Door, "DOOR", string.Empty, false, false, centerDistance, width, 20f, 0.5f, 0.01f);
        return opening;
    }

    private static SplitDragElement Plain(float x1, float x2, int startId, int endId, bool startSplit = false, bool endSplit = false)
    {
        return new SplitDragElement
        {
            data = new LinearChainElementData
            {
                startVertexId = startId,
                endVertexId = endId,
                startPoint = new Vector3(x1, 0f, 0f),
                endPoint = new Vector3(x2, 0f, 0f),
                startSplitPoint = startSplit,
                endSplitPoint = endSplit,
            },
        };
    }

    private static SplitDragElement Container(OpeningContainerData baseline, params OpeningData[] openings)
    {
        return new SplitDragElement
        {
            data = new LinearChainElementData
            {
                startVertexId = baseline.OuterStartVertexId,
                endVertexId = baseline.OuterEndVertexId,
                startPoint = baseline.WallStart,
                endPoint = baseline.WallEnd,
                isContainer = true,
                startSplitPoint = baseline.OuterStartSplitPoint,
                endSplitPoint = baseline.OuterEndSplitPoint,
            },
            isContainer = true,
            hasBaseline = true,
            baseline = baseline,
            baselineOpenings = openings,
        };
    }

    [Test]
    public void PlanSplit_GivesBothNewEndsTheSplitFlagAndKeepsTheOuterEnds()
    {
        OpeningContainerData line = Line(0f, 10f, 1, 2, startSplit: true);

        OpeningContainerSplitPlanner.PlanSplit(line, new Vector3(4f, 0f, 0f), null, null, out WallSplitSide left, out WallSplitSide right);

        Assert.That(left.start.x, Is.EqualTo(0f));
        Assert.That(left.end.x, Is.EqualTo(4f));
        Assert.That(left.startVertexId, Is.EqualTo(1));
        Assert.That(left.endVertexId, Is.EqualTo(0), "the split end gets its id when vertex ids are assigned");
        Assert.That(left.startSplitPoint, Is.True);
        Assert.That(left.endSplitPoint, Is.True);
        Assert.That(right.start.x, Is.EqualTo(4f));
        Assert.That(right.end.x, Is.EqualTo(10f));
        Assert.That(right.startVertexId, Is.EqualTo(0));
        Assert.That(right.endVertexId, Is.EqualTo(2));
        Assert.That(right.startSplitPoint, Is.True);
        Assert.That(right.endSplitPoint, Is.False);
        Assert.That(left.HasOpenings || right.HasOpenings, Is.False);
        Assert.That(left.IsKept(MinimumWallLength) && right.IsKept(MinimumWallLength), Is.True);
    }

    [Test]
    public void TryPlanRepartition_MovesThePassedOpeningOntoThePlainWallSide()
    {
        OpeningContainerData baseline = Line(0f, 10f, 11, 12, startSplit: true);
        OpeningContainerData released = Line(6.5f, 10f, 11, 12, startSplit: true);
        var openings = new[] { Opening(5f, 2f) };
        var plainFarEnd = new WallEndInfo { point = new Vector3(-4f, 0f, 0f), vertexId = 21 };

        bool planned = OpeningContainerSplitPlanner.TryPlanRepartition(
            released, baseline, openings, plainFarEnd, 11, new Vector3(6.5f, 0f, 0f), MinimumWallLength, out WallSplitSide left, out WallSplitSide right);

        Assert.That(planned, Is.True);
        Assert.That(left.start.x, Is.EqualTo(-4f).Within(Tolerance));
        Assert.That(left.end.x, Is.EqualTo(6.5f).Within(Tolerance));
        Assert.That(left.startVertexId, Is.EqualTo(21));
        Assert.That(left.endVertexId, Is.EqualTo(11));
        Assert.That(left.endSplitPoint, Is.True);
        Assert.That(left.openings, Has.Count.EqualTo(1));
        Assert.That(left.openings[0].centerDistance, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(right.start.x, Is.EqualTo(6.5f).Within(Tolerance));
        Assert.That(right.end.x, Is.EqualTo(10f).Within(Tolerance));
        Assert.That(right.startVertexId, Is.EqualTo(11));
        Assert.That(right.endVertexId, Is.EqualTo(12));
        Assert.That(right.startSplitPoint, Is.True);
        Assert.That(right.HasOpenings, Is.False);
    }

    [Test]
    public void TryPlanRepartition_FailsWhenNoOpeningCrossedTheSplitOrTheVertexIsNotAnOuterEnd()
    {
        OpeningContainerData baseline = Line(0f, 10f, 11, 12, startSplit: true);
        OpeningContainerData released = Line(2f, 10f, 11, 12, startSplit: true);
        var openings = new[] { Opening(5f, 2f) };
        var plainFarEnd = new WallEndInfo { point = new Vector3(-4f, 0f, 0f), vertexId = 21 };

        Assert.That(OpeningContainerSplitPlanner.TryPlanRepartition(
            released, baseline, openings, plainFarEnd, 11, new Vector3(2f, 0f, 0f), MinimumWallLength, out _, out _), Is.False);
        Assert.That(OpeningContainerSplitPlanner.TryPlanRepartition(
            released, baseline, openings, plainFarEnd, 99, new Vector3(6.5f, 0f, 0f), MinimumWallLength, out _, out _), Is.False);
        Assert.That(OpeningContainerSplitPlanner.TryPlanRepartition(
            released, baseline, new OpeningData[0], plainFarEnd, 11, new Vector3(6.5f, 0f, 0f), MinimumWallLength, out _, out _), Is.False);
    }

    [Test]
    public void Constrain_NextToAContainer_PushesThePointToTheNearerOpeningEdge()
    {
        var elements = new List<SplitDragElement>
        {
            Plain(-4f, 0f, 21, 11, endSplit: true),
            Container(Line(0f, 10f, 11, 12, startSplit: true), Opening(5f, 2f)),
        };

        Vector3 point = SplitPointDragRules.Constrain(11, elements, new Vector3(4.5f, 0f, 0f), MinimumWallLength, 0f);

        Assert.That(point.x, Is.EqualTo(3.99f).Within(Tolerance));
        Assert.That(SplitPointDragRules.CanApply(11, elements, point, MinimumWallLength, 0f), Is.True);
    }

    [Test]
    public void Constrain_BetweenTwoContainers_StopsWhereTheOpeningStillFits()
    {
        var elements = new List<SplitDragElement>
        {
            Container(Line(0f, 10f, 11, 12, endSplit: true), Opening(5f, 2f)),
            Container(Line(10f, 20f, 12, 13, startSplit: true), Opening(8f, 2f)),
        };

        Vector3 limited = SplitPointDragRules.Constrain(12, elements, new Vector3(1.5f, 0f, 0f), MinimumWallLength, 0f);
        Vector3 clear = SplitPointDragRules.Constrain(12, elements, new Vector3(7f, 0f, 0f), MinimumWallLength, 0f);

        Assert.That(limited.x, Is.EqualTo(2.022f).Within(Tolerance));
        Assert.That(clear.x, Is.EqualTo(7f).Within(Tolerance));
        Assert.That(SplitPointDragRules.CanApply(12, elements, new Vector3(1.5f, 0f, 0f), MinimumWallLength, 0f), Is.False, "unconstrained, the first container is too short");
        Assert.That(SplitPointDragRules.CanApply(12, elements, limited, MinimumWallLength, 0f), Is.True);
    }

    [Test]
    public void CanApply_RefusesAPlainWallShorterThanTheMinimum()
    {
        var elements = new List<SplitDragElement>
        {
            Plain(0f, 3f, 1, 2, endSplit: true),
            Plain(3f, 6f, 2, 3, startSplit: true, endSplit: true),
        };

        Assert.That(SplitPointDragRules.CanApply(2, elements, new Vector3(4.5f, 0f, 0f), MinimumWallLength, 0f), Is.True);
        Assert.That(SplitPointDragRules.CanApply(2, elements, new Vector3(6f, 0f, 0f), MinimumWallLength, 0f), Is.False);
        Assert.That(SplitPointDragRules.CanApply(2, new List<SplitDragElement>(), Vector3.zero, MinimumWallLength, 0f), Is.False);
    }
}
