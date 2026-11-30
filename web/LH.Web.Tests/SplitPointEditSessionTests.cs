using System.Collections.Generic;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Split points in the web editing session follow the editor: a split gives two new walls whose shared ends are
// split points, a split point slides only along its wall line and out of openings, and releasing it past an opening
// hands the opening over to the plain wall's side. The numbers match HandleManagerDragTests; the web uses the
// scene's side wall (0) where those tests use 1.
public class SplitPointEditSessionTests
{
    private const float Tolerance = 1e-4f;
    private const string DoorKey = "NOT_IN_CATALOG";

    [Test]
    public void SplitWall_GivesTwoNewWallsSharingASplitVertexAndUpdatesTheRooms()
    {
        EditSession session = OpenWalls(Wall("w", -5f, 10f, 1, 2));
        session.Document.rooms.Add(new LhWorkRoomDto { name = "r", wallIds = new List<string> { "w" }, baseboardExcludedWallIds = new List<string> { "w" } });

        Assert.That(session.SplitWall(0, new Vector3(4f, 0f, 3f)), Is.Empty);

        List<LhWorkWallDto> walls = session.Document.walls;
        Assert.That(walls, Has.Count.EqualTo(2));
        LhWorkWallDto first = walls[0];
        LhWorkWallDto second = walls[1];
        AssertX(first.start, -5f);
        AssertX(first.end, 4f);
        AssertX(second.start, 4f);
        AssertX(second.end, 10f);
        Assert.That(first.startVertexId, Is.EqualTo(1));
        Assert.That(second.endVertexId, Is.EqualTo(2));
        Assert.That(first.endVertexId, Is.GreaterThan(0));
        Assert.That(second.startVertexId, Is.EqualTo(first.endVertexId));
        Assert.That(first.endSplitPoint && second.startSplitPoint, Is.True);
        Assert.That(first.startSplitPoint || second.endSplitPoint, Is.False);
        Assert.That(first.id, Is.Not.EqualTo("w"));
        Assert.That(session.SelectedWall, Is.EqualTo(0));
        Assert.That(session.Document.rooms[0].wallIds, Is.EqualTo(new[] { first.id, second.id }));
        Assert.That(session.Document.rooms[0].baseboardExcludedWallIds, Is.EqualTo(new[] { first.id, second.id }));
        Assert.That(session.BuildPlan().Handles.Find(handle => handle.VertexId == first.endVertexId)!.IsSplitPoint, Is.True);
    }

    [Test]
    public void SplitWall_WithOpenings_PartitionsThemAndRefusesASplitInsideOne()
    {
        LhWorkWallDto wall = Wall("w", 0f, 20f, 1, 2);
        wall.openings.Add(Door(5f, 2f));
        wall.openings.Add(Door(15f, 2f));
        EditSession session = OpenWalls(wall);

        Assert.That(session.SplitWall(0, new Vector3(5.5f, 0f, 0f)), Is.Not.Empty);
        Assert.That(session.Document.walls, Has.Count.EqualTo(1));

        Assert.That(session.SplitWall(0, new Vector3(10f, 0f, 0f)), Is.Empty);

        List<LhWorkWallDto> walls = session.Document.walls;
        Assert.That(walls, Has.Count.EqualTo(2));
        Assert.That(walls[0].openings, Has.Count.EqualTo(1));
        Assert.That(walls[0].openings[0].centerDistance, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(walls[1].openings, Has.Count.EqualTo(1));
        Assert.That(walls[1].openings[0].centerDistance, Is.EqualTo(5f).Within(Tolerance), "measured from the split");
    }

    [Test]
    public void SplitPointDrag_SlidesAlongTheLineAndProjectsAnOffLinePoint()
    {
        EditSession session = OpenWalls(
            Wall("a", 0f, 3f, 1, 2, endSplit: true),
            Wall("b", 3f, 6f, 2, 3, startSplit: true, endSplit: true),
            Wall("c", 6f, 10f, 3, 4, startSplit: true));

        Assert.That(session.BeginDrag(2), Is.True);
        Vector3 point = session.Drag(new Vector3(4.5f, 0f, 2f), new EditModifiers { Grid = true });
        session.EndDrag();

        AssertXZ(point, 4.5f, 0f);
        AssertX(session.Document.walls[0].end, 4.5f);
        AssertX(session.Document.walls[1].start, 4.5f);
        AssertX(session.Document.walls[1].end, 6f);
        AssertX(session.Document.walls[2].start, 6f);
        Assert.That(session.Document.walls[0].endVertexId, Is.EqualTo(2), "a split point never merges");
    }

    [Test]
    public void SplitPointDrag_StopsShortOfTheFarEndsOfItsLine()
    {
        EditSession session = OpenWalls(
            Wall("a", 0f, 3f, 1, 2, endSplit: true),
            Wall("b", 3f, 6f, 2, 3, startSplit: true));

        session.BeginDrag(2);
        session.Drag(new Vector3(9f, 0f, 0f), default);
        session.EndDrag();

        AssertX(session.Document.walls[0].end, 5.99f);
        AssertX(session.Document.walls[1].end, 6f);
    }

    [Test]
    public void SplitPointNextToAWallWithOpenings_IsPushedOutOfTheOpening()
    {
        EditSession session = OpenSplitNextToContainer();

        session.BeginDrag(11);
        Vector3 point = session.Drag(new Vector3(4.5f, 0f, 0f), default);

        AssertXZ(point, 3.99f, 0f);
        AssertX(session.Document.walls[0].end, 3.99f);
        AssertX(session.Document.walls[1].start, 3.99f);
        LhWorkOpeningDto door = session.Document.walls[1].openings[0];
        Assert.That(door.centerDistance - door.width * 0.5f, Is.GreaterThanOrEqualTo(0.011f - Tolerance), "a wall piece stays beside the door");
    }

    [Test]
    public void SplitPointNextToAWallWithOpenings_ReleasedPastTheOpening_RepartitionsIt()
    {
        EditSession session = OpenSplitNextToContainer();
        session.Document.rooms.Add(new LhWorkRoomDto { name = "r", wallIds = new List<string> { "plain", "doors" } });

        session.BeginDrag(11);
        session.Drag(new Vector3(6.5f, 0f, 0f), default);
        LhWorkOpeningDto squeezed = session.Document.walls[1].openings[0];
        Assert.That(squeezed.centerDistance - squeezed.width * 0.5f, Is.GreaterThanOrEqualTo(0f), "squeezed into the shortened wall while dragging");
        session.EndDrag();

        List<LhWorkWallDto> walls = session.Document.walls;
        Assert.That(walls, Has.Count.EqualTo(2));
        LhWorkWallDto merged = walls[0];
        LhWorkWallDto tail = walls[1];
        AssertX(merged.start, -4f);
        AssertX(merged.end, 6.5f);
        Assert.That(merged.startVertexId, Is.EqualTo(21));
        Assert.That(merged.endVertexId, Is.EqualTo(11));
        Assert.That(merged.endSplitPoint, Is.True);
        Assert.That(merged.openings, Has.Count.EqualTo(1));
        Assert.That(merged.openings[0].centerDistance, Is.EqualTo(9f).Within(Tolerance));
        AssertX(tail.start, 6.5f);
        AssertX(tail.end, 10f);
        Assert.That(tail.startVertexId, Is.EqualTo(11));
        Assert.That(tail.endVertexId, Is.EqualTo(12));
        Assert.That(tail.startSplitPoint, Is.True);
        Assert.That(tail.openings, Is.Empty);
        Assert.That(session.Document.rooms[0].wallIds, Is.EqualTo(new[] { merged.id, tail.id }));
    }

    [Test]
    public void SplitPointBetweenTwoWallsWithOpenings_StopsWhereTheOpeningStillFits()
    {
        LhWorkWallDto first = Wall("first", 0f, 10f, 11, 12, endSplit: true);
        first.openings.Add(Door(5f, 2f));
        LhWorkWallDto second = Wall("second", 10f, 20f, 12, 13, startSplit: true);
        second.openings.Add(Door(8f, 2f));
        EditSession session = OpenWalls(first, second);

        session.BeginDrag(12);
        Vector3 limited = session.Drag(new Vector3(1.5f, 0f, 0f), default);
        Vector3 clear = session.Drag(new Vector3(7f, 0f, 0f), default);
        session.EndDrag();

        AssertXZ(limited, 2.022f, 0f);
        AssertXZ(clear, 7f, 0f);
        AssertX(session.Document.walls[0].end, 7f);
        AssertX(session.Document.walls[1].start, 7f);
        Assert.That(session.Document.walls[0].openings[0].centerDistance, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(session.Document.walls[1].openings[0].centerDistance, Is.EqualTo(11f).Within(Tolerance), "the door keeps its place at 18");
    }

    [Test]
    public void EditApi_SplitWallReturnsThePlan()
    {
        EditApi.New();
        EditApi.AddWall(0, 0, 10, 0);
        using JsonDocument split = JsonDocument.Parse(EditApi.SplitWall(0, 4, 0));
        using JsonDocument missing = JsonDocument.Parse(EditApi.SplitWall(5, 4, 0));

        Assert.That(split.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(split.RootElement.GetProperty("plan").GetProperty("walls").GetArrayLength(), Is.EqualTo(2));
        Assert.That(missing.RootElement.GetProperty("ok").GetBoolean(), Is.False);
    }

    [Test]
    public void SplitPointDraggedPastTheOpening_ThePlanShowsTheReleaseResultWhileDragging()
    {
        EditSession session = OpenSplitNextToContainer();

        session.BeginDrag(11);
        session.Drag(new Vector3(6.5f, 0f, 0f), default);
        FloorPlan preview = session.BuildPlan();

        Assert.That(session.Document.walls[1].openings, Has.Count.EqualTo(1), "the document changes only on release");
        Assert.That(session.Document.walls[0].id, Is.EqualTo("plain"));
        Assert.That(preview.Walls, Has.Count.EqualTo(2));
        PlanWall withDoor = preview.Walls.Find(wall => wall.Openings.Count == 1)!;
        Assert.That(withDoor.Openings[0].Center.X, Is.EqualTo(5f).Within(Tolerance), "the door stays where it was");
        Assert.That(withDoor.Length, Is.EqualTo(10.5f).Within(Tolerance));

        session.EndDrag();
        PlanWall released = session.BuildPlan().Walls.Find(wall => wall.Openings.Count == 1)!;
        Assert.That(released.Openings[0].Center.X, Is.EqualTo(5f).Within(Tolerance));
    }

    [Test]
    public void OuterEndOfAWallWithOpeningsBeforeASplitPoint_TakesTheCornerWallAlong()
    {
        LhWorkWallDto doors = Wall("doors", 0f, 10f, 1, 2, endSplit: true);
        doors.openings.Add(Door(5f, 2f));
        LhWorkWallDto plain = Wall("plain", 10f, 14f, 2, 3, startSplit: true);
        LhWorkWallDto corner = new LhWorkWallDto
        {
            id = "corner",
            start = LhWorkVector3Dto.FromVector3(new Vector3(0f, 0f, -10f)),
            end = LhWorkVector3Dto.FromVector3(Vector3.zero),
            thickness = 1.5f,
            height = 22f,
            centerY = 11.01f,
            startVertexId = 4,
            endVertexId = 1,
            openings = new List<LhWorkOpeningDto>(),
        };
        EditSession session = OpenWalls(doors, plain, corner);

        session.BeginDrag(1);
        session.Drag(new Vector3(-7f, 0f, 0f), default);
        session.EndDrag();

        AssertX(session.Document.walls[0].start, -7f);
        AssertX(session.Document.walls[1].end, 14f);
        Assert.That(session.Document.walls[2].end.x, Is.EqualTo(-7f).Within(Tolerance), "the corner wall stays joined");
        Assert.That(session.Document.walls[2].end.z, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(session.Document.walls[2].start.z, Is.EqualTo(-10f).Within(Tolerance));
    }

    [TestCase(-10f, 8f)]
    [TestCase(-2f, 0f)]
    [TestCase(-14f, -6f)]
    public void OuterEndOfAPlainWallBeforeASplitPoint_KeepsTheChainJoinedAtTheSplit(float x, float z)
    {
        LhWorkWallDto plain = Wall("plain", -10f, 0f, 21, 11, endSplit: true);
        LhWorkWallDto doors = Wall("doors", 0f, 10f, 11, 12, startSplit: true);
        doors.openings.Add(Door(5f, 2f));
        EditSession session = OpenWalls(plain, doors);

        session.BeginDrag(21);
        session.Drag(new Vector3(x, 0f, z), default);
        session.EndDrag();

        LhWorkWallDto first = session.Document.walls[0];
        LhWorkWallDto second = session.Document.walls[1];
        Assert.That(first.start.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(first.start.z, Is.EqualTo(z).Within(Tolerance));
        Assert.That(first.end.x, Is.EqualTo(second.start.x).Within(Tolerance), "joined at the split point");
        Assert.That(first.end.z, Is.EqualTo(second.start.z).Within(Tolerance), "joined at the split point");
        AssertX(second.end, 10f);
        LhWorkOpeningDto door = second.openings[0];
        float length = Vector3.Distance(second.start.ToVector3(), second.end.ToVector3());
        Assert.That(door.centerDistance - door.width * 0.5f, Is.GreaterThanOrEqualTo(-Tolerance));
        Assert.That(door.centerDistance + door.width * 0.5f, Is.LessThanOrEqualTo(length + Tolerance));
    }

    // A plain wall -4..0 whose end 11 is a split point shared with a 0..10 wall holding a 2 wide door at 5.
    private static EditSession OpenSplitNextToContainer()
    {
        LhWorkWallDto plain = Wall("plain", -4f, 0f, 21, 11, endSplit: true);
        LhWorkWallDto doors = Wall("doors", 0f, 10f, 11, 12, startSplit: true);
        doors.openings.Add(Door(5f, 2f));
        return OpenWalls(plain, doors);
    }

    private static EditSession OpenWalls(params LhWorkWallDto[] walls)
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.AddRange(walls);
        var session = new EditSession(SceneExporter.Catalog);
        Assert.That(session.Open(LhWorkStateJson.ToJson(state, false)), Is.Empty);
        return session;
    }

    private static LhWorkWallDto Wall(string id, float x1, float x2, int startId, int endId, bool startSplit = false, bool endSplit = false)
    {
        return new LhWorkWallDto
        {
            id = id,
            start = LhWorkVector3Dto.FromVector3(new Vector3(x1, 0f, 0f)),
            end = LhWorkVector3Dto.FromVector3(new Vector3(x2, 0f, 0f)),
            thickness = 1.5f,
            height = 22f,
            centerY = 11.01f,
            startVertexId = startId,
            endVertexId = endId,
            startSplitPoint = startSplit,
            endSplitPoint = endSplit,
            openings = new List<LhWorkOpeningDto>(),
        };
    }

    private static LhWorkOpeningDto Door(float centerDistance, float width)
    {
        return new LhWorkOpeningDto
        {
            type = "Door",
            doorTypeKey = DoorKey,
            centerDistance = centerDistance,
            width = width,
            height = 20f,
            depth = 0.5f,
            bottomY = 0.01f,
        };
    }

    private static void AssertX(LhWorkVector3Dto point, float x)
    {
        Assert.That(point.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(point.z, Is.EqualTo(0f).Within(Tolerance));
    }

    private static void AssertXZ(Vector3 point, float x, float z)
    {
        Assert.That(point.x, Is.EqualTo(x).Within(Tolerance), "x");
        Assert.That(point.z, Is.EqualTo(z).Within(Tolerance), "z");
    }
}
