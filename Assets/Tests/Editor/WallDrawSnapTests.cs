using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Snapping while drawing walls without modifier keys (the web drawing tool): wall ends first, then level or plumb with
// the line start (where it crosses a wall or lines up with a wall end), then wall lines and lining up in x and z.
// The same file also runs in core/LH.Core.Tests.
public class WallDrawSnapTests
{
    private const float Tolerance = 1e-4f;
    private const float Radius = 1f;

    // An L of walls: (0,0)-(20,0) and (20,0)-(20,15).
    private static readonly List<Vector3> Vertices = new List<Vector3> { P(0f, 0f), P(20f, 0f), P(20f, 15f) };
    private static readonly List<WallSnapSegment> Walls = new List<WallSnapSegment>
    {
        new WallSnapSegment { start = P(0f, 0f), end = P(20f, 0f) },
        new WallSnapSegment { start = P(20f, 0f), end = P(20f, 15f) },
    };

    [Test]
    public void Snap_TakesAWallEndNearThePointer()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(19.4f, 15.5f), null, Vertices, Walls, Radius, false);

        AssertPoint(result, 20f, 15f, WallDrawSnapKind.Vertex);
    }

    [Test]
    public void Snap_TakesTheClosestPointOnAWallLine()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(8f, 0.6f), null, Vertices, Walls, Radius, false);

        AssertPoint(result, 8f, 0f, WallDrawSnapKind.Wall);
    }

    [Test]
    public void Snap_KeepsALineLevelWithItsStart()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(8f, 10.7f), P(0f, 10f), Vertices, Walls, Radius, false);

        AssertPoint(result, 8f, 10f, WallDrawSnapKind.Axis);
        Assert.That(result.Guides.Count, Is.EqualTo(1));
        Assert.That(result.Guides[0].From.x, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void Snap_StopsALevelLineWhereItCrossesAWall()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(19.3f, 10.5f), P(0f, 10f), Vertices, Walls, Radius, false);

        AssertPoint(result, 20f, 10f, WallDrawSnapKind.Wall);
    }

    [Test]
    public void Snap_LinesUpALevelLineWithAWallEnd()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(20.6f, 30.4f), P(0f, 30f), Vertices, Walls, Radius, false);

        AssertPoint(result, 20f, 30f, WallDrawSnapKind.Align);
        Assert.That(result.Guides.Count, Is.EqualTo(2), "the level line and the guide from the wall end");
    }

    [Test]
    public void Snap_LinesUpWithWallEndsInXAndZAwayFromTheStart()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(0.5f, 14.6f), P(-10f, -10f), Vertices, Walls, Radius, false);

        AssertPoint(result, 0f, 15f, WallDrawSnapKind.Align);
        Assert.That(result.Guides.Count, Is.EqualTo(2));
    }

    [Test]
    public void Snap_NeverSnapsToTheLineStartAndLeavesFarPointsAlone()
    {
        WallDrawSnapResult nearStart = WallDrawSnap.Snap(P(0.3f, 50.3f), P(0f, 50f), new List<Vector3> { P(0f, 50f) }, null, Radius, false);
        WallDrawSnapResult far = WallDrawSnap.Snap(P(40f, 40f), null, Vertices, Walls, Radius, false);

        Assert.That(nearStart.Kind, Is.EqualTo(WallDrawSnapKind.Axis));
        AssertPoint(far, 40f, 40f, WallDrawSnapKind.None);
    }

    [Test]
    public void Snap_AxisLockIgnoresNearbyWallEndsOffTheLine()
    {
        WallDrawSnapResult result = WallDrawSnap.Snap(P(10f, 14.5f), P(0f, 5f), Vertices, Walls, Radius, true);

        AssertPoint(result, 10f, 5f, WallDrawSnapKind.Axis);
    }

    [Test]
    public void Snap_LinesUpWithAlignOnlyPointsButNeverLandsOnThem()
    {
        var farEnd = new List<Vector3> { P(0f, 0f) };

        WallDrawSnapResult above = WallDrawSnap.Snap(P(0.6f, 15f), P(10f, 0f), null, null, Radius, false, farEnd);
        WallDrawSnapResult onTop = WallDrawSnap.Snap(P(0.4f, 0.3f), P(10f, 0f), null, null, Radius, false, farEnd);

        AssertPoint(above, 0f, 15f, WallDrawSnapKind.Align);
        AssertPoint(onTop, 0.4f, 0f, WallDrawSnapKind.Axis);
    }

    private static Vector3 P(float x, float z)
    {
        return new Vector3(x, 0f, z);
    }

    private static void AssertPoint(WallDrawSnapResult result, float x, float z, WallDrawSnapKind kind)
    {
        Assert.That(result.Kind, Is.EqualTo(kind));
        Assert.That(result.Point.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(result.Point.z, Is.EqualTo(z).Within(Tolerance));
    }
}
