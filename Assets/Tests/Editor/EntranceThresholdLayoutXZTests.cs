using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins where entrance threshold stones go; the same file also runs in core/LH.Core.Tests.
public class EntranceThresholdLayoutXZTests
{
    private const float Tolerance = 0.0001f;

    // A 10 x 10 entrance with walls on its left, right and top; its bottom edge (z = 0) is open.
    private static readonly List<Vector3> Entrance = new List<Vector3>
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(10f, 0f, 0f),
        new Vector3(10f, 0f, 10f),
        new Vector3(0f, 0f, 10f),
    };

    private static List<BaseboardWallInput> SideWalls()
    {
        return new List<BaseboardWallInput>
        {
            Wall("left", new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 10f)),
            Wall("right", new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 10f)),
            Wall("top", new Vector3(0f, 0f, 10f), new Vector3(10f, 0f, 10f)),
        };
    }

    [Test]
    public void OpenEdgeMeetingAnotherRoom_GetsOneStripRunningIntoTheEntrance()
    {
        List<BaseboardRun> strips = Build(Entrance, SideWalls(), Room(0f, 10f, -10f, 0.3f));

        Assert.That(strips, Has.Count.EqualTo(1));
        AssertSpan(strips[0], 0f, 10f);
        Assert.That(strips[0].Start.z, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(strips[0].InwardNormal.z, Is.EqualTo(1f).Within(Tolerance), "the strip runs into the entrance");
    }

    [Test]
    public void EdgeUnderAWall_GetsNoStripEvenWithADoorInIt()
    {
        List<BaseboardWallInput> walls = SideWalls();
        walls.Add(new BaseboardWallInput("bottom", new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), 1.5f, 0f, new[] { new Vector2(3f, 7f) }));

        List<BaseboardRun> strips = Build(Entrance, walls, Room(0f, 10f, -10f, 0.3f));

        Assert.That(strips, Is.Empty);
    }

    [Test]
    public void OpenEdgeWithNoRoomBeyond_GetsNoStrip()
    {
        List<BaseboardRun> strips = Build(Entrance, SideWalls(), Room(20f, 30f, -10f, 0f));

        Assert.That(strips, Is.Empty);
    }

    [Test]
    public void RoomDrawnFourCentimetresAway_StillCounts()
    {
        List<BaseboardRun> strips = Build(Entrance, SideWalls(), Room(0f, 10f, -10f, -0.4f));

        Assert.That(strips, Has.Count.EqualTo(1));
        AssertSpan(strips[0], 0f, 10f);
    }

    [Test]
    public void RoomAlongPartOfTheEdge_GetsAStripOnlyThere()
    {
        List<BaseboardRun> strips = Build(Entrance, SideWalls(), Room(0f, 5f, -10f, 0f));

        Assert.That(strips, Has.Count.EqualTo(1));
        AssertSpan(strips[0], 0f, 5f);
    }

    [Test]
    public void ClockwiseOutline_GivesTheSameStrip()
    {
        var clockwise = new List<Vector3>(Entrance);
        clockwise.Reverse();

        List<BaseboardRun> strips = Build(clockwise, SideWalls(), Room(0f, 10f, -10f, 0.3f));

        Assert.That(strips, Has.Count.EqualTo(1));
        AssertSpan(strips[0], 0f, 10f);
        Assert.That(strips[0].InwardNormal.z, Is.EqualTo(1f).Within(Tolerance));
    }

    [Test]
    public void StripMesh_IsAFlatBoxOfTheGivenWidthWithItsBackFace()
    {
        List<BaseboardRun> strips = Build(Entrance, SideWalls(), Room(0f, 10f, -10f, 0.3f));
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();

        BaseboardMeshGeometry.AppendRuns(strips, 0.1f, 2f, 0f, Vector3.zero, vertices, normals, uvs, triangles, includeBackFace: true);

        Assert.That(vertices, Has.Count.EqualTo(20), "front, top, two ends and back");
        Assert.That(normals.Exists(normal => normal.z < -0.99f), Is.True, "the back face looks at the other room");
        float maxZ = float.MinValue;
        float maxY = float.MinValue;
        foreach (Vector3 vertex in vertices)
        {
            maxZ = Mathf.Max(maxZ, vertex.z);
            maxY = Mathf.Max(maxY, vertex.y);
        }

        Assert.That(maxZ, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(maxY, Is.EqualTo(0.1f).Within(Tolerance));
    }

    private static List<BaseboardRun> Build(List<Vector3> entrance, List<BaseboardWallInput> walls, List<Vector3> neighbour)
    {
        var strips = new List<BaseboardRun>();
        EntranceThresholdLayoutXZ.BuildStrips(entrance, new List<IReadOnlyList<Vector3>> { neighbour }, walls, strips);
        return strips;
    }

    // A room spanning x from..to, z bottom..top.
    private static List<Vector3> Room(float fromX, float toX, float bottomZ, float topZ)
    {
        return new List<Vector3>
        {
            new Vector3(fromX, 0f, bottomZ),
            new Vector3(toX, 0f, bottomZ),
            new Vector3(toX, 0f, topZ),
            new Vector3(fromX, 0f, topZ),
        };
    }

    private static BaseboardWallInput Wall(string id, Vector3 start, Vector3 end)
    {
        return new BaseboardWallInput(id, start, end, 1.5f, 0f, null);
    }

    private static void AssertSpan(BaseboardRun strip, float fromX, float toX)
    {
        Assert.That(Mathf.Min(strip.Start.x, strip.End.x), Is.EqualTo(fromX).Within(Tolerance));
        Assert.That(Mathf.Max(strip.Start.x, strip.End.x), Is.EqualTo(toX).Within(Tolerance));
    }
}
