using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// The web editing session follows the editor's rules: walls drawn end to end share a vertex, a dragged vertex
// moves every wall end on it, a release near another vertex merges into it, and saving gives what the editor
// would write.
public class EditSessionTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void DrawnPolyline_SharesVerticesAndSurvivesSaveAndReopen()
    {
        EditSession session = NewSession();
        Assert.That(session.AddWall(P(0f, 0f), P(10f, 0f)), Is.True);
        Assert.That(session.AddWall(P(10f, 0f), P(10f, 10f)), Is.True);
        Assert.That(session.AddWall(P(10f, 10f), P(0f, 10f)), Is.True);

        LhWorkWallDto first = session.Document.walls[0];
        LhWorkWallDto second = session.Document.walls[1];
        Assert.That(second.startVertexId, Is.EqualTo(first.endVertexId));
        Assert.That(first.startVertexId, Is.Not.EqualTo(first.endVertexId));
        Assert.That(second.centerY, Is.EqualTo(11.01f).Within(Tolerance));

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        EditSession reopened = NewSession();
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.walls.Count, Is.EqualTo(3));
        Assert.That(reopened.Document.walls[0].name, Is.EqualTo(WallNames.RootName(0, 3)));
        Assert.That(reopened.Document.walls[1].startVertexId, Is.EqualTo(reopened.Document.walls[0].endVertexId));
        Assert.That(reopened.Save(out _), Is.EqualTo(saved));
    }

    [Test]
    public void AddWall_RefusesAWallShorterThanTheMinimum()
    {
        EditSession session = NewSession();

        Assert.That(session.AddWall(P(0f, 0f), P(0.005f, 0f)), Is.False);
        Assert.That(session.Document.walls, Is.Empty);
    }

    [Test]
    public void AddWall_TakesTheNewWallThicknessAndHeight()
    {
        EditSession session = NewSession();

        Assert.That(session.SetNewWallSize(2f, 24f), Is.True);
        session.AddWall(P(0f, 0f), P(10f, 0f));

        LhWorkWallDto wall = session.Document.walls[0];
        Assert.That(wall.thickness, Is.EqualTo(2f));
        Assert.That(wall.height, Is.EqualTo(24f));
        Assert.That(wall.centerY, Is.EqualTo(EditSession.PlaneY + 12f + EditSession.WallSurfaceOffset).Within(1e-4f), "standing on the floor");
    }

    [Test]
    public void SetNewWallSize_RefusesSizesBelowTenMillimetresAndKeepsTheOldOnes()
    {
        EditSession session = NewSession();

        Assert.That(session.NewWallThickness, Is.EqualTo(EditSession.WallThickness), "the editor's new-wall values to start");
        Assert.That(session.NewWallHeight, Is.EqualTo(EditSession.WallHeight));
        Assert.That(session.SetNewWallSize(0.05f, 22f), Is.False);
        Assert.That(session.SetNewWallSize(1.5f, float.NaN), Is.False);
        Assert.That(session.NewWallThickness, Is.EqualTo(EditSession.WallThickness));
    }

    [Test]
    public void SnapDrawPoint_SnapsWithoutModifiersAndTheGridWinsWithAlt()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 3f), P(20f, 3f));

        WallDrawSnapResult first = session.SnapDrawPoint(P(14f, 2f), null, default, 2f);
        WallDrawSnapResult corner = session.SnapDrawPoint(P(19f, 4f), null, default, 2f);
        WallDrawSnapResult far = session.SnapDrawPoint(P(14f, -10f), null, default, 2f);
        WallDrawSnapResult grid = session.SnapDrawPoint(P(14f, 2f), null, new EditModifiers { Grid = true }, 2f);

        AssertXZ(first.Point, 14f, 3f);
        Assert.That(first.Kind, Is.EqualTo(WallDrawSnapKind.Wall), "the first click snaps too");
        AssertXZ(corner.Point, 20f, 3f);
        Assert.That(corner.Kind, Is.EqualTo(WallDrawSnapKind.Vertex));
        AssertXZ(far.Point, 14f, -10f);
        Assert.That(far.Kind, Is.EqualTo(WallDrawSnapKind.None));
        AssertXZ(grid.Point, 10f, 0f);
        Assert.That(grid.Kind, Is.EqualTo(WallDrawSnapKind.Grid));
    }

    [Test]
    public void SnapDrawPoint_ShiftKeepsTheLineLevelWhateverIsNear()
    {
        EditSession session = NewSession();
        session.AddWall(P(10f, 5f), P(10f, 20f));

        WallDrawSnapResult locked = session.SnapDrawPoint(P(9.5f, 4f), P(0f, 0f), new EditModifiers { Axis = true }, 2f);

        AssertXZ(locked.Point, 10f, 0f);
        Assert.That(locked.Kind, Is.EqualTo(WallDrawSnapKind.Align), "level with the start, lined up with the wall end");
    }

    [Test]
    public void Drag_MovesEveryWallEndOnTheVertex()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        session.AddWall(P(10f, 0f), P(10f, 10f));
        int shared = session.Document.walls[0].endVertexId;

        Assert.That(session.BeginDrag(shared), Is.True);
        session.Drag(P(12f, 1f), default);
        session.Drag(P(13f, 2f), default);
        session.EndDrag();

        AssertXZ(session.Document.walls[0].end.ToVector3(), 13f, 2f);
        AssertXZ(session.Document.walls[1].start.ToVector3(), 13f, 2f);
        AssertXZ(session.Document.walls[1].end.ToVector3(), 10f, 10f);
    }

    [Test]
    public void EndDrag_NearAnotherVertex_LandsOnItAndTakesItsId()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        session.AddWall(P(20f, 0f), P(20f, 10f));
        int target = session.Document.walls[1].startVertexId;
        int dragged = session.Document.walls[0].endVertexId;

        session.BeginDrag(dragged);
        session.Drag(P(19.95f, 0.05f), default);
        session.EndDrag();

        AssertXZ(session.Document.walls[0].end.ToVector3(), 20f, 0f);
        Assert.That(session.Document.walls[0].endVertexId, Is.EqualTo(target));
        Assert.That(session.CollectHandles().Count, Is.EqualTo(3));
    }

    [Test]
    public void Drag_WithASnapRadiusLandsOnAnotherCornerWithoutCtrlAndJoinsIt()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        session.AddWall(P(20f, 0f), P(20f, 10f));
        int target = session.Document.walls[1].startVertexId;
        int dragged = session.Document.walls[0].endVertexId;

        session.BeginDrag(dragged);
        Vector3 point = session.Drag(P(19.3f, 0.6f), default, 1f);
        WallDrawSnapKind kind = session.LastDragSnap.Kind;
        session.EndDrag();

        AssertXZ(point, 20f, 0f);
        Assert.That(kind, Is.EqualTo(WallDrawSnapKind.Vertex));
        Assert.That(session.Document.walls[0].endVertexId, Is.EqualTo(target));
    }

    [Test]
    public void Drag_WithASnapRadiusNeverLandsOnTheFarEndOfItsOwnWallButLinesUpWithIt()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        int dragged = session.Document.walls[0].endVertexId;

        session.BeginDrag(dragged);
        Vector3 nearFarEnd = session.Drag(P(0.4f, 0.3f), default, 1f);
        Vector3 plumb = session.Drag(P(0.6f, 15f), default, 1f);
        WallDrawSnapKind plumbKind = session.LastDragSnap.Kind;
        session.EndDrag();

        Assert.That(Mathf.Abs(nearFarEnd.x) + Mathf.Abs(nearFarEnd.z), Is.GreaterThan(0.1f), "the wall keeps a length");
        AssertXZ(plumb, 0f, 15f);
        Assert.That(plumbKind, Is.EqualTo(WallDrawSnapKind.Align), "straight above the far end");
    }

    [Test]
    public void Drag_WithAltSnapsToTheGridAndWithShiftLocksTheAxis()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        int end = session.Document.walls[0].endVertexId;

        session.BeginDrag(end);
        Vector3 grid = session.Drag(P(23f, 6f), new EditModifiers { Grid = true });
        Vector3 locked = session.Drag(P(23f, 6f), new EditModifiers { Axis = true });
        session.EndDrag();

        AssertXZ(grid, 20f, 10f);
        AssertXZ(locked, 23f, 0f);
        AssertXZ(session.Document.walls[0].end.ToVector3(), 23f, 0f);
    }

    [Test]
    public void Drag_ThroughASplitPoint_RescalesTheStraightChain()
    {
        EditSession session = OpenWalls(
            Wall("a", 0f, 0f, 5f, 0f, 1, 2, endSplit: true),
            Wall("b", 5f, 0f, 10f, 0f, 2, 3, startSplit: true));

        Assert.That(session.BeginDrag(3), Is.True);
        session.Drag(P(20f, 0f), default);
        session.EndDrag();

        AssertXZ(session.Document.walls[0].end.ToVector3(), 10f, 0f);
        AssertXZ(session.Document.walls[1].start.ToVector3(), 10f, 0f);
        AssertXZ(session.Document.walls[1].end.ToVector3(), 20f, 0f);
    }

    [Test]
    public void Drag_OfAWallWithAnOpening_KeepsTheOpeningAndStopsBeforeIt()
    {
        LhWorkWallDto wall = Wall("w", 0f, 0f, 10f, 0f, 1, 2);
        wall.openings.Add(new LhWorkOpeningDto { type = "Door", doorTypeKey = "A001", centerDistance = 3f, width = 2f, height = 20f, depth = 1.5f });
        EditSession session = OpenWalls(wall);

        session.BeginDrag(2);
        session.Drag(P(14f, 0f), default);
        Assert.That(session.Document.walls[0].openings[0].centerDistance, Is.EqualTo(3f).Within(Tolerance), "the start did not move");
        session.Drag(P(1f, 0f), default);
        session.EndDrag();

        float end = session.Document.walls[0].end.ToVector3().x;
        Assert.That(end, Is.GreaterThanOrEqualTo(4f), "the wall cannot shrink over the door");
        Assert.That(session.Document.walls[0].openings[0].centerDistance + 1f, Is.LessThanOrEqualTo(end + Tolerance));
    }

    [Test]
    public void DeleteSelected_RemovesTheWallAndTheRoomsBuiltFromIt()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        session.AddWall(P(10f, 0f), P(10f, 10f));
        string keptId = session.Document.walls[1].id;
        session.Document.rooms.Add(new LhWorkRoomDto { name = "a", wallIds = new List<string> { session.Document.walls[0].id } });
        session.Document.rooms.Add(new LhWorkRoomDto { name = "b", wallIds = new List<string> { keptId } });

        session.Select(0);
        Assert.That(session.DeleteSelected(), Is.True);

        Assert.That(session.Document.walls.Count, Is.EqualTo(1));
        Assert.That(session.Document.walls[0].id, Is.EqualTo(keptId));
        Assert.That(session.Document.rooms.Count, Is.EqualTo(1));
        Assert.That(session.Document.rooms[0].name, Is.EqualTo("b"));
        Assert.That(session.SelectedWall, Is.EqualTo(-1));
    }

    [Test]
    public void SetLength_MovesTheEndAndTheWallsSharingIt()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        session.AddWall(P(10f, 0f), P(10f, 10f));
        session.Select(0);

        Assert.That(session.SetLength(2500f, true), Is.True);
        AssertXZ(session.Document.walls[0].end.ToVector3(), 25f, 0f);
        AssertXZ(session.Document.walls[1].start.ToVector3(), 25f, 0f);

        Assert.That(session.SetLength(2000f, false), Is.True);
        AssertXZ(session.Document.walls[0].start.ToVector3(), 5f, 0f);
    }

    [Test]
    public void SetLength_RefusesWhenAnOpeningWouldStickOut()
    {
        LhWorkWallDto wall = Wall("w", 0f, 0f, 10f, 0f, 1, 2);
        wall.openings.Add(new LhWorkOpeningDto { type = "Door", doorTypeKey = "A001", centerDistance = 8f, width = 2f, height = 20f, depth = 1.5f });
        EditSession session = OpenWalls(wall);
        session.Select(0);

        Assert.That(session.SetLength(800f, true), Is.False);
        AssertXZ(session.Document.walls[0].end.ToVector3(), 10f, 0f);
        Assert.That(session.SetLength(1200f, false), Is.True);
        Assert.That(session.Document.walls[0].openings[0].centerDistance, Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void SetHeight_KeepsTheBottom()
    {
        EditSession session = NewSession();
        session.AddWall(P(0f, 0f), P(10f, 0f));
        session.Select(0);

        session.SetHeight(30f);
        session.SetThickness(2f);

        Assert.That(session.Document.walls[0].centerY, Is.EqualTo(15.01f).Within(Tolerance));
        Assert.That(session.Document.walls[0].thickness, Is.EqualTo(2f));
    }

    [Test]
    public void OpenAndSave_OfAGoldenFile_GivesTheEditorsResave()
    {
        EditSession session = NewSession();
        Assert.That(session.Open(ReadFixture("synthetic-current.lhscene")), Is.Empty);

        string? saved = session.Save(out string error);

        Assert.That(saved, Is.Not.Null, error);
        using JsonDocument actual = JsonDocument.Parse(saved!);
        using JsonDocument expected = JsonDocument.Parse(ReadFixture("synthetic-current.resaved.lhscene").TrimStart('﻿'));
        Assert.That(actual.RootElement.GetProperty("walls").GetArrayLength(), Is.EqualTo(expected.RootElement.GetProperty("walls").GetArrayLength()));
        Assert.That(actual.RootElement.GetProperty("rooms").GetArrayLength(), Is.EqualTo(expected.RootElement.GetProperty("rooms").GetArrayLength()));
    }

    [Test]
    public void EditApi_ReturnsThePlanWithHandlesAndSelection()
    {
        EditApi.New();
        EditApi.AddWall(0, 0, 10, 0);
        string json = EditApi.Select(0);

        using JsonDocument result = JsonDocument.Parse(json);
        JsonElement plan = result.RootElement.GetProperty("plan");
        Assert.That(result.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(plan.GetProperty("handles").GetArrayLength(), Is.EqualTo(2));
        Assert.That(plan.GetProperty("selectedWall").GetInt32(), Is.EqualTo(0));
        Assert.That(plan.GetProperty("walls")[0].GetProperty("length").GetSingle(), Is.EqualTo(10f).Within(Tolerance));
        Assert.That(JsonDocument.Parse(EditApi.Open("{ not json")).RootElement.GetProperty("ok").GetBoolean(), Is.False);
    }

    private static EditSession NewSession()
    {
        return new EditSession(SceneExporter.Catalog);
    }

    private static EditSession OpenWalls(params LhWorkWallDto[] walls)
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.AddRange(walls);
        EditSession session = NewSession();
        Assert.That(session.Open(LhWorkStateJson.ToJson(state, false)), Is.Empty);
        return session;
    }

    private static LhWorkWallDto Wall(string id, float x1, float z1, float x2, float z2, int startId, int endId, bool startSplit = false, bool endSplit = false)
    {
        return new LhWorkWallDto
        {
            id = id,
            start = LhWorkVector3Dto.FromVector3(P(x1, z1)),
            end = LhWorkVector3Dto.FromVector3(P(x2, z2)),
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

    private static Vector3 P(float x, float z)
    {
        return new Vector3(x, 0f, z);
    }

    private static void AssertXZ(Vector3 point, float x, float z)
    {
        Assert.That(point.x, Is.EqualTo(x).Within(Tolerance), "x");
        Assert.That(point.z, Is.EqualTo(z).Within(Tolerance), "z");
    }

    private static string ReadFixture(string fileName, [CallerFilePath] string sourcePath = "")
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath)!, "..", ".."));
        return File.ReadAllText(Path.Combine(root, "Assets", "Tests", "Editor", "Fixtures", "Golden", fileName));
    }
}
