using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Furniture in the web editing session follows the editor's placement tool: a piece placed in a room rests on its
// floor with the catalog scale and offset, takes the room and its code, may not go outside a room or onto another
// piece, and turns by the tool's step. Pieces are dragged rather than picked up; an invalid drop goes back.
public class FurnitureEditSessionTests
{
    private const float Tolerance = 1e-3f;

    [Test]
    public void CommitFurniture_RestsThePieceInTheRoomWithTheCatalogScaleAndSurvivesSaveAndReopen()
    {
        EditSession session = SessionWithRoom();
        LhWebFurnitureItem item = SomeItem();

        Assert.That(session.BeginFurniturePlacement(item.code, ""), Is.True);
        Assert.That(session.PreviewFurniture(new Vector3(100f, 0f, 100f)), Is.True);
        Assert.That(session.CommitFurniture(), Is.True);

        LhWorkFurnitureDto piece = session.Document.furniture[0];
        Vector3 scale = FurniturePlacementRules.ScaleForNewPiece(item.rootScale.ToVector3(), item.scaleMultiplier);
        Bounds bounds = LhWebFurnitureGeometry.WorldBounds(item, piece.position.ToVector3(), piece.eulerAngles.ToVector3(), piece.localScale.ToVector3());
        Assert.That(session.SelectedFurniture, Is.EqualTo(0));
        Assert.That(piece.catalogCode, Is.EqualTo(item.code));
        Assert.That(piece.name, Is.EqualTo(item.prefabName));
        Assert.That(piece.isPlaced, Is.True);
        Assert.That(piece.furnishLocationCode, Is.EqualTo(FurniturePlacementRules.WallLocationCode));
        Assert.That(piece.roomName, Is.EqualTo(session.Document.rooms[0].name));
        Assert.That(piece.position.x, Is.EqualTo(100f + item.placementOffset.x).Within(Tolerance));
        Assert.That(piece.localScale.x, Is.EqualTo(scale.x).Within(Tolerance));
        Assert.That(bounds.min.y, Is.EqualTo(0.01f + item.placementOffset.y).Within(Tolerance), "the bounds rest on the room floor");

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        EditSession reopened = new EditSession(SceneExporter.Catalog);
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.furniture, Has.Count.EqualTo(1));
        Assert.That(reopened.Save(out _), Is.EqualTo(saved));
    }

    [Test]
    public void CommitFurniture_PutsTheRoomCodeOnTheCatalogDefects()
    {
        LhWebFurnitureItem? withDefects = SceneExporter.Catalog.furniture.FirstOrDefault(entry => entry.defects.Count > 0 && entry.rendererBoxes.Count > 0);
        if (withDefects == null)
        {
            Assert.Ignore("no catalog piece has default defects");
        }

        EditSession session = SessionWithRoom();
        session.SetRoomMetadata(null, "42", null, null, null);
        session.BeginFurniturePlacement(withDefects!.code, "3");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();

        LhWorkFurnitureDto piece = session.Document.furniture[0];
        Assert.That(piece.furnishLocationCode, Is.EqualTo("3"));
        Assert.That(piece.defects, Has.Count.EqualTo(withDefects.defects.Count));
        Assert.That(piece.defects.All(defect => defect.mntnCd == "42"), Is.True);
    }

    [Test]
    public void PreviewFurniture_IsRefusedOutsideARoomAndOnAnotherPiece()
    {
        EditSession session = SessionWithRoom();
        LhWebFurnitureItem item = SomeItem();
        session.BeginFurniturePlacement(item.code, "");

        Assert.That(session.PreviewFurniture(new Vector3(-500f, 0f, -500f)), Is.False);
        Assert.That(session.CommitFurniture(), Is.False);

        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();
        session.BeginFurniturePlacement(item.code, "");
        Assert.That(session.PreviewFurniture(new Vector3(100f, 0f, 100f)), Is.False, "the first piece is in the way");
        Assert.That(session.Document.furniture, Has.Count.EqualTo(1));
    }

    [Test]
    public void RotateFurniture_TurnsThePreviewAndTheSelectedPieceByTheStep()
    {
        EditSession session = SessionWithRoom();
        session.BeginFurniturePlacement(SomeItem().code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));

        Assert.That(session.RotateFurniture(1), Is.True);
        session.CommitFurniture();
        Assert.That(session.Document.furniture[0].eulerAngles.y, Is.EqualTo(15f).Within(Tolerance));

        session.RotateFurniture(-1);
        session.RotateFurniture(-1);
        Assert.That(session.Document.furniture[0].eulerAngles.y, Is.EqualTo(-15f).Within(Tolerance));
    }

    [Test]
    public void MoveFurniture_KeepsAFreeSpotAndGoesBackFromAnInvalidOne()
    {
        EditSession session = SessionWithRoom();
        session.BeginFurniturePlacement(SomeItem().code, "");
        session.PreviewFurniture(new Vector3(60f, 0f, 60f));
        session.CommitFurniture();
        Vector3 start = session.Document.furniture[0].position.ToVector3();

        Assert.That(session.BeginFurnitureMove(0, new Vector3(60f, 0f, 60f)), Is.True);
        Assert.That(session.MoveFurniture(new Vector3(120f, 0f, 90f)), Is.True);
        session.EndFurnitureMove();
        Vector3 moved = session.Document.furniture[0].position.ToVector3();
        Assert.That(moved.x - start.x, Is.EqualTo(60f).Within(Tolerance));
        Assert.That(moved.z - start.z, Is.EqualTo(30f).Within(Tolerance));

        session.BeginFurnitureMove(0, new Vector3(120f, 0f, 90f));
        Assert.That(session.MoveFurniture(new Vector3(-500f, 0f, -500f)), Is.False);
        session.EndFurnitureMove();
        Assert.That(session.Document.furniture[0].position.x, Is.EqualTo(moved.x).Within(Tolerance), "the invalid drop goes back");
    }

    [Test]
    public void SelectingLocationAndDelete()
    {
        EditSession session = SessionWithRoom();
        session.BeginFurniturePlacement(SomeItem().code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();

        Assert.That(session.FurnitureAt(session.Document.furniture[0].position.ToVector3()), Is.EqualTo(0));
        Assert.That(session.FurnitureAt(new Vector3(-500f, 0f, 0f)), Is.EqualTo(-1));
        session.SelectRoom(0);
        Assert.That(session.SelectedFurniture, Is.EqualTo(-1), "a room selection drops the piece");

        session.SelectFurniture(0);
        Assert.That(session.SetFurnitureLocation("1"), Is.True);
        Assert.That(session.Document.furniture[0].furnishLocationCode, Is.EqualTo("1"));
        Assert.That(session.DeleteSelectedFurniture(), Is.True);
        Assert.That(session.Document.furniture, Is.Empty);
    }

    [Test]
    public void RoomNames_StayUniqueAndPiecesFollowRenamedAndForgetDeletedRooms()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddRoom(Square(-300f, 0f, 200f));
        session.AddRoom(Square(0f, 0f, 200f));
        session.BeginFurniturePlacement(SomeItem().code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();
        string pieceRoom = session.Document.rooms[1].name;
        Assert.That(session.Document.furniture[0].roomName, Is.EqualTo(pieceRoom));

        session.SelectRoom(0);
        Assert.That(session.DeleteSelectedRoom(), Is.True);
        session.AddRoom(Square(-300f, 0f, 200f));
        Assert.That(session.Document.rooms[1].name, Is.Not.EqualTo(pieceRoom), "a new room never takes a name in use");
        Assert.That(session.Document.furniture[0].roomName, Is.EqualTo(pieceRoom));

        session.SelectRoom(0);
        Assert.That(session.SetRoomMetadata("거실", null, null, null, null), Is.True);
        Assert.That(session.Document.furniture[0].roomName, Is.EqualTo("거실"), "the piece follows its renamed room");

        session.SelectRoom(0);
        session.DeleteSelectedRoom();
        Assert.That(session.Document.furniture[0].roomName, Is.Empty, "a deleted room leaves its pieces without a room");
    }

    [Test]
    public void Deletes_AreRefusedWhileADragIsUnderWay()
    {
        EditSession session = SessionWithRoom();
        session.BeginFurniturePlacement(SomeItem().code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();
        Assert.That(session.AddWall(new Vector3(0f, 0f, 300f), new Vector3(100f, 0f, 300f)), Is.True);

        session.Select(0);
        int vertexId = session.Document.walls[0].startVertexId;
        Assert.That(session.BeginDrag(vertexId), Is.True);
        Assert.That(session.IsInGesture, Is.True);
        Assert.That(session.DeleteSelected(), Is.False);
        Assert.That(session.Document.walls, Has.Count.EqualTo(1));
        session.EndDrag();
        Assert.That(session.DeleteSelected(), Is.True);

        Assert.That(session.BeginFurnitureMove(0, new Vector3(100f, 0f, 100f)), Is.True);
        Assert.That(session.DeleteSelectedFurniture(), Is.False);
        session.EndFurnitureMove();
        Assert.That(session.IsInGesture, Is.False);
        Assert.That(session.DeleteSelectedFurniture(), Is.True);
    }

    [Test]
    public void BuildPlan_GivesAPlacedPieceTheHeightsOfItsCatalogBox()
    {
        EditSession session = SessionWithRoom();
        session.BeginFurniturePlacement(SomeItem().code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();

        PlanFurniture piece = session.BuildPlan().Furniture[0];

        Assert.That(piece.Footprint.Count, Is.EqualTo(4));
        Assert.That(piece.TopY, Is.GreaterThan(piece.BottomY), "the 3D view stands the footprint up this high");
    }

    [Test]
    public void BuildPlan_GivesAPlacedPieceItsModelAndWorldTransform()
    {
        EditSession session = SessionWithRoom();
        LhWebFurnitureItem item = SceneExporter.Catalog.furniture.First(candidate => candidate.model.Length > 0);
        session.BeginFurniturePlacement(item.code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.RotateFurniture(1);
        session.CommitFurniture();
        LhWorkFurnitureDto saved = session.Document.furniture[0];

        PlanFurniture piece = session.BuildPlan().Furniture[0];

        Assert.That(piece.Model, Is.EqualTo(item.model));
        Assert.That(piece.Model, Does.StartWith("catalog/models/").And.EndWith(".glb"));
        Assert.That(piece.WorldPosition.X, Is.EqualTo(saved.position.x));
        Assert.That(piece.WorldPosition.Y, Is.EqualTo(saved.position.y));
        Assert.That(piece.WorldPosition.Z, Is.EqualTo(saved.position.z));
        Assert.That(piece.EulerAngles.Y, Is.EqualTo(saved.eulerAngles.y));
        Assert.That(piece.Scale.X, Is.EqualTo(saved.localScale.x));
    }

    [Test]
    public void EditApi_ListsThePiecesAndShowsThePreview()
    {
        EditApi.New();
        EditApi.AddRoom("[0,0,200,0,200,200,0,200]");
        using JsonDocument items = JsonDocument.Parse(EditApi.FurnitureItems());
        EditApi.BeginFurniturePlacement(SomeItem().code, "");
        using JsonDocument preview = JsonDocument.Parse(EditApi.PreviewFurniture(100, 100));

        Assert.That(items.RootElement.GetProperty("furnitureItems").GetArrayLength(), Is.GreaterThan(0));
        Assert.That(preview.RootElement.GetProperty("valid").GetBoolean(), Is.True);
        Assert.That(preview.RootElement.GetProperty("plan").GetProperty("furniturePreview").GetProperty("footprint").GetArrayLength(), Is.EqualTo(4));
        EditApi.CancelFurniturePlacement();
    }

    [Test]
    public void EditApi_SaysWhyADeleteWaitsForTheDrag()
    {
        EditApi.New();
        EditApi.AddRoom("[0,0,200,0,200,200,0,200]");
        EditApi.BeginFurniturePlacement(SomeItem().code, "");
        EditApi.PreviewFurniture(100, 100);
        EditApi.CommitFurniture();
        EditApi.BeginFurnitureMove(0, 100, 100);

        using JsonDocument refused = JsonDocument.Parse(EditApi.DeleteSelectedFurniture());
        EditApi.EndFurnitureMove();

        Assert.That(refused.RootElement.GetProperty("ok").GetBoolean(), Is.False);
        Assert.That(refused.RootElement.GetProperty("error").GetString(), Does.Contain("끄는 동안"));
        Assert.That(EditApi.Session.Document.furniture, Has.Count.EqualTo(1));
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

    private static EditSession SessionWithRoom()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        Assert.That(session.AddRoom(new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(200f, 0f, 0f),
            new Vector3(200f, 0f, 200f),
            new Vector3(0f, 0f, 200f),
        }), Is.Empty);
        return session;
    }

    // A catalog piece with renderer boxes that fits well inside a 200 x 200 room.
    private static LhWebFurnitureItem SomeItem()
    {
        foreach (LhWebFurnitureItem item in SceneExporter.Catalog.furniture)
        {
            if (item.rendererBoxes.Count == 0)
            {
                continue;
            }

            Vector3 scale = FurniturePlacementRules.ScaleForNewPiece(item.rootScale.ToVector3(), item.scaleMultiplier);
            Bounds bounds = LhWebFurnitureGeometry.WorldBounds(item, Vector3.zero, Vector3.zero, scale);
            if (bounds.size.x < 40f && bounds.size.z < 40f)
            {
                return item;
            }
        }

        Assert.Fail("no small catalog piece");
        return null!;
    }
}
