using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Room outlines found from the walls alone: each closed area on the wall centre lines becomes an outline, the outside
// of the walls and tiny areas do not, and separate groups of walls each keep their rooms.
public class RoomAutoDetectTests
{
    private const float Tolerance = 0.001f;

    [Test]
    public void FindEnclosedOutlines_APartitionStandingOnTheHostsMakesTwoRooms()
    {
        var walls = Rectangle(0f, 0f, 20f, 10f);
        walls.Add(Wall(10f, 0f, 10f, 10f));

        List<List<Vector3>> outlines = RoomAutoDetect.FindEnclosedOutlines(walls, 1f);

        Assert.That(outlines.Count, Is.EqualTo(2));
        Assert.That(PolygonXZ.SignedArea(outlines[0]), Is.EqualTo(100f).Within(Tolerance), "counter-clockwise");
        Assert.That(PolygonXZ.SignedArea(outlines[1]), Is.EqualTo(100f).Within(Tolerance));
        Assert.That(MinX(outlines[0]), Is.EqualTo(0f).Within(Tolerance), "the left room comes first");
        Assert.That(MinX(outlines[1]), Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void FindEnclosedOutlines_SeparateGroupsEachKeepTheirRooms()
    {
        var walls = Rectangle(0f, 0f, 10f, 10f);
        walls.AddRange(Rectangle(30f, 0f, 50f, 20f));

        List<List<Vector3>> outlines = RoomAutoDetect.FindEnclosedOutlines(walls, 1f);

        Assert.That(outlines.Count, Is.EqualTo(2));
        Assert.That(PolygonXZ.SignedArea(outlines[0]), Is.EqualTo(400f).Within(Tolerance), "the higher room comes first");
        Assert.That(PolygonXZ.SignedArea(outlines[1]), Is.EqualTo(100f).Within(Tolerance));
    }

    [Test]
    public void FindEnclosedOutlines_OpenWallsAndTinyAreasMakeNoRoom()
    {
        var open = new List<RoomAutoWall> { Wall(0f, 0f, 10f, 0f), Wall(10f, 0f, 10f, 10f), Wall(10f, 10f, 0f, 10f) };
        var closet = Rectangle(0f, 0f, 5f, 5f);

        Assert.That(RoomAutoDetect.FindEnclosedOutlines(open, 1f), Is.Empty);
        Assert.That(RoomAutoDetect.FindEnclosedOutlines(closet, 50f), Is.Empty);
        Assert.That(RoomAutoDetect.FindEnclosedOutlines(closet, 1f).Count, Is.EqualTo(1));
    }

    [Test]
    public void FindEnclosedOutlines_AnLShapedRoomKeepsItsSixCorners()
    {
        var walls = new List<RoomAutoWall>
        {
            Wall(0f, 0f, 20f, 0f),
            Wall(20f, 0f, 20f, 10f),
            Wall(20f, 10f, 10f, 10f),
            Wall(10f, 10f, 10f, 20f),
            Wall(10f, 20f, 0f, 20f),
            Wall(0f, 20f, 0f, 0f),
        };

        List<List<Vector3>> outlines = RoomAutoDetect.FindEnclosedOutlines(walls, 1f);

        Assert.That(outlines.Count, Is.EqualTo(1));
        Assert.That(outlines[0].Count, Is.EqualTo(6));
        Assert.That(PolygonXZ.SignedArea(outlines[0]), Is.EqualTo(300f).Within(Tolerance));
    }

    [Test]
    public void FindEnclosedOutlines_AStubIntoARoomDoesNotSplitIt()
    {
        var walls = Rectangle(0f, 0f, 20f, 10f);
        walls.Add(Wall(10f, 0f, 10f, 4f));

        List<List<Vector3>> outlines = RoomAutoDetect.FindEnclosedOutlines(walls, 1f);

        Assert.That(outlines.Count, Is.EqualTo(1));
        Assert.That(PolygonXZ.SignedArea(outlines[0]), Is.EqualTo(200f).Within(Tolerance));
    }

    [Test]
    public void FindEnclosedOutlines_ClosesDoorOpeningsUpToTheClosureWidth()
    {
        // A partition standing on the bottom wall and stopping 3 short of the top one, and a 4 wide entrance in the
        // bottom wall of the right room.
        var walls = new List<RoomAutoWall>
        {
            Wall(0f, 0f, 14f, 0f),
            Wall(18f, 0f, 20f, 0f),
            Wall(20f, 0f, 20f, 10f),
            Wall(20f, 10f, 0f, 10f),
            Wall(0f, 10f, 0f, 0f),
            Wall(10f, 0f, 10f, 7f),
        };

        Assert.That(RoomAutoDetect.FindEnclosedOutlines(walls, 1f), Is.Empty, "both openings leave it open");
        List<List<Vector3>> doorOnly = RoomAutoDetect.FindEnclosedOutlines(walls, 1f, 3.5f);
        Assert.That(doorOnly.Count, Is.EqualTo(1), "the entrance is wider than 3.5, so only the left room closes");
        Assert.That(PolygonXZ.SignedArea(doorOnly[0]), Is.EqualTo(100f).Within(Tolerance));
        List<List<Vector3>> outlines = RoomAutoDetect.FindEnclosedOutlines(walls, 1f, 5f);
        Assert.That(outlines.Count, Is.EqualTo(2));
        Assert.That(PolygonXZ.SignedArea(outlines[0]) + PolygonXZ.SignedArea(outlines[1]), Is.EqualTo(200f).Within(Tolerance));
    }

    [Test]
    public void FindClosures_LeaveWallsThatTouchAlone()
    {
        Assert.That(RoomAutoDetect.FindClosures(Rectangle(0f, 0f, 10f, 10f), 5f), Is.Empty);
    }

    [Test]
    public void TryGetInteriorPoint_FindsAPointInsideAConcaveOutline()
    {
        var outline = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(20f, 0f, 0f),
            new Vector3(20f, 0f, 2f),
            new Vector3(2f, 0f, 2f),
            new Vector3(2f, 0f, 20f),
            new Vector3(0f, 0f, 20f),
        };

        Assert.That(RoomAutoDetect.TryGetInteriorPoint(outline, out Vector3 inside), Is.True);
        Assert.That(PolygonXZ.ContainsPoint(inside, outline), Is.True);
    }

    private static List<RoomAutoWall> Rectangle(float x0, float z0, float x1, float z1)
    {
        return new List<RoomAutoWall>
        {
            Wall(x0, z0, x1, z0),
            Wall(x1, z0, x1, z1),
            Wall(x1, z1, x0, z1),
            Wall(x0, z1, x0, z0),
        };
    }

    private static RoomAutoWall Wall(float x0, float z0, float x1, float z1)
    {
        return new RoomAutoWall { Start = new Vector3(x0, 0f, z0), End = new Vector3(x1, 0f, z1) };
    }

    private static float MinX(List<Vector3> outline)
    {
        float min = float.MaxValue;
        foreach (Vector3 vertex in outline)
        {
            min = Mathf.Min(min, vertex.x);
        }

        return min;
    }
}
