using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the wall editing rules shared by the editor and the web version: snapping, vertex ids, split chains, the
// openings of a resized wall and typed lengths. The same file also runs in core/LH.Core.Tests.
public class WallEditRulesTests
{
    private const float Tolerance = 1e-4f;

    private static readonly WallSnapSettings Settings = new WallSnapSettings
    {
        GridSize = 10f,
        HandleDragGridSize = 10f,
        HandleSnapDistance = 10f,
        WallSegmentSnapDistance = 5f,
        EnableHandleSnap = true,
        EnableWallSegmentSnap = true,
        PreferWallSegmentSnap = true,
    };

    [Test]
    public void SnapWallDrawPoint_GridWinsOverEveryOtherSnap()
    {
        var segments = new[] { new WallSnapSegment { start = new Vector3(0f, 0f, 3f), end = new Vector3(20f, 0f, 3f) } };

        WallSnapResult result = WallSnapRules.SnapWallDrawPoint(
            new Vector3(14f, 0f, 2f), Vector3.zero, new WallSnapModifiers { Grid = true, Handle = true }, Settings, null, segments);

        AssertXZ(result.Point, 10f, 0f);
        Assert.That(result.ByWallSegment, Is.False);
    }

    [Test]
    public void SnapWallDrawPoint_SnapsToANearWallLineWithoutModifiers()
    {
        var segments = new[] { new WallSnapSegment { start = new Vector3(0f, 0f, 3f), end = new Vector3(20f, 0f, 3f) } };

        WallSnapResult result = WallSnapRules.SnapWallDrawPoint(new Vector3(14f, 0f, 1f), Vector3.zero, default, Settings, null, segments);

        AssertXZ(result.Point, 14f, 3f);
        Assert.That(result.ByWallSegment, Is.True);
    }

    [Test]
    public void SnapWallDrawPoint_VerticesNeedTheHandleModifierAndLoseToAWallLine()
    {
        var vertices = new[] { new Vector3(15f, 0f, 1f) };
        var segments = new[] { new WallSnapSegment { start = new Vector3(0f, 0f, 3f), end = new Vector3(20f, 0f, 3f) } };

        WallSnapResult withoutModifier = WallSnapRules.SnapWallDrawPoint(new Vector3(14f, 0f, 0f), Vector3.zero, default, Settings, vertices, null);
        WallSnapResult vertexOnly = WallSnapRules.SnapWallDrawPoint(
            new Vector3(14f, 0f, 0f), Vector3.zero, new WallSnapModifiers { Handle = true }, Settings, vertices, null);
        WallSnapResult both = WallSnapRules.SnapWallDrawPoint(
            new Vector3(14f, 0f, 0f), Vector3.zero, new WallSnapModifiers { Handle = true }, Settings, vertices, segments);

        AssertXZ(withoutModifier.Point, 14f, 0f);
        AssertXZ(vertexOnly.Point, 15f, 1f);
        Assert.That(vertexOnly.ByHandlePoint, Is.True);
        AssertXZ(both.Point, 14f, 3f);
    }

    [Test]
    public void SnapHandleDragPoint_WithoutTheHandleModifierOnlyLocksTheAxis()
    {
        var segments = new[] { new WallSnapSegment { start = new Vector3(0f, 0f, 3f), end = new Vector3(20f, 0f, 3f) } };

        WallSnapResult locked = WallSnapRules.SnapHandleDragPoint(
            new Vector3(14f, 0f, 2f), new Vector3(4f, 0f, 1f), new WallSnapModifiers { Axis = true }, Settings, null, segments);
        WallSnapResult grid = WallSnapRules.SnapHandleDragPoint(
            new Vector3(14f, 0f, 6f), Vector3.zero, new WallSnapModifiers { HandleDragGrid = true }, Settings, null, segments);

        AssertXZ(locked.Point, 14f, 1f);
        AssertXZ(grid.Point, 10f, 10f);
    }

    [Test]
    public void FindClosest_TakesTheLaterOfEquallyCloseItems()
    {
        var points = new List<Holder> { new Holder(new Vector3(1f, 0f, 0f)), new Holder(new Vector3(-1f, 0f, 0f)), new Holder(new Vector3(5f, 0f, 0f)) };

        Holder found = WallVertexGraph.FindClosest(points, item => item.Point, Vector3.zero, 2f, null);
        Holder excluded = WallVertexGraph.FindClosest(points, item => item.Point, Vector3.zero, 2f, points[1]);

        Assert.That(found, Is.SameAs(points[1]));
        Assert.That(excluded, Is.SameAs(points[0]));
    }

    [Test]
    public void ResolveEndpointIds_UsesNearbyIdsAndNeverGivesBothEndsOneId()
    {
        var used = new HashSet<int> { 1, 2 };
        int next = 1;
        int Allocate() => WallVertexGraph.AllocateId(used.Contains, ref next);

        WallVertexGraph.ResolveEndpointIds(0, 0, false, false, () => 2, () => 2, Allocate, out int start, out int end);
        WallVertexGraph.ResolveEndpointIds(0, 0, false, true, () => -1, () => 1, Allocate, out int fresh, out int suppressed);

        Assert.That(start, Is.EqualTo(2));
        Assert.That(end, Is.EqualTo(3), "the end may not reuse the start's id");
        Assert.That(fresh, Is.EqualTo(4));
        Assert.That(suppressed, Is.EqualTo(0), "a suppressed end keeps its id");
    }

    [Test]
    public void TryAveragePoint_PutsTheGroupAtTheAverageOnThePlane()
    {
        bool ok = WallVertexGraph.TryAveragePoint(new[] { new Vector3(0f, 3f, 0f), new Vector3(2f, 1f, 4f) }, 0.5f, out Vector3 average);

        Assert.That(ok, Is.True);
        Assert.That(average.x, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(average.y, Is.EqualTo(0.5f).Within(Tolerance));
        Assert.That(average.z, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void TryBuildChain_FollowsSplitPointsToTheFirstPlainEnd()
    {
        var a = new ChainItem(1, 2, 0f, 3f, false, true, 101);
        var b = new ChainItem(2, 3, 3f, 6f, true, true, 102);
        var c = new ChainItem(3, 4, 6f, 10f, true, false, 103);
        var all = new List<ChainItem> { a, b, c };
        var elements = new List<ChainItem>();
        var ids = new List<int>();
        var points = new List<Vector3>();

        bool ok = LinearSplitChainPlanner.TryBuildChain(
            1, a, item => item.Data, item => item.Key, (vertexId, ignored) => Connected(all, vertexId, ignored), elements, ids, points);

        Assert.That(ok, Is.True);
        CollectionAssert.AreEqual(new[] { a, b, c }, elements);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, ids);
        Assert.That(points[3].x, Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void TryBuildChain_StopsAtASplitPointWithMoreThanOneNeighbour()
    {
        var a = new ChainItem(1, 2, 0f, 3f, false, true, 101);
        var b = new ChainItem(2, 3, 3f, 6f, true, false, 102);
        var c = new ChainItem(2, 5, 3f, 3f, true, false, 103);
        var all = new List<ChainItem> { a, b, c };

        bool ok = LinearSplitChainPlanner.TryBuildChain(
            1, a, item => item.Data, item => item.Key, (vertexId, ignored) => Connected(all, vertexId, ignored), new List<ChainItem>(), new List<int>(), new List<Vector3>());

        Assert.That(ok, Is.False);
    }

    [Test]
    public void Reposition_MovingTheEndKeepsCentersAndClampsToTheShorterWall()
    {
        OpeningContainerData container = Container(0f, 6f);
        var openings = new List<OpeningData> { Opening(5f, 2f) };
        var baseline = new[] { Opening(5f, 2f) };

        OpeningSpanChange.Reposition(container, openings, baseline, 10f, 6f, false, true, false, 1f);

        // Center 5 stays, then a side wall of 1 caps it at 6 - 1 - 1.
        Assert.That(openings[0].centerDistance, Is.EqualTo(4f).Within(Tolerance));
    }

    [Test]
    public void Reposition_MovingTheStartKeepsTheDistanceToTheEnd()
    {
        OpeningContainerData container = Container(2f, 10f);
        var openings = new List<OpeningData> { Opening(5f, 2f) };
        var baseline = new[] { Opening(5f, 2f) };

        OpeningSpanChange.Reposition(container, openings, baseline, 10f, 8f, true, false, false, OpeningSpanChange.SideWall(0f));

        Assert.That(openings[0].centerDistance, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(OpeningSpanChange.SideWall(0f), Is.EqualTo(0.011f).Within(1e-6f));
    }

    [Test]
    public void TryPlanSpan_PushesADraggedEndOffTheOpeningsAndSpotsATranslation()
    {
        OpeningContainerData baseline = Container(0f, 10f);
        var openings = new[] { Opening(5f, 2f) };

        bool shrunk = OpeningSpanChange.TryPlanSpan(baseline, openings, Vector3.zero, new Vector3(5.5f, 0f, 0f), 0.01f, out OpeningSpanPlan endPlan);
        bool moved = OpeningSpanChange.TryPlanSpan(baseline, openings, new Vector3(1f, 0f, 2f), new Vector3(11f, 0f, 2f), 0.01f, out OpeningSpanPlan movePlan);
        bool collapsed = OpeningSpanChange.TryPlanSpan(baseline, null, Vector3.zero, new Vector3(0.005f, 0f, 0f), 0.01f, out _);

        Assert.That(shrunk, Is.True);
        Assert.That(endPlan.MovedEnd && !endPlan.MovedStart && !endPlan.Translated, Is.True);
        Assert.That(endPlan.End.x, Is.GreaterThanOrEqualTo(6f), "an end over an opening is pushed off it");
        Assert.That(endPlan.OldLength, Is.EqualTo(10f).Within(Tolerance));
        Assert.That(endPlan.NewLength, Is.EqualTo(endPlan.End.x).Within(Tolerance));
        Assert.That(moved && movePlan.Translated, Is.True);
        Assert.That(collapsed, Is.False);
    }

    [Test]
    public void TryPlanSpan_LetsAFreeEndTurnTheWallAndKeepsItBeyondTheOpenings()
    {
        OpeningContainerData baseline = Container(0f, 10f);
        var openings = new[] { Opening(5f, 2f) };

        bool turned = OpeningSpanChange.TryPlanSpan(baseline, openings, Vector3.zero, new Vector3(6f, 0f, 8f), 0.01f, out OpeningSpanPlan turnPlan);
        bool shortTurn = OpeningSpanChange.TryPlanSpan(baseline, openings, Vector3.zero, new Vector3(0f, 0f, 3f), 0.01f, out OpeningSpanPlan shortPlan);
        bool startTurn = OpeningSpanChange.TryPlanSpan(baseline, openings, new Vector3(10f, 0f, 7f), new Vector3(10f, 0f, 0f), 0.01f, out OpeningSpanPlan startPlan);

        Assert.That(turned, Is.True);
        AssertXZ(turnPlan.End, 6f, 8f);
        Assert.That(shortTurn, Is.True);
        AssertXZ(shortPlan.End, 0f, 6.01f);
        Assert.That(startTurn, Is.True);
        AssertXZ(startPlan.Start, 10f, 7f);
    }

    [Test]
    public void TryPlanSpan_KeepsADraggedSplitPointOnTheDragStartLine()
    {
        OpeningContainerData baseline = default;
        baseline.Initialize(Vector3.zero, new Vector3(10f, 0f, 0f), 0.2f, 3f, 1.5f, 11, 12, false, false, false, true);
        var openings = new[] { Opening(3f, 2f) };

        bool ok = OpeningSpanChange.TryPlanSpan(baseline, openings, Vector3.zero, new Vector3(8f, 0f, 3f), 0.01f, out OpeningSpanPlan plan);

        Assert.That(baseline.OuterEndSplitPoint, Is.True);
        Assert.That(ok, Is.True);
        AssertXZ(plan.End, 8f, 0f);
    }

    [Test]
    public void TryResolveLength_MovesTheEndOrTheStartAlongTheWall()
    {
        bool ok = WallPropertyRules.TryResolveLength(Vector3.zero, new Vector3(4f, 0f, 0f), 10f, true, out Vector3 startFixedStart, out Vector3 startFixedEnd);
        WallPropertyRules.TryResolveLength(Vector3.zero, new Vector3(4f, 0f, 0f), 10f, false, out Vector3 endFixedStart, out Vector3 endFixedEnd);
        bool degenerate = WallPropertyRules.TryResolveLength(Vector3.zero, Vector3.zero, 10f, true, out _, out _);

        Assert.That(ok, Is.True);
        AssertXZ(startFixedStart, 0f, 0f);
        AssertXZ(startFixedEnd, 10f, 0f);
        AssertXZ(endFixedStart, -6f, 0f);
        AssertXZ(endFixedEnd, 4f, 0f);
        Assert.That(degenerate, Is.False);
    }

    [Test]
    public void TryResolveContainerLength_ShiftsOpeningsOrRefusesWhenOneWouldStickOut()
    {
        OpeningContainerData container = Container(0f, 10f);
        var openings = new[] { Opening(5f, 2f) };

        bool lengthened = WallPropertyRules.TryResolveContainerLength(container, openings, 12f, false, 1f, out Vector3 newStart, out _, out float shift);
        bool tooShort = WallPropertyRules.TryResolveContainerLength(container, openings, 6.5f, true, 1f, out _, out _, out _);

        Assert.That(lengthened, Is.True);
        AssertXZ(newStart, -2f, 0f);
        Assert.That(shift, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(tooShort, Is.False);
    }

    [Test]
    public void CenterYKeepingBottom_KeepsTheBottomWhereItIs()
    {
        Assert.That(WallPropertyRules.CenterYKeepingBottom(11.01f, 22f, 30f), Is.EqualTo(15.01f).Within(Tolerance));
    }

    private sealed class Holder
    {
        public Holder(Vector3 point)
        {
            Point = point;
        }

        public Vector3 Point { get; }
    }

    private sealed class ChainItem
    {
        public ChainItem(int startId, int endId, float startX, float endX, bool startSplit, bool endSplit, int key)
        {
            Key = key;
            Data = new LinearChainElementData
            {
                startVertexId = startId,
                endVertexId = endId,
                startPoint = new Vector3(startX, 0f, 0f),
                endPoint = new Vector3(endX, 0f, endX == startX ? 3f : 0f),
                startSplitPoint = startSplit,
                endSplitPoint = endSplit,
            };
        }

        public int Key { get; }

        public LinearChainElementData Data { get; }
    }

    private static IReadOnlyList<ChainItem> Connected(List<ChainItem> all, int vertexId, ChainItem ignored)
    {
        var results = new List<ChainItem>();
        foreach (ChainItem item in all)
        {
            if (item != ignored && item.Data.ContainsVertexId(vertexId))
            {
                results.Add(item);
            }
        }

        return results;
    }

    private static OpeningContainerData Container(float startX, float endX)
    {
        OpeningContainerData container = default;
        container.Initialize(new Vector3(startX, 0f, 0f), new Vector3(endX, 0f, 0f), 0.2f, 3f, 1.5f, 11, 12, false, false, false, false);
        return container;
    }

    private static OpeningData Opening(float center, float width)
    {
        return new OpeningData { centerDistance = center, width = width };
    }

    private static void AssertXZ(Vector3 point, float x, float z)
    {
        Assert.That(point.x, Is.EqualTo(x).Within(Tolerance), "x");
        Assert.That(point.z, Is.EqualTo(z).Within(Tolerance), "z");
    }
}
