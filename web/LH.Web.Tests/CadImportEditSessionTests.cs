using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// DWG/DXF import in the web editing session follows the editor's DwgWallImporter: the drawing's layers come with the
// editor's default ticks, the ticked layers' lines become one wall each around the origin, and the walls and rooms
// that were there go while furniture stays.
public class CadImportEditSessionTests
{
    private const float Scale = 0.01f;

    [Test]
    public void Open_ListsTheLayersTickingThoseWithTheKeyword()
    {
        EditSession session = NewSession();

        List<PlanCadLayer> layers = session.CadOpen(new MemoryStream(DrawingBytes(CadDrawingFormat.Dxf)), ".dxf", out string error);

        Assert.That(error, Is.Empty);
        Assert.That(session.HasCadDrawing, Is.True);
        Assert.That(layers.Single(layer => layer.Name == "A-WALL").Ticked, Is.True);
        Assert.That(layers.Single(layer => layer.Name == "FURN").Ticked, Is.False);
    }

    [Test]
    public void Open_RefusesOtherFilesAndUnreadableDrawings()
    {
        EditSession session = NewSession();

        session.CadOpen(new MemoryStream(new byte[] { 1, 2, 3 }), ".pdf", out string wrongType);
        session.CadOpen(new MemoryStream(new byte[] { 1, 2, 3 }), ".dwg", out string broken);

        Assert.That(wrongType, Is.Not.Empty);
        Assert.That(broken, Is.Not.Empty);
        Assert.That(session.HasCadDrawing, Is.False);
    }

    [Test]
    public void Import_MakesOneWallPerTickedLineAroundTheOriginReplacingWallsAndRooms()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(500f, 0f, 500f), new Vector3(600f, 0f, 500f));
        session.AddRoom(new List<Vector3> { new Vector3(500f, 0f, 500f), new Vector3(550f, 0f, 500f), new Vector3(550f, 0f, 550f) });
        session.Document.furniture.Add(new LhWorkFurnitureDto { name = "kept" });
        session.CadOpen(new MemoryStream(DrawingBytes(CadDrawingFormat.Dxf)), ".dxf", out _);

        CadImportOutcome outcome = session.CadImport(Scale, new[] { "A-WALL" });

        Assert.That(outcome.Ok, Is.True, outcome.Error);
        Assert.That(outcome.WallCount, Is.EqualTo(4), "the closed outline gives four walls; the FURN line is left out");
        Assert.That(session.Document.walls, Has.Count.EqualTo(4));
        Assert.That(session.Document.rooms, Is.Empty);
        Assert.That(session.Document.furniture, Has.Count.EqualTo(1), "furniture stays");
        float minX = session.Document.walls.Min(wall => Mathf.Min(wall.start.x, wall.end.x));
        float maxX = session.Document.walls.Max(wall => Mathf.Max(wall.start.x, wall.end.x));
        Assert.That(minX, Is.EqualTo(-15f).Within(1e-3f), "3000 mm at 0.01 is 30 units, centred on the origin");
        Assert.That(maxX, Is.EqualTo(15f).Within(1e-3f));
        Assert.That(session.Document.walls.All(wall => wall.thickness == EditSession.WallThickness && wall.height == EditSession.WallHeight), Is.True);
        Assert.That(session.Document.walls[0].endVertexId, Is.EqualTo(session.Document.walls[1].startVertexId), "joined ends share a vertex");
        Assert.That(session.HasCadDrawing, Is.False, "the drawing is let go after the import");
    }

    [Test]
    public void Import_DwgAndDxfGiveTheSameWallsAndSurviveSaveAndReopen()
    {
        EditSession fromDxf = NewSession();
        fromDxf.CadOpen(new MemoryStream(DrawingBytes(CadDrawingFormat.Dxf)), ".dxf", out _);
        fromDxf.CadImport(Scale, new[] { "A-WALL" });
        EditSession fromDwg = NewSession();
        fromDwg.CadOpen(new MemoryStream(DrawingBytes(CadDrawingFormat.Dwg)), ".DWG", out string error);
        Assert.That(error, Is.Empty);
        fromDwg.CadImport(Scale, new[] { "A-WALL" });

        Assert.That(fromDwg.Document.walls.Count, Is.EqualTo(fromDxf.Document.walls.Count));
        for (int i = 0; i < fromDxf.Document.walls.Count; i++)
        {
            Assert.That(Vector3.Distance(fromDwg.Document.walls[i].start.ToVector3(), fromDxf.Document.walls[i].start.ToVector3()), Is.LessThan(1e-4f));
        }

        string? saved = fromDwg.Save(out string saveError);
        Assert.That(saved, Is.Not.Null, saveError);
        EditSession reopened = NewSession();
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.walls, Has.Count.EqualTo(4));
    }

    [Test]
    public void Import_RefusesABadScaleNoLayersOrNoLinesAndKeepsTheDocument()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f));
        session.CadOpen(new MemoryStream(DrawingBytes(CadDrawingFormat.Dxf)), ".dxf", out _);

        Assert.That(session.CadImport(0f, new[] { "A-WALL" }).Ok, Is.False);
        Assert.That(session.CadImport(Scale, Array.Empty<string>()).Ok, Is.False);
        Assert.That(session.CadImport(Scale, new[] { "EMPTY" }).Ok, Is.False);
        Assert.That(session.Document.walls, Has.Count.EqualTo(1));
        Assert.That(session.HasCadDrawing, Is.True, "a refused import keeps the drawing for another try");
        session.CadClose();
        Assert.That(session.CadImport(Scale, new[] { "A-WALL" }).Ok, Is.False);
    }

    [Test]
    public void EditApi_TakesBytesAndTheTickedLayers()
    {
        EditApi.New();
        using JsonDocument opened = JsonDocument.Parse(EditApi.CadOpen(DrawingBytes(CadDrawingFormat.Dwg), ".dwg"));
        using JsonDocument imported = JsonDocument.Parse(EditApi.CadImport(Scale, "[\"A-WALL\"]"));

        Assert.That(opened.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(opened.RootElement.GetProperty("cadLayers").GetArrayLength(), Is.GreaterThanOrEqualTo(2));
        Assert.That(opened.RootElement.GetProperty("cadScale").GetSingle(), Is.EqualTo(SceneExporter.Catalog.cadImportDefaults.cadUnitToWorldScale));
        Assert.That(imported.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(imported.RootElement.GetProperty("plan").GetProperty("walls").GetArrayLength(), Is.EqualTo(4));
        Assert.That(imported.RootElement.GetProperty("message").GetString(), Does.Contain("벽 4개"));
    }

    // Writes the drawings npm run smoke imports through the trimmed browser build.
    [Test, Explicit("Run to rewrite web/app/scripts/fixtures/walls.dxf and walls.dwg")]
    public void WriteSmokeFixtures()
    {
        string folder = Path.Combine(WebFolder(), "app", "scripts", "fixtures");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "walls.dxf"), DrawingBytes(CadDrawingFormat.Dxf));
        File.WriteAllBytes(Path.Combine(folder, "walls.dwg"), DrawingBytes(CadDrawingFormat.Dwg));
    }

    // A 3000 x 2000 closed outline on A-WALL, a line on FURN and an empty layer EMPTY.
    internal static byte[] DrawingBytes(CadDrawingFormat format)
    {
        var document = new CadDocument();
        var walls = new Layer("A-WALL");
        var furniture = new Layer("FURN");
        document.Layers.Add(walls);
        document.Layers.Add(furniture);
        document.Layers.Add(new Layer("EMPTY"));
        var outline = new LwPolyline(new[] { new XY(0, 0), new XY(3000, 0), new XY(3000, 2000), new XY(0, 2000) }) { Layer = walls };
        outline.IsClosed = true;
        document.Entities.Add(outline);
        document.Entities.Add(new Line(new XYZ(500, 500, 0), new XYZ(1500, 500, 0)) { Layer = furniture });
        var stream = new MemoryStream();
        if (CadDrawingFormat.Dwg == format)
        {
            DwgWriter.Write(stream, document);
        }
        else
        {
            DxfWriter.Write(stream, document, false);
        }

        return stream.ToArray();
    }

    private static EditSession NewSession()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        return session;
    }

    private static string WebFolder()
    {
        DirectoryInfo? folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "LH.Web.sln")))
        {
            folder = folder.Parent;
        }

        Assert.That(folder, Is.Not.Null, "web/LH.Web.sln not found above the test folder");
        return folder!.FullName;
    }
}
