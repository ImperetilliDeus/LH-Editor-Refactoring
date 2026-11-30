using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WallSideXZTests
{
    // Room spanning x 0..4, z 0..3 (counter-clockwise).
    private static readonly IReadOnlyList<Vector3> Room = new List<Vector3>
    {
        new Vector3(0f, 0f, 0f),
        new Vector3(4f, 0f, 0f),
        new Vector3(4f, 0f, 3f),
        new Vector3(0f, 0f, 3f),
    };

    [Test]
    public void RightNormal_PointsToTheRightOfTheDrawingDirection()
    {
        Vector3 normal = WallSideXZ.RightNormal(Vector3.right);

        Assert.That(normal.x, Is.EqualTo(0f).Within(0.0001f));
        Assert.That(normal.z, Is.EqualTo(-1f).Within(0.0001f));
    }

    [Test]
    public void ResolveRoomSide_DependsOnDrawingDirection()
    {
        // Wall along the room's bottom edge (z = 0); the room lies at +Z.
        Vector3 point = new Vector3(2f, 0f, 0f);
        IReadOnlyList<IReadOnlyList<Vector3>> rooms = new[] { Room };

        Assert.That(WallSideXZ.ResolveRoomSide(point, Vector3.right, 0.15f, rooms), Is.EqualTo(WallSide.Left));
        Assert.That(WallSideXZ.ResolveRoomSide(point, Vector3.left, 0.15f, rooms), Is.EqualTo(WallSide.Right));
    }

    [Test]
    public void ResolveRoomSide_WorksWhenRoomIsDrawnOnTheWallFace()
    {
        // Wall centerline at z = -0.1 with thickness 0.2: the room edge sits on the wall's inner face.
        Vector3 point = new Vector3(2f, 0f, -0.1f);

        Assert.That(
            WallSideXZ.ResolveRoomSide(point, Vector3.right, 0.15f, new[] { Room }),
            Is.EqualTo(WallSide.Left));
    }

    [Test]
    public void ResolveRoomSide_ReportsBothForPartitionAndNoneWithoutRooms()
    {
        IReadOnlyList<Vector3> otherRoom = new List<Vector3>
        {
            new Vector3(0f, 0f, -3f),
            new Vector3(4f, 0f, -3f),
            new Vector3(4f, 0f, 0f),
            new Vector3(0f, 0f, 0f),
        };
        Vector3 point = new Vector3(2f, 0f, 0f);

        Assert.That(WallSideXZ.ResolveRoomSide(point, Vector3.right, 0.15f, new[] { Room, otherRoom }), Is.EqualTo(WallSide.Both));
        Assert.That(WallSideXZ.ResolveRoomSide(point, Vector3.right, 0.15f, new IReadOnlyList<Vector3>[0]), Is.EqualTo(WallSide.None));
        Assert.That(WallSideXZ.ResolveRoomSide(new Vector3(10f, 0f, 10f), Vector3.right, 0.15f, new[] { Room }), Is.EqualTo(WallSide.None));
    }

    [Test]
    public void ResolveRoomSide_HandlesDiagonalWalls()
    {
        // Wall along the room's right edge going up (+Z) at x = 4: the room is on the left (-X side).
        Vector3 point = new Vector3(4f, 0f, 1.5f);

        Assert.That(WallSideXZ.ResolveRoomSide(point, new Vector3(0f, 0f, 1f), 0.15f, new[] { Room }), Is.EqualTo(WallSide.Left));
        Assert.That(
            WallSideXZ.ResolveRoomSide(new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, 1f).normalized, 0.15f, new[] { Room }),
            Is.EqualTo(WallSide.Both));
    }
}
