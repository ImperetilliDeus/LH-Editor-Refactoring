using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins which doors get a sill and where it lies; the same file also runs in core/LH.Core.Tests.
public class DoorSillLayoutXZTests
{
    private const float Tolerance = 0.0001f;
    private const float Thickness = 1.5f;

    // Two 10 x 10 rooms side by side, drawn on the centerline of the wall x = 10 between them.
    private static readonly List<Vector3> Left = Square(0f, 10f);
    private static readonly List<Vector3> Right = Square(10f, 20f);

    // The shared wall runs up the z axis at x = 10 with a door from z = 3 to z = 7.
    private static List<BaseboardWallInput> SharedWallWithDoor()
    {
        return new List<BaseboardWallInput>
        {
            new BaseboardWallInput(
                "shared",
                new Vector3(10f, 0f, 0f),
                new Vector3(10f, 0f, 10f),
                Thickness,
                0.01f,
                new[] { new Vector2(3f, 7f) },
                new[] { new WallOpeningSpan(3f, 7f, 0.01f, 21.01f, true) }),
        };
    }

    [Test]
    public void DoorOfASillRoom_GetsOneSillAcrossTheWholeWall()
    {
        List<DoorSill> sills = Build(1, new[] { Left, Right }, new[] { false, true }, SharedWallWithDoor());

        Assert.That(sills, Has.Count.EqualTo(1));
        DoorSill sill = sills[0];
        Assert.That(sill.Depth, Is.EqualTo(Thickness).Within(Tolerance));
        Assert.That(Mathf.Min(sill.Run.Start.z, sill.Run.End.z), Is.EqualTo(3f).Within(Tolerance));
        Assert.That(Mathf.Max(sill.Run.Start.z, sill.Run.End.z), Is.EqualTo(7f).Within(Tolerance));
        Assert.That(sill.Run.BottomY, Is.EqualTo(0.01f).Within(Tolerance));

        // From one wall face across to the other.
        float frontX = sill.Run.Start.x + sill.Run.InwardNormal.x * sill.Depth;
        Assert.That(Mathf.Min(sill.Run.Start.x, frontX), Is.EqualTo(10f - Thickness * 0.5f).Within(Tolerance));
        Assert.That(Mathf.Max(sill.Run.Start.x, frontX), Is.EqualTo(10f + Thickness * 0.5f).Within(Tolerance));
    }

    [Test]
    public void TheOtherRoomOfThatDoor_GetsNoSill()
    {
        List<DoorSill> sills = Build(0, new[] { Left, Right }, new[] { false, true }, SharedWallWithDoor());

        Assert.That(sills, Is.Empty);
    }

    [Test]
    public void DoorBetweenOrdinaryRooms_GetsNoSill()
    {
        List<bool> none = new List<bool> { false, false };

        Assert.That(Build(0, new[] { Left, Right }, none, SharedWallWithDoor()), Is.Empty);
        Assert.That(Build(1, new[] { Left, Right }, none, SharedWallWithDoor()), Is.Empty);
    }

    [Test]
    public void DoorBetweenTwoSillRooms_GetsASingleSillInTheFirstRoom()
    {
        List<bool> both = new List<bool> { true, true };

        Assert.That(Build(0, new[] { Left, Right }, both, SharedWallWithDoor()), Has.Count.EqualTo(1));
        Assert.That(Build(1, new[] { Left, Right }, both, SharedWallWithDoor()), Is.Empty);
    }

    [Test]
    public void SillRoomDrawnOnTheWallFace_StillGetsTheSill()
    {
        List<Vector3> rightOnFace = Square(10f + Thickness * 0.5f, 20f);

        List<DoorSill> sills = Build(1, new[] { Left, rightOnFace }, new[] { false, true }, SharedWallWithDoor());

        Assert.That(sills, Has.Count.EqualTo(1));
    }

    [Test]
    public void WindowOrPlainWall_GetsNoSill()
    {
        var walls = new List<BaseboardWallInput>
        {
            // A floor-level window cuts the baseboard but is not a door.
            new BaseboardWallInput(
                "shared",
                new Vector3(10f, 0f, 0f),
                new Vector3(10f, 0f, 10f),
                Thickness,
                0f,
                new[] { new Vector2(3f, 7f) },
                new[] { new WallOpeningSpan(3f, 7f, 0f, 21f, false) }),
        };

        Assert.That(Build(1, new[] { Left, Right }, new[] { false, true }, walls), Is.Empty);
    }

    private static List<DoorSill> Build(
        int roomIndex,
        IReadOnlyList<IReadOnlyList<Vector3>> rooms,
        IReadOnlyList<bool> sillRooms,
        IReadOnlyList<BaseboardWallInput> walls)
    {
        var results = new List<DoorSill>();
        DoorSillLayoutXZ.BuildSills(roomIndex, rooms, sillRooms, walls, results);
        return results;
    }

    private static List<Vector3> Square(float minX, float maxX)
    {
        return new List<Vector3>
        {
            new Vector3(minX, 0f, 0f),
            new Vector3(maxX, 0f, 0f),
            new Vector3(maxX, 0f, 10f),
            new Vector3(minX, 0f, 10f),
        };
    }
}
