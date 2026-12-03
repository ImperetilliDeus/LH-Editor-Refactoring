using System.Collections.Generic;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Rooms in the web editing session follow the editor's room tools: a drawn outline becomes a hand-drawn room with
// the editor's defaults (or selects the room with the same outline), clicks pick the smallest room, corners refuse a
// crossing outline, and choosing a type writes its code. Deleting a room is the web's own addition.
public class RoomEditSessionTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void AddRoom_GivesAHandDrawnRoomWithTheEditorDefaultsThatSurvivesSaveAndReopen()
    {
        EditSession session = NewSession();

        Assert.That(session.AddRoom(Square(0f, 0f, 30f)), Is.Empty);

        LhWorkRoomDto room = session.Document.rooms[0];
        Assert.That(session.SelectedRoom, Is.EqualTo(0));
        Assert.That(room.name, Is.EqualTo(WallNames.RoomObjectName(0)));
        Assert.That(room.isManualRoom, Is.True);
        Assert.That(room.wallIds, Is.Empty);
        Assert.That(room.placementOffset.y, Is.EqualTo(0.01f).Within(Tolerance));
        Assert.That(room.floorTextureCode, Is.EqualTo(SceneExporter.Catalog.defaultFloorTextureCode));
        Assert.That(room.ceilingTextureCode, Is.EqualTo(SceneExporter.Catalog.defaultCeilingTextureCode));
        Assert.That(session.BuildPlan().Rooms[0].Area, Is.EqualTo(9f).Within(Tolerance), "30 x 30 units is 3 m x 3 m");

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        EditSession reopened = NewSession();
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.rooms, Has.Count.EqualTo(1));
        Assert.That(reopened.Save(out _), Is.EqualTo(saved));
    }

    [Test]
    public void AddRoom_RefusesACrossingOutlineAndSelectsAnIdenticalRoom()
    {
        EditSession session = NewSession();
        var bowTie = new List<Vector3> { Vector3.zero, new Vector3(10f, 0f, 10f), new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 10f) };

        Assert.That(session.AddRoom(bowTie), Is.Not.Empty);
        session.AddRoom(Square(0f, 0f, 10f));
        session.AddRoom(Square(20f, 0f, 10f));
        Assert.That(session.AddRoom(Square(0f, 0f, 10f)), Is.Empty);

        Assert.That(session.Document.rooms, Has.Count.EqualTo(2));
        Assert.That(session.SelectedRoom, Is.EqualTo(0));
    }

    [Test]
    public void RoomAt_PicksTheSmallestRoomAndSelectingAWallClearsTheRoom()
    {
        EditSession session = NewSession();
        session.AddRoom(Square(0f, 0f, 40f));
        session.AddRoom(Square(5f, 5f, 10f));
        session.AddWall(new Vector3(0f, 0f, -5f), new Vector3(10f, 0f, -5f));

        Assert.That(session.RoomAt(new Vector3(8f, 0f, 8f)), Is.EqualTo(1));
        Assert.That(session.RoomAt(new Vector3(30f, 0f, 30f)), Is.EqualTo(0));
        Assert.That(session.RoomAt(new Vector3(-5f, 0f, 0f)), Is.EqualTo(-1));

        session.SelectRoom(1);
        session.Select(0);
        Assert.That(session.SelectedRoom, Is.EqualTo(-1));
        Assert.That(session.SelectedWall, Is.EqualTo(0));
    }

    [Test]
    public void DragRoom_MovesEveryCorner()
    {
        EditSession session = NewSession();
        session.AddRoom(Square(0f, 0f, 10f));

        Assert.That(session.BeginRoomDrag(0, new Vector3(1f, 0f, 1f), default), Is.True);
        session.DragRoom(new Vector3(4f, 0f, 3f), default);
        session.EndRoomDrag();

        LhWorkVector3Dto first = session.Document.rooms[0].boundaryVertices[0];
        Assert.That(first.x, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(first.z, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void DragRoomVertex_SkipsACrossingFrameAndSnapsToTheGridWithAlt()
    {
        EditSession session = NewSession();
        session.AddRoom(Square(0f, 0f, 10f));
        session.SelectRoom(0);

        Assert.That(session.BeginRoomVertexDrag(2), Is.True);
        session.DragRoomVertex(new Vector3(12f, 0f, 14f), default);
        session.DragRoomVertex(new Vector3(-5f, 0f, 5f), default);
        LhWorkVector3Dto kept = session.Document.rooms[0].boundaryVertices[2];
        Assert.That(kept.x, Is.EqualTo(12f).Within(Tolerance), "the crossing frame leaves the last good shape");
        Assert.That(kept.z, Is.EqualTo(14f).Within(Tolerance));

        session.DragRoomVertex(new Vector3(18f, 0f, 22f), new EditModifiers { Grid = true });
        session.EndRoomDrag();
        LhWorkVector3Dto snapped = session.Document.rooms[0].boundaryVertices[2];
        Assert.That(snapped.x, Is.EqualTo(20f).Within(Tolerance));
        Assert.That(snapped.z, Is.EqualTo(20f).Within(Tolerance));
    }

    [Test]
    public void SnapRoomDrawPoint_SnapsOntoCornersDraftPointsAndWallLinesWithoutModifiers()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 20f), new Vector3(30f, 0f, 20f));
        session.AddRoom(Square(0f, 0f, 10f));
        var draft = new List<Vector3> { new Vector3(40f, 0f, 0f) };

        WallDrawSnapResult corner = session.SnapRoomDrawPoint(new Vector3(10.3f, 0f, 9.8f), null, draft, default, 1f);
        WallDrawSnapResult onWall = session.SnapRoomDrawPoint(new Vector3(15f, 0f, 20.4f), null, draft, default, 1f);
        WallDrawSnapResult draftPoint = session.SnapRoomDrawPoint(new Vector3(40.2f, 0f, 0.3f), null, draft, default, 1f);

        AssertPoint(corner, 10f, 10f, WallDrawSnapKind.Vertex);
        AssertPoint(onWall, 15f, 20f, WallDrawSnapKind.Wall);
        AssertPoint(draftPoint, 40f, 0f, WallDrawSnapKind.Vertex);
    }

    [Test]
    public void DragRoomVertex_WithASnapRadiusSnapsWithoutModifiersButNeverOntoItsOwnCorners()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 20f), new Vector3(30f, 0f, 20f));
        session.AddRoom(Square(0f, 0f, 10f));
        session.SelectRoom(0);

        session.BeginRoomVertexDrag(2);
        Vector3 wallEnd = session.DragRoomVertex(new Vector3(29.5f, 0f, 19.6f), default, 1f);
        WallDrawSnapKind wallEndKind = session.LastRoomVertexSnap.Kind;
        Vector3 nearOwnCorner = session.DragRoomVertex(new Vector3(0.4f, 0f, 10.3f), default, 1f);
        session.EndRoomDrag();

        Assert.That(wallEnd.x, Is.EqualTo(30f).Within(Tolerance));
        Assert.That(wallEnd.z, Is.EqualTo(20f).Within(Tolerance));
        Assert.That(wallEndKind, Is.EqualTo(WallDrawSnapKind.Vertex));
        Assert.That(nearOwnCorner.x, Is.GreaterThan(0.1f), "the corner next to it stays a separate corner");
    }

    private static void AssertPoint(WallDrawSnapResult result, float x, float z, WallDrawSnapKind kind)
    {
        Assert.That(result.Kind, Is.EqualTo(kind));
        Assert.That(result.Point.x, Is.EqualTo(x).Within(Tolerance));
        Assert.That(result.Point.z, Is.EqualTo(z).Within(Tolerance));
    }

    [Test]
    public void DragRoomVertex_WithShiftLandsOnTheClosestWallFace()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 20f), new Vector3(30f, 0f, 20f));
        session.AddRoom(Square(0f, 0f, 10f));
        session.SelectRoom(0);

        session.BeginRoomVertexDrag(2);
        session.DragRoomVertex(new Vector3(12f, 0f, 17f), new EditModifiers { Axis = true });
        session.EndRoomDrag();

        LhWorkVector3Dto corner = session.Document.rooms[0].boundaryVertices[2];
        Assert.That(corner.x, Is.EqualTo(12f).Within(Tolerance));
        Assert.That(corner.z, Is.EqualTo(20f - 0.75f).Within(Tolerance), "the near face of a 1.5 thick wall");
    }

    [Test]
    public void Metadata_TypeWritesItsCodeAndBlankTexturesFallBackToTheDefaults()
    {
        EditSession session = NewSession();
        session.AddRoom(Square(0f, 0f, 10f));
        LhWebRoomType type = SceneExporter.Catalog.roomTypes.Find(entry => !string.IsNullOrWhiteSpace(entry.name))!;

        Assert.That(session.SetRoomMetadata("거실", "77", "N1", "F005", "C005"), Is.True);
        Assert.That(session.SetRoomType(type.name.Trim()), Is.True);
        LhWorkRoomDto room = session.Document.rooms[0];
        Assert.That(room.name, Is.EqualTo("거실"));
        Assert.That(room.roomTypeKey, Is.EqualTo(type.name.Trim()));
        Assert.That(room.roomCode, Is.EqualTo(type.code.ToString()), "the type's code replaces the typed one");
        Assert.That(room.roomNativeCode, Is.EqualTo("N1"));

        session.SetRoomType("없는 종류");
        session.SetRoomMetadata(null, null, null, " ", "");
        Assert.That(room.roomCode, Is.EqualTo(type.code.ToString()), "an unknown type keeps the code");
        Assert.That(room.floorTextureCode, Is.EqualTo(SceneExporter.Catalog.defaultFloorTextureCode));
        Assert.That(room.ceilingTextureCode, Is.EqualTo(SceneExporter.Catalog.defaultCeilingTextureCode));

        Assert.That(session.SetRoomBaseboardMode((int)BaseboardMode.ForceOff), Is.True);
        Assert.That(room.baseboardMode, Is.EqualTo((int)BaseboardMode.ForceOff));
        Assert.That(session.SetRoomBaseboardMode(7), Is.False);
    }

    [Test]
    public void DeleteSelectedRoom_RemovesOnlyThatRoom()
    {
        EditSession session = NewSession();
        session.AddRoom(Square(0f, 0f, 10f));
        session.AddRoom(Square(20f, 0f, 10f));
        session.SelectRoom(0);

        Assert.That(session.DeleteSelectedRoom(), Is.True);

        Assert.That(session.Document.rooms, Has.Count.EqualTo(1));
        Assert.That(session.Document.rooms[0].boundaryVertices[0].x, Is.EqualTo(20f).Within(Tolerance));
        Assert.That(session.SelectedRoom, Is.EqualTo(-1));
        Assert.That(session.DeleteSelectedRoom(), Is.False);
    }

    [Test]
    public void EditApi_AddsARoomFromFlatPointsAndListsRoomTypes()
    {
        EditApi.New();
        using JsonDocument added = JsonDocument.Parse(EditApi.AddRoom("[0,0,10,0,10,10,0,10]"));
        using JsonDocument types = JsonDocument.Parse(EditApi.RoomTypes());
        using JsonDocument at = JsonDocument.Parse(EditApi.RoomAt(5, 5));

        Assert.That(added.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(added.RootElement.GetProperty("plan").GetProperty("selectedRoom").GetInt32(), Is.EqualTo(0));
        Assert.That(types.RootElement.GetProperty("roomTypes").GetArrayLength(), Is.GreaterThan(0));
        Assert.That(at.RootElement.GetProperty("index").GetInt32(), Is.EqualTo(0));
    }

    private static EditSession NewSession()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        return session;
    }

    private static List<Vector3> Square(float x, float z, float size)
    {
        return new List<Vector3>
        {
            new Vector3(x, 0f, z),
            new Vector3(x + size, 0f, z),
            new Vector3(x + size, 0f, z + size),
            new Vector3(x, 0f, z + size),
        };
    }
}
