using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// The selected room's wall lists in the web editing session follow the editor's room wall authoring panel: ticking a
// wall saves the room's walls as picked by hand, switching a wall's baseboard off stores it as excluded, and only
// walls the room's baseboard runs along can be switched. Finding the walls around the room is the web's own addition.
public class RoomWallListEditSessionTests
{
    [Test]
    public void Rows_ListEveryWallWithItsRoomUseAndBaseboard()
    {
        EditSession session = SessionWithBoxRoom();
        session.AddRoom(Square(100f, 0f, 30f));
        session.SetRoomWall(0, true);
        session.SelectRoom(0);

        List<PlanRoomWallRow> rows = session.RoomWallRows();

        Assert.That(rows, Has.Count.EqualTo(5));
        Assert.That(rows.Select(row => row.Name), Is.Ordered.Using((IComparer<string>)System.StringComparer.Ordinal));
        PlanRoomWallRow first = rows.Single(row => row.WallIndex == 0);
        Assert.That(first.Length, Is.EqualTo(30f).Within(1e-4f));
        Assert.That(first.OtherRoomCount, Is.EqualTo(1), "the second room picked it");
        Assert.That(first.InRoom, Is.False, "a drawn room has no automatic walls");
        Assert.That(first.BaseboardCandidate, Is.True);
        Assert.That(first.HasBaseboard, Is.True);
        PlanRoomWallRow far = rows.Single(row => row.WallIndex == 4);
        Assert.That(far.BaseboardCandidate, Is.False);
        Assert.That(session.RoomWallRows().Count, Is.EqualTo(5));
        session.SelectRoom(-1);
        Assert.That(session.RoomWallRows(), Is.Empty);
    }

    [Test]
    public void TickingWalls_MakesAHandPickedListThatSurvivesSaveAndReopen()
    {
        EditSession session = SessionWithBoxRoom();
        string[] ids = session.Document.walls.Select(wall => wall.id).ToArray();

        Assert.That(session.SetRoomWall(0, true), Is.True);
        Assert.That(session.SetRoomWall(2, true), Is.True);
        Assert.That(session.SetRoomWall(0, false), Is.True);
        Assert.That(session.SetRoomWall(99, true), Is.False);

        LhWorkRoomDto room = session.Document.rooms[0];
        Assert.That(room.manualWallSelectionEnabled, Is.True);
        Assert.That(room.manualWallIds, Is.EqualTo(new[] { ids[2] }));
        Assert.That(session.BuildPlan().RoomWallIndices, Is.EqualTo(new[] { 2 }));
        Assert.That(session.BuildPlan().Rooms[0].ManualWallSelection, Is.True);

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        var reopened = new EditSession(SceneExporter.Catalog);
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.rooms[0].manualWallSelectionEnabled, Is.True);
        Assert.That(reopened.Document.rooms[0].manualWallIds, Is.EqualTo(new[] { ids[2] }));
    }

    [Test]
    public void FindPerimeterWalls_PicksTheWallsAlongTheRoomAndAutomaticGoesBack()
    {
        EditSession session = SessionWithBoxRoom();

        Assert.That(session.FindRoomPerimeterWalls(), Is.EqualTo(4));
        Assert.That(session.BuildPlan().RoomWallIndices, Is.EquivalentTo(new[] { 0, 1, 2, 3 }), "the far wall is not picked");

        Assert.That(session.UseAutomaticRoomWalls(), Is.True);
        LhWorkRoomDto room = session.Document.rooms[0];
        Assert.That(room.manualWallSelectionEnabled, Is.False);
        Assert.That(room.manualWallIds, Is.Empty);
        Assert.That(session.BuildPlan().RoomWallIndices, Is.Empty);

        session.SelectRoom(-1);
        Assert.That(session.FindRoomPerimeterWalls(), Is.EqualTo(-1));
    }

    [Test]
    public void FindPerimeterWalls_WithoutWallsAroundTheRoomChangesNothing()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddRoom(Square(0f, 0f, 30f));

        Assert.That(session.FindRoomPerimeterWalls(), Is.EqualTo(0));
        Assert.That(session.Document.rooms[0].manualWallSelectionEnabled, Is.False);
    }

    [Test]
    public void SwitchingABaseboardOff_ExcludesTheWallAndOnClearsIt()
    {
        EditSession session = SessionWithBoxRoom();
        string id = session.Document.walls[1].id;

        Assert.That(session.SetRoomWallBaseboard(1, false), Is.True);
        Assert.That(session.Document.rooms[0].baseboardExcludedWallIds, Is.EqualTo(new[] { id }));
        FloorPlan plan = session.BuildPlan();
        Assert.That(plan.RoomBaseboardCandidateIndices, Is.EquivalentTo(new[] { 0, 1, 2, 3 }));
        Assert.That(plan.RoomBaseboardWallIndices, Is.EquivalentTo(new[] { 0, 2, 3 }));

        Assert.That(session.SetRoomWallBaseboard(1, true), Is.True);
        Assert.That(session.Document.rooms[0].baseboardExcludedWallIds, Is.Empty);
        Assert.That(session.SetRoomWallBaseboard(4, false), Is.False, "the far wall carries no baseboard of this room");
    }

    [Test]
    public void ADoorAcrossTheWholeWall_LeavesItWithoutABaseboard()
    {
        EditSession session = SessionWithBoxRoom();
        LhWorkWallDto wall = session.Document.walls[0];
        wall.openings.Add(new LhWorkOpeningDto { type = "Door", centerDistance = 15f, width = 40f, height = 10f, bottomY = 0.5f });

        Assert.That(session.BuildPlan().RoomBaseboardCandidateIndices, Is.EquivalentTo(new[] { 1, 2, 3 }));
        Assert.That(session.SetRoomWallBaseboard(0, false), Is.False);
    }

    [Test]
    public void BaseboardEligibility_FollowsTheRoomMode()
    {
        EditSession session = SessionWithBoxRoom();

        Assert.That(session.BuildPlan().RoomBaseboardEligible, Is.False, "an untyped room stays bare");
        session.Document.rooms[0].roomTypeKey = "욕실1";
        Assert.That(session.BuildPlan().RoomBaseboardEligible, Is.False, "the catalog keywords keep bathrooms bare");
        Assert.That(session.RoomBaseboardExcludingKeyword(0), Is.EqualTo("욕실"));
        session.SetRoomBaseboardMode((int)BaseboardMode.ForceOn);
        Assert.That(session.BuildPlan().RoomBaseboardEligible, Is.True);
    }

    [Test]
    public void Export_ListsThePickedWallsForTheRoom()
    {
        EditSession session = SessionWithBoxRoom();
        string? before = session.Save(out _);
        session.FindRoomPerimeterWalls();
        string? after = session.Save(out string error);
        Assert.That(after, Is.Not.Null, error);

        Assert.That(RoomWallCount(before!), Is.EqualTo(0));
        Assert.That(RoomWallCount(after!), Is.EqualTo(4));
    }

    [Test]
    public void EditApi_ReturnsTheRowsWithEveryChange()
    {
        EditApi.New();
        EditApi.AddWall(0, 0, 30, 0);
        EditApi.AddRoom("[0,0,30,0,30,30,0,30]");
        using JsonDocument rows = JsonDocument.Parse(EditApi.RoomWallRows());
        using JsonDocument ticked = JsonDocument.Parse(EditApi.SetRoomWall(0, true));
        using JsonDocument found = JsonDocument.Parse(EditApi.FindRoomPerimeterWalls());
        using JsonDocument off = JsonDocument.Parse(EditApi.SetRoomWallBaseboard(0, false));

        Assert.That(rows.RootElement.GetProperty("roomWallRows").GetArrayLength(), Is.EqualTo(1));
        Assert.That(ticked.RootElement.GetProperty("roomWallRows")[0].GetProperty("inRoom").GetBoolean(), Is.True);
        Assert.That(ticked.RootElement.GetProperty("plan").GetProperty("roomWallIndices")[0].GetInt32(), Is.EqualTo(0));
        Assert.That(found.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(off.RootElement.GetProperty("roomWallRows")[0].GetProperty("hasBaseboard").GetBoolean(), Is.False);
    }

    private static int RoomWallCount(string lhscene)
    {
        SceneExportResult result = SceneExporter.Export(lhscene, "extended");
        Assert.That(result.Ok, Is.True, result.Error + string.Join(" ", result.Errors));
        using JsonDocument scene = JsonDocument.Parse(result.Json);
        JsonElement room = scene.RootElement.GetProperty("roomData")[0];
        return room.TryGetProperty("walls", out JsonElement walls) && walls.ValueKind == JsonValueKind.Array ? walls.GetArrayLength() : 0;
    }

    // A 30 x 30 room drawn on the centerlines of four walls around it, and one wall far away; the room is selected.
    private static EditSession SessionWithBoxRoom()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(30f, 0f, 0f));
        session.AddWall(new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 30f));
        session.AddWall(new Vector3(30f, 0f, 30f), new Vector3(0f, 0f, 30f));
        session.AddWall(new Vector3(0f, 0f, 30f), new Vector3(0f, 0f, 0f));
        session.AddWall(new Vector3(200f, 0f, 0f), new Vector3(200f, 0f, 30f));
        Assert.That(session.AddRoom(Square(0f, 0f, 30f)), Is.Empty);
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
