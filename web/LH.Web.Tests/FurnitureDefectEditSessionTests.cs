using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Furniture defects in the web editing session follow the editor's defect panel: an install location offers the
// server codes for it once per material, entries ticked before placing go in with the piece, and a placed piece's
// entries take its room's code. The code list is the committed snapshot (web/data/lh-defect-codes.json) or, here,
// a small list made for the test.
public class FurnitureDefectEditSessionTests
{
    private static readonly LhDefectMaterialCodeList Codes = new LhDefectMaterialCodeList
    {
        mtrlList = new List<LhDefectMaterialCode>
        {
            Code("049", "2", "937", "현관키"),
            Code("050", "2", "937", "현관키(다른 공간)"),
            Code("049", "2", "105", "벽지"),
            Code("049", "1", "418", "조명"),
        },
    };

    [Test]
    public void Options_ListTheLocationsCodesOncePerMaterialWithTheirTicks()
    {
        EditSession session = SessionWithRoom();
        LhWebFurnitureItem item = SomeItem();
        session.SetPendingFurnitureLocation(item.code, "2");

        List<PlanDefectOption> wall = session.FurnitureDefectOptions(item.code);
        session.SetPendingFurnitureLocation(item.code, "1");
        List<PlanDefectOption> ceiling = session.FurnitureDefectOptions(item.code);

        Assert.That(wall.Select(option => option.MaterialCode), Is.EqualTo(new[] { "937", "105" }));
        Assert.That(wall[0].Name, Is.EqualTo("현관키"));
        Assert.That(ceiling.Select(option => option.MaterialCode), Is.EqualTo(new[] { "418" }));
        Assert.That(session.FurnitureDefectOptions(""), Is.Empty, "nothing is selected");
    }

    [Test]
    public void TickedBeforePlacing_GoInWithThePieceAndTheRoomCode()
    {
        EditSession session = SessionWithRoom();
        session.SetRoomMetadata(null, "42", null, null, null);
        LhWebFurnitureItem item = SomeItem();
        session.SetPendingFurnitureLocation(item.code, "2");

        Assert.That(session.SetFurnitureDefect(item.code, "105", true), Is.True);
        Assert.That(session.FurnitureDefectOptions(item.code).Single(option => option.MaterialCode == "105").Selected, Is.True);
        session.BeginFurniturePlacement(item.code, "");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();

        LhWorkFurnitureDto piece = session.Document.furniture[0];
        Assert.That(piece.furnishLocationCode, Is.EqualTo("2"));
        LhWorkFurnitureDefectDto ticked = piece.defects.Single(defect => defect.mtrlCd == "105");
        Assert.That(ticked.locCd, Is.EqualTo("2"));
        Assert.That(ticked.mntnCd, Is.EqualTo("42"), "placing writes the room code");
    }

    [Test]
    public void TickedOnAPlacedPiece_TakeTheRoomCodeAndTheShownLocationAndSurviveSaveAndReopen()
    {
        EditSession session = SessionWithRoom();
        session.SetRoomMetadata(null, "42", null, null, null);
        LhWebFurnitureItem item = SomeItem();
        session.BeginFurniturePlacement(item.code, "1");
        session.PreviewFurniture(new Vector3(100f, 0f, 100f));
        session.CommitFurniture();

        Assert.That(session.SetFurnitureDefect("", "418", true), Is.True);
        Assert.That(session.SetFurnitureDefect("", "937", true), Is.False, "937 is not offered on the ceiling");
        LhWorkFurnitureDto piece = session.Document.furniture[0];
        LhWorkFurnitureDefectDto ticked = piece.defects.Single(defect => defect.mtrlCd == "418");
        Assert.That(ticked.mntnCd, Is.EqualTo("42"));
        Assert.That(ticked.locCd, Is.EqualTo("1"));
        Assert.That(session.BuildPlan().Furniture[0].DefectCount, Is.EqualTo(piece.defects.Count));

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        var reopened = new EditSession(SceneExporter.Catalog, Codes);
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.furniture[0].defects.Any(defect => defect.mtrlCd == "418" && defect.mntnCd == "42"), Is.True);

        Assert.That(session.SetFurnitureDefect("", "418", false), Is.True);
        Assert.That(session.Document.furniture[0].defects.Any(defect => defect.mtrlCd == "418"), Is.False);
    }

    [Test]
    public void WithoutASnapshot_NoEntriesAreOffered()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();

        Assert.That(session.FurnitureDefectOptions(SomeItem().code), Is.Empty);
        Assert.That(session.SetFurnitureDefect(SomeItem().code, "937", true), Is.False);
    }

    [Test]
    public void CommittedSnapshot_LoadsWithEntriesForEveryLocation()
    {
        LhDefectMaterialCodeList snapshot = SceneExporter.DefectCodes;

        Assert.That(snapshot.mtrlList, Is.Not.Empty, "run npm run fetch:defects and commit web/data/lh-defect-codes.json");
        foreach (LhDefectLocationCodeOption location in FurniturePlacementRules.LocationOptions())
        {
            Assert.That(FurnitureDefectRules.Options(snapshot, location.code), Is.Not.Empty, location.displayName);
        }
    }

    [Test]
    public void EditApi_ListsAndTicksEntries()
    {
        EditApi.New();
        LhWebFurnitureItem item = SomeItem();
        using JsonDocument located = JsonDocument.Parse(EditApi.SetPendingFurnitureLocation(item.code, "2"));
        JsonElement options = located.RootElement.GetProperty("defectOptions");
        string material = options[0].GetProperty("materialCode").GetString()!;
        using JsonDocument ticked = JsonDocument.Parse(EditApi.SetFurnitureDefect(item.code, material, true));

        Assert.That(options.GetArrayLength(), Is.GreaterThan(0));
        Assert.That(ticked.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(ticked.RootElement.GetProperty("defectOptions")[0].GetProperty("selected").GetBoolean(), Is.True);
        EditApi.SetFurnitureDefect(item.code, material, false);
    }

    private static LhDefectMaterialCode Code(string space, string location, string material, string name)
    {
        return new LhDefectMaterialCode { mblSpceCd = space, mblLocCd = location, mblMtrlCd = material, mblMtrlCdNm = name };
    }

    private static EditSession SessionWithRoom()
    {
        var session = new EditSession(SceneExporter.Catalog, Codes);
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

    private static LhWebFurnitureItem SomeItem()
    {
        foreach (LhWebFurnitureItem item in SceneExporter.Catalog.furniture)
        {
            Vector3 scale = FurniturePlacementRules.ScaleForNewPiece(item.rootScale.ToVector3(), item.scaleMultiplier);
            Bounds bounds = LhWebFurnitureGeometry.WorldBounds(item, Vector3.zero, Vector3.zero, scale);
            if (item.rendererBoxes.Count > 0 && bounds.size.x < 40f && bounds.size.z < 40f)
            {
                return item;
            }
        }

        Assert.Fail("no small catalog piece");
        return null!;
    }
}
