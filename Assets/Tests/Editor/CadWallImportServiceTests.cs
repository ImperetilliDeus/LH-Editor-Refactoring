using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

// Pins the current behaviour of the CAD (DWG/DXF) wall import: parsing, layer filtering and recentring.
// Notable quirks pinned on purpose: block (Insert) entities are imported with their raw block coordinates (the
// insert transform is ignored), an Insert's own layer/visibility does not gate its block content, and bulged
// polyline segments are skipped with a warning instead of being tessellated.
public class CadWallImportServiceTests
{
    private string tempDirectory;
    private string originalDirectory;

    [SetUp]
    public void SetUp()
    {
        originalDirectory = Directory.GetCurrentDirectory();
        tempDirectory = Path.Combine(Path.GetTempPath(), "lh-cad-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.SetCurrentDirectory(originalDirectory);
        if (Directory.Exists(tempDirectory))
        {
            Directory.Delete(tempDirectory, true);
        }
    }

    // ---- Parse: coordinate conversion ----

    [Test]
    public void Parse_Line_AppliesScaleAndKeepsXYAsXZ()
    {
        string path = WriteDxf("scale.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 100, 200, 300, 400));
        });

        object result = Parse(path, NewSettings(scale: 0.01f));

        Seg segment = SingleSegment(result);
        AssertPoint(segment.Start, 1f, 0f, 2f);
        AssertPoint(segment.End, 3f, 0f, 4f);
    }

    [Test]
    public void Parse_Line_InvertCadYNegatesWorldZ()
    {
        string path = WriteDxf("invert.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 1, 2, 3, 4));
        });

        object result = Parse(path, NewSettings(invertY: true));

        Seg segment = SingleSegment(result);
        AssertPoint(segment.Start, 1f, 0f, -2f);
        AssertPoint(segment.End, 3f, 0f, -4f);
    }

    [Test]
    public void Parse_Line_DrawingPlaneYBecomesWorldY()
    {
        string path = WriteDxf("plane.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 1, 2, 3, 4));
        });

        object result = Parse(path, NewSettings(planeY: 0.75f));

        Seg segment = SingleSegment(result);
        AssertPoint(segment.Start, 1f, 0.75f, 2f);
        AssertPoint(segment.End, 3f, 0.75f, 4f);
    }

    [Test]
    public void Parse_Line_ImportOffsetIsAddedAfterScaleAndInvert()
    {
        string path = WriteDxf("offset.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 100, 200, 300, 400));
        });

        object result = Parse(path, NewSettings(scale: 0.01f, invertY: true, planeY: 0.5f, offset: new Vector3(10f, 100f, 20f)));

        // Offset.y stacks on top of DrawingPlaneY; offset.z is not inverted.
        Seg segment = SingleSegment(result);
        AssertPoint(segment.Start, 11f, 100.5f, 18f);
        AssertPoint(segment.End, 13f, 100.5f, 16f);
    }

    // ---- Parse: entity types ----

    [Test]
    public void Parse_Line_ReportsLayerNameAndSourceType()
    {
        string path = WriteDxf("line-meta.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "A-WALL");
            doc.Entities.Add(NewLine(walls, 0, 0, 5, 0));
        });

        Seg segment = SingleSegment(Parse(path, NewSettings()));

        Assert.AreEqual("A-WALL", segment.LayerName);
        Assert.AreEqual("Line", segment.SourceType);
    }

    [Test]
    public void Parse_ClosedLwPolyline_YieldsOneSegmentPerEdgeIncludingClosingEdge()
    {
        string path = WriteDxf("lw-closed.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLwPolyline(walls, true, new[] { new XY(0, 0), new XY(4, 0), new XY(4, 3), new XY(0, 3) }));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings()));

        Assert.AreEqual(4, segments.Count);
        AssertPoint(segments[0].Start, 0f, 0f, 0f);
        AssertPoint(segments[0].End, 4f, 0f, 0f);
        AssertPoint(segments[3].Start, 0f, 0f, 3f);
        AssertPoint(segments[3].End, 0f, 0f, 0f);
        for (int i = 0; i < segments.Count; i++)
        {
            Assert.AreEqual("LwPolyline", segments[i].SourceType);
            Assert.AreEqual("Walls", segments[i].LayerName);
        }
    }

    [Test]
    public void Parse_OpenLwPolyline_OmitsClosingEdge()
    {
        string path = WriteDxf("lw-open.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLwPolyline(walls, false, new[] { new XY(0, 0), new XY(4, 0), new XY(4, 3), new XY(0, 3) }));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings()));

        Assert.AreEqual(3, segments.Count);
        AssertPoint(segments[2].End, 0f, 0f, 3f);
    }

    [Test]
    public void Parse_Polyline2D_ClosedAndOpenSegmentCountsAndSourceType()
    {
        string path = WriteDxf("poly2d.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewPolyline2D(walls, true, new[] { new XY(0, 0), new XY(4, 0), new XY(4, 3) }));
            doc.Entities.Add(NewPolyline2D(walls, false, new[] { new XY(10, 0), new XY(14, 0), new XY(14, 3) }));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings()));

        // closed triangle: 3 edges, open path: 2 edges
        Assert.AreEqual(5, segments.Count);
        for (int i = 0; i < segments.Count; i++)
        {
            Assert.AreEqual("Polyline2D", segments[i].SourceType);
        }

        AssertPoint(segments[2].Start, 4f, 0f, 3f);
        AssertPoint(segments[2].End, 0f, 0f, 0f);
        AssertPoint(segments[4].End, 14f, 0f, 3f);
    }

    [Test]
    public void Parse_BulgedLwPolylineSegment_IsSkippedWithWarning()
    {
        string path = WriteDxf("lw-bulge.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            LwPolyline polyline = NewLwPolyline(walls, false, new[] { new XY(0, 0), new XY(2, 0), new XY(2, 2), new XY(0, 2) });
            polyline.Vertices[1].Bulge = 0.5;
            doc.Entities.Add(polyline);
        });

        object result = Parse(path, NewSettings());

        // The bulge belongs to the segment that starts at the bulged vertex (vertex 1 -> vertex 2).
        List<Seg> segments = Segments(result);
        Assert.AreEqual(2, segments.Count);
        AssertPoint(segments[0].End, 2f, 0f, 0f);
        AssertPoint(segments[1].Start, 2f, 0f, 2f);
        CollectionAssert.AreEqual(new[] { "Skipped bulged LwPolyline segment on layer 'Walls'." }, Warnings(result));
    }

    [Test]
    public void Parse_BulgedPolyline2DSegment_IsSkippedWithWarning()
    {
        string path = WriteDxf("poly2d-bulge.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            Polyline2D polyline = NewPolyline2D(walls, false, new[] { new XY(0, 0), new XY(2, 0), new XY(2, 2), new XY(0, 2) });
            polyline.Vertices[1].Bulge = 0.5;
            doc.Entities.Add(polyline);
        });

        object result = Parse(path, NewSettings());

        Assert.AreEqual(2, Segments(result).Count);
        CollectionAssert.AreEqual(new[] { "Skipped bulged Polyline2D segment on layer 'Walls'." }, Warnings(result));
    }

    [Test]
    public void Parse_UnsupportedEntityTypes_AreIgnoredSilently()
    {
        string path = WriteDxf("unsupported.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
            doc.Entities.Add(new Circle { Layer = walls, Center = new XYZ(5, 5, 0), Radius = 1 });
        });

        object result = Parse(path, NewSettings());

        Assert.AreEqual(1, Segments(result).Count);
        Assert.AreEqual(0, Warnings(result).Count);
    }

    // ---- Parse: block inserts ----

    [Test]
    public void Parse_InsertedBlockEntities_AreExtractedWithRawBlockCoordinates()
    {
        string path = WriteDxf("insert.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 2, 0));
            doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(100, 50, 0), XScale = 3, YScale = 3, Rotation = 1.0, Layer = walls });
        });

        Seg segment = SingleSegment(Parse(path, NewSettings()));

        // The insert point, scale and rotation are NOT applied: the block-local coordinates are used as they are.
        AssertPoint(segment.Start, 0f, 0f, 0f);
        AssertPoint(segment.End, 2f, 0f, 0f);
        Assert.AreEqual("Walls", segment.LayerName);
        Assert.AreEqual("Line", segment.SourceType);
    }

    [Test]
    public void Parse_SameBlockInsertedTwice_ImportsItsContentTwiceUnlessDeduplicated()
    {
        string path = WriteDxf("insert-twice.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 2, 0));
            doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(0, 0, 0), Layer = walls });
            doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(50, 50, 0), Layer = walls });
        });

        Assert.AreEqual(2, Segments(Parse(path, NewSettings())).Count);
        Assert.AreEqual(1, Segments(Parse(path, NewSettings(dedupe: true))).Count);
    }

    [Test]
    public void Parse_InsertOnExcludedLayer_StillImportsBlockContentOnAllowedLayer()
    {
        string path = WriteDxf("insert-layer.dxf", doc =>
        {
            Layer furniture = AddLayer(doc, "Furniture");
            Layer walls = AddLayer(doc, "Walls");
            BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 2, 0));
            doc.Entities.Add(new Insert(block) { Layer = furniture });
        });

        object result = Parse(path, NewSettings(excluded: new[] { "Furniture" }));

        // Recursion into the block happens before the insert's own layer is checked.
        Assert.AreEqual(1, Segments(result).Count);
    }

    [Test]
    public void Parse_BlockContentOnExcludedLayer_IsSkipped()
    {
        string path = WriteDxf("insert-excluded-content.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            Layer furniture = AddLayer(doc, "Furniture");
            BlockRecord block = AddBlock(doc, "Blk", NewLine(furniture, 0, 0, 2, 0));
            doc.Entities.Add(new Insert(block) { Layer = walls });
        });

        object result = Parse(path, NewSettings(excluded: new[] { "Furniture" }));

        Assert.AreEqual(0, Segments(result).Count);
    }

    // ---- Parse: visibility, length and dedupe ----

    [Test]
    public void Parse_InvisibleEntities_AreSkippedUnlessIncluded()
    {
        string path = WriteDxf("invisible.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
            Line hidden = NewLine(walls, 0, 5, 4, 5);
            hidden.IsInvisible = true;
            doc.Entities.Add(hidden);
        });

        List<Seg> visibleOnly = Segments(Parse(path, NewSettings(includeInvisible: false)));
        List<Seg> all = Segments(Parse(path, NewSettings(includeInvisible: true)));

        Assert.AreEqual(1, visibleOnly.Count);
        AssertPoint(visibleOnly[0].Start, 0f, 0f, 0f);
        Assert.AreEqual(2, all.Count);
        AssertPoint(all[1].Start, 0f, 0f, 5f);
    }

    [Test]
    public void Parse_MinimumWallLength_FiltersShortSegmentsInWorldUnitsAfterScaling()
    {
        string path = WriteDxf("min-length.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 0, 0, 500, 0));
            doc.Entities.Add(NewLine(walls, 0, 10, 5000, 10));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings(scale: 0.001f, minLength: 1f)));

        // 500 CAD units = 0.5 m is dropped, 5000 CAD units = 5 m is kept.
        Assert.AreEqual(1, segments.Count);
        AssertPoint(segments[0].End, 5f, 0f, 0.01f);
    }

    [Test]
    public void Parse_DeduplicateSegments_RemovesReversedAndNearDuplicates()
    {
        string path = WriteDxf("dedupe.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
            doc.Entities.Add(NewLine(walls, 4, 0, 0, 0));
            doc.Entities.Add(NewLine(walls, 0.001, 0, 4.001, 0));
            doc.Entities.Add(NewLine(walls, 0, 1, 4, 1));
        });

        List<Seg> deduped = Segments(Parse(path, NewSettings(dedupe: true, tolerance: 0.01f)));
        List<Seg> raw = Segments(Parse(path, NewSettings(dedupe: false, tolerance: 0.01f)));

        Assert.AreEqual(2, deduped.Count);
        AssertPoint(deduped[0].Start, 0f, 0f, 0f);
        AssertPoint(deduped[0].End, 4f, 0f, 0f);
        AssertPoint(deduped[1].Start, 0f, 0f, 1f);
        Assert.AreEqual(4, raw.Count);
    }

    [Test]
    public void Parse_DeduplicateSegments_DoesNotMergeSegmentsFartherApartThanTolerance()
    {
        string path = WriteDxf("dedupe-far.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
            doc.Entities.Add(NewLine(walls, 0, 0.1, 4, 0.1));
        });

        Assert.AreEqual(2, Segments(Parse(path, NewSettings(dedupe: true, tolerance: 0.01f))).Count);
    }

    [Test]
    public void Parse_DeduplicateWithZeroTolerance_ThrowsOverflowException()
    {
        string path = WriteDxf("dedupe-zero.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
        });

        // Quantize divides by the tolerance; infinity/NaN cannot convert to Int64.
        Assert.Throws<OverflowException>(() => Parse(path, NewSettings(dedupe: true, tolerance: 0f)));
    }

    // ---- Parse: layer filtering ----

    [Test]
    public void Parse_ExcludedLayers_WinOverIncludedLayers()
    {
        string path = WriteDxf("excluded-wins.dxf", doc =>
        {
            Layer a = AddLayer(doc, "A");
            Layer b = AddLayer(doc, "B");
            doc.Entities.Add(NewLine(a, 0, 0, 4, 0));
            doc.Entities.Add(NewLine(b, 0, 5, 4, 5));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings(included: new[] { "A", "B" }, excluded: new[] { "b" })));

        Assert.AreEqual(1, segments.Count);
        Assert.AreEqual("A", segments[0].LayerName);
    }

    [Test]
    public void Parse_IncludedLayers_AreCaseInsensitiveAndOverrideKeyword()
    {
        string path = WriteDxf("included.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            Layer other = AddLayer(doc, "Other");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
            doc.Entities.Add(NewLine(other, 0, 5, 4, 5));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings(included: new[] { "WALLS" }, keyword: "other")));

        // With a non-empty include list the keyword is not consulted at all.
        Assert.AreEqual(1, segments.Count);
        Assert.AreEqual("Walls", segments[0].LayerName);
    }

    [Test]
    public void Parse_TargetLayerKeyword_MatchesSubstringCaseInsensitivelyWhenNoIncludedLayers()
    {
        string path = WriteDxf("keyword.dxf", doc =>
        {
            Layer wallA = AddLayer(doc, "WALL_A");
            Layer door = AddLayer(doc, "Door");
            Layer wallB = AddLayer(doc, "a-wall-b");
            doc.Entities.Add(NewLine(wallA, 0, 0, 4, 0));
            doc.Entities.Add(NewLine(door, 0, 5, 4, 5));
            doc.Entities.Add(NewLine(wallB, 0, 10, 4, 10));
        });

        List<Seg> segments = Segments(Parse(path, NewSettings(keyword: "Wall")));

        Assert.AreEqual(2, segments.Count);
        Assert.AreEqual("WALL_A", segments[0].LayerName);
        Assert.AreEqual("a-wall-b", segments[1].LayerName);
    }

    [Test]
    public void Parse_AvailableLayers_ListsAllDocumentLayersSortedAndIgnoresFilters()
    {
        string path = WriteDxf("available.dxf", doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            AddLayer(doc, "empty-layer");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
        });

        object result = Parse(path, NewSettings(included: new[] { "Walls" }));

        List<string> layers = GetProperty<List<string>>(result, "AvailableLayers");
        CollectionAssert.AreEqual(new[] { "0", "empty-layer", "Walls" }, layers);
    }

    [Test]
    public void Parse_ResolvedPath_IsTheFullPath()
    {
        string path = WriteDxf("resolved.dxf", doc => doc.Entities.Add(NewLine(AddLayer(doc, "Walls"), 0, 0, 4, 0)));
        Directory.SetCurrentDirectory(tempDirectory);

        object absolute = Parse(path, NewSettings());
        object relative = Parse("resolved.dxf", NewSettings());

        Assert.AreEqual(Path.GetFullPath(path), GetProperty<string>(absolute, "ResolvedPath"));
        Assert.AreEqual(Path.Combine(Directory.GetCurrentDirectory(), "resolved.dxf"), GetProperty<string>(relative, "ResolvedPath"));
    }

    // ---- DWG ----

    [Test]
    public void Parse_Dwg_ProducesTheSameSegmentsAsTheEquivalentDxf()
    {
        Action<CadDocument> build = doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 1, 2, 5, 2));
            doc.Entities.Add(NewLwPolyline(walls, true, new[] { new XY(0, 0), new XY(4, 0), new XY(4, 3) }));
        };
        string dxfPath = WriteDxf("same.dxf", build);
        string dwgPath = WriteDwg("same.dwg", build);

        List<Seg> fromDxf = Segments(Parse(dxfPath, NewSettings(scale: 0.5f)));
        List<Seg> fromDwg = Segments(Parse(dwgPath, NewSettings(scale: 0.5f)));

        Assert.AreEqual(4, fromDxf.Count);
        Assert.AreEqual(fromDxf.Count, fromDwg.Count);
        for (int i = 0; i < fromDxf.Count; i++)
        {
            AssertPoint(fromDwg[i].Start, fromDxf[i].Start.x, fromDxf[i].Start.y, fromDxf[i].Start.z);
            AssertPoint(fromDwg[i].End, fromDxf[i].End.x, fromDxf[i].End.y, fromDxf[i].End.z);
            Assert.AreEqual(fromDxf[i].LayerName, fromDwg[i].LayerName);
            Assert.AreEqual(fromDxf[i].SourceType, fromDwg[i].SourceType);
        }
    }

    // ---- LoadAvailableLayers ----

    [Test]
    public void LoadAvailableLayers_SortsCaseInsensitivelyAndIncludesTableAndBlockLayers()
    {
        string path = WriteDxf("layers.dxf", doc =>
        {
            Layer beta = AddLayer(doc, "beta");
            Layer alpha = AddLayer(doc, "Alpha");
            AddLayer(doc, "gamma");
            Layer inBlock = AddLayer(doc, "BlockOnly");
            doc.Entities.Add(NewLine(beta, 0, 0, 1, 0));
            doc.Entities.Add(NewLine(alpha, 0, 1, 1, 1));
            BlockRecord block = AddBlock(doc, "Blk", NewLine(inBlock, 0, 0, 2, 0));
            doc.Entities.Add(new Insert(block) { Layer = beta });
        });

        List<string> layers = LoadAvailableLayers(path);

        CollectionAssert.AreEqual(new[] { "0", "Alpha", "beta", "BlockOnly", "gamma" }, layers);
    }

    [Test]
    public void LoadAvailableLayers_MissingFile_ReturnsEmptyList()
    {
        Assert.AreEqual(0, LoadAvailableLayers(Path.Combine(tempDirectory, "missing.dxf")).Count);
        Assert.AreEqual(0, LoadAvailableLayers("").Count);
        Assert.AreEqual(0, LoadAvailableLayers(null).Count);
    }

    [Test]
    public void LoadAvailableLayers_RelativePath_ResolvesAgainstCurrentDirectory()
    {
        WriteDxf("relative.dxf", doc => AddLayer(doc, "OnlyHere"));
        Directory.SetCurrentDirectory(tempDirectory);

        List<string> layers = LoadAvailableLayers("relative.dxf");

        CollectionAssert.AreEqual(new[] { "0", "OnlyHere" }, layers);
    }

    [Test]
    public void LoadAvailableLayers_UnsupportedExtension_ThrowsNotSupportedException()
    {
        string path = Path.Combine(tempDirectory, "layers.txt");
        File.WriteAllText(path, "not cad");

        Assert.Throws<NotSupportedException>(() => LoadAvailableLayers(path));
    }

    // ---- Parse errors ----

    [Test]
    public void Parse_MissingFile_ThrowsFileNotFoundExceptionWithOriginalPath()
    {
        string path = Path.Combine(tempDirectory, "missing.dxf");

        FileNotFoundException exception = Assert.Throws<FileNotFoundException>(() => Parse(path, NewSettings()));

        Assert.AreEqual(path, exception.FileName);
    }

    [Test]
    public void Parse_BlankPath_ThrowsFileNotFoundException()
    {
        Assert.Throws<FileNotFoundException>(() => Parse("", NewSettings()));
        Assert.Throws<FileNotFoundException>(() => Parse(null, NewSettings()));
    }

    [Test]
    public void Parse_UnsupportedExtension_ThrowsNotSupportedExceptionDirectly()
    {
        string path = Path.Combine(tempDirectory, "drawing.txt");
        File.WriteAllText(path, "not cad");

        NotSupportedException exception = Assert.Throws<NotSupportedException>(() => Parse(path, NewSettings()));

        StringAssert.Contains(".txt", exception.Message);
    }

    [Test]
    public void Parse_NullSettings_ThrowsArgumentNullExceptionBeforeTouchingTheFile()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => Parse(Path.Combine(tempDirectory, "missing.dxf"), null));

        Assert.AreEqual("settings", exception.ParamName);
    }

    // ---- ShouldImportLayerByDefault ----

    [Test]
    public void ShouldImportLayerByDefault_BlankLayerOrNullSettings_ReturnsFalse()
    {
        object settings = NewSettings();

        Assert.IsFalse(ShouldImport(null, settings));
        Assert.IsFalse(ShouldImport("", settings));
        Assert.IsFalse(ShouldImport("   ", settings));
        Assert.IsFalse(ShouldImport("Walls", null));
    }

    [Test]
    public void ShouldImportLayerByDefault_ExcludedLayer_ReturnsFalseCaseInsensitively()
    {
        object settings = NewSettings(excluded: new[] { "Furniture" }, included: new[] { "furniture" });

        Assert.IsFalse(ShouldImport("FURNITURE", settings));
    }

    [Test]
    public void ShouldImportLayerByDefault_IncludedLayers_RestrictToMembershipCaseInsensitively()
    {
        object settings = NewSettings(included: new[] { "Walls", "Doors" }, keyword: "zzz");

        Assert.IsTrue(ShouldImport("walls", settings));
        Assert.IsTrue(ShouldImport("DOORS", settings));
        Assert.IsFalse(ShouldImport("Windows", settings));
        Assert.IsFalse(ShouldImport("zzz", settings));
    }

    [Test]
    public void ShouldImportLayerByDefault_Keyword_MatchesSubstringCaseInsensitively()
    {
        object settings = NewSettings(keyword: "WALL");

        Assert.IsTrue(ShouldImport("a-wall-b", settings));
        Assert.IsFalse(ShouldImport("Door", settings));
    }

    [Test]
    public void ShouldImportLayerByDefault_NoRestrictions_ReturnsTrue()
    {
        Assert.IsTrue(ShouldImport("Anything", NewSettings()));

        object nullLists = NewSettings();
        SetProperty(nullLists, "IncludedLayers", null);
        SetProperty(nullLists, "ExcludedLayers", null);
        Assert.IsTrue(ShouldImport("Anything", nullLists));
    }

    // ---- CenterSegmentsAtOrigin ----

    [Test]
    public void CenterSegmentsAtOrigin_ShiftsBoundsCenterToOffsetXZAndKeepsYLayerAndSource()
    {
        object segmentList = NewSegmentList(
            NewSegment(new Vector3(10f, 0.7f, 20f), new Vector3(14f, 0.7f, 20f), "Walls", "Line"),
            NewSegment(new Vector3(14f, 0.7f, 20f), new Vector3(14f, 0.7f, 26f), "Other", "LwPolyline"));

        CenterSegmentsAtOrigin(segmentList, 0f, new Vector3(1f, 5f, 2f));

        // Bounds centre (12, 23) moves to (1, 2): shift of (-11, -21). Y is not touched.
        List<Seg> segments = ToSegs((IEnumerable)segmentList);
        Assert.AreEqual(2, segments.Count);
        AssertPoint(segments[0].Start, -1f, 0.7f, -1f);
        AssertPoint(segments[0].End, 3f, 0.7f, -1f);
        AssertPoint(segments[1].Start, 3f, 0.7f, -1f);
        AssertPoint(segments[1].End, 3f, 0.7f, 5f);
        Assert.AreEqual("Walls", segments[0].LayerName);
        Assert.AreEqual("Line", segments[0].SourceType);
        Assert.AreEqual("Other", segments[1].LayerName);
        Assert.AreEqual("LwPolyline", segments[1].SourceType);
        AssertBoundsCenterXZ(segments, 1f, 2f);
    }

    [Test]
    public void CenterSegmentsAtOrigin_NonZeroDrawingPlaneY_DoesNotAffectXZShift()
    {
        object segmentList = NewSegmentList(
            NewSegment(new Vector3(0f, 3f, 0f), new Vector3(6f, 3f, 0f), "Walls", "Line"));

        CenterSegmentsAtOrigin(segmentList, 3f, Vector3.zero);

        Seg segment = ToSegs((IEnumerable)segmentList)[0];
        AssertPoint(segment.Start, -3f, 3f, 0f);
        AssertPoint(segment.End, 3f, 3f, 0f);
    }

    [Test]
    public void CenterSegmentsAtOrigin_AlreadyCentered_LeavesSegmentsUnchanged()
    {
        object segmentList = NewSegmentList(
            NewSegment(new Vector3(-2f, 0f, -1f), new Vector3(2f, 0f, -1f), "Walls", "Line"),
            NewSegment(new Vector3(2f, 0f, -1f), new Vector3(2f, 0f, 1f), "Walls", "Line"));

        CenterSegmentsAtOrigin(segmentList, 0f, Vector3.zero);

        List<Seg> segments = ToSegs((IEnumerable)segmentList);
        AssertPoint(segments[0].Start, -2f, 0f, -1f);
        AssertPoint(segments[0].End, 2f, 0f, -1f);
        AssertPoint(segments[1].End, 2f, 0f, 1f);
    }

    [Test]
    public void CenterSegmentsAtOrigin_EmptyOrNullList_IsNoOp()
    {
        object empty = NewSegmentList();

        CenterSegmentsAtOrigin(empty, 0f, Vector3.zero);
        CenterSegmentsAtOrigin(null, 0f, Vector3.zero);

        Assert.AreEqual(0, ((IList)empty).Count);
    }

    // ---- ResolveFilePath ----

    [Test]
    public void ResolveFilePath_Blank_ReturnsEmptyString()
    {
        Assert.AreEqual(string.Empty, ResolveFilePath(null));
        Assert.AreEqual(string.Empty, ResolveFilePath(""));
        Assert.AreEqual(string.Empty, ResolveFilePath("   "));
    }

    [Test]
    public void ResolveFilePath_RootedPath_ReturnsNormalizedFullPath()
    {
        string path = Path.Combine(tempDirectory, "sub", "..", "a.dxf");

        Assert.AreEqual(Path.Combine(tempDirectory, "a.dxf"), ResolveFilePath(path));
    }

    [Test]
    public void ResolveFilePath_RelativePath_IsCombinedWithCurrentDirectory()
    {
        Directory.SetCurrentDirectory(tempDirectory);
        string relative = Path.Combine("sub", "x.dxf");

        string resolved = ResolveFilePath(relative);

        Assert.AreEqual(Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), relative)), resolved);
        Assert.IsTrue(Path.IsPathRooted(resolved));
    }

    // ---- helpers: CAD documents ----

    private string WriteDxf(string fileName, Action<CadDocument> build)
    {
        CadDocument document = new CadDocument();
        build(document);
        string path = Path.Combine(tempDirectory, fileName);
        DxfWriter.Write(path, document, false);

        return path;
    }

    private string WriteDwg(string fileName, Action<CadDocument> build)
    {
        CadDocument document = new CadDocument();
        build(document);
        string path = Path.Combine(tempDirectory, fileName);
        DwgWriter.Write(path, document);

        return path;
    }

    private static Layer AddLayer(CadDocument document, string name)
    {
        Layer layer = new Layer(name);
        document.Layers.Add(layer);
        return layer;
    }

    private static BlockRecord AddBlock(CadDocument document, string name, params Entity[] entities)
    {
        BlockRecord block = new BlockRecord(name);
        document.BlockRecords.Add(block);
        for (int i = 0; i < entities.Length; i++)
        {
            block.Entities.Add(entities[i]);
        }

        return block;
    }

    private static Line NewLine(Layer layer, double x1, double y1, double x2, double y2)
    {
        return new Line(new XYZ(x1, y1, 0), new XYZ(x2, y2, 0)) { Layer = layer };
    }

    private static LwPolyline NewLwPolyline(Layer layer, bool closed, XY[] points)
    {
        LwPolyline polyline = new LwPolyline(points) { Layer = layer };
        polyline.IsClosed = closed;
        return polyline;
    }

    private static Polyline2D NewPolyline2D(Layer layer, bool closed, XY[] points)
    {
        Polyline2D polyline = new Polyline2D { Layer = layer };
        for (int i = 0; i < points.Length; i++)
        {
            polyline.Vertices.Add(new Vertex2D(new XYZ(points[i].X, points[i].Y, 0)));
        }

        polyline.IsClosed = closed;
        return polyline;
    }

    // ---- helpers: reflection access to the code under test ----

    private sealed class Seg
    {
        public Vector3 Start;
        public Vector3 End;
        public string LayerName;
        public string SourceType;
    }

    private static Type ServiceType
    {
        get { return GetAssemblyType("CadWallImportService"); }
    }

    private static object NewSettings(
        float scale = 1f,
        bool invertY = false,
        float planeY = 0f,
        Vector3 offset = default,
        float minLength = 0.001f,
        bool includeInvisible = false,
        bool dedupe = false,
        float tolerance = 0.01f,
        string[] included = null,
        string[] excluded = null,
        string keyword = "")
    {
        object settings = Activator.CreateInstance(GetAssemblyType("CadWallImportSettings"));
        SetProperty(settings, "CadUnitToWorldScale", scale);
        SetProperty(settings, "InvertCadY", invertY);
        SetProperty(settings, "DrawingPlaneY", planeY);
        SetProperty(settings, "ImportOffset", offset);
        SetProperty(settings, "MinimumWallLength", minLength);
        SetProperty(settings, "IncludeInvisibleEntities", includeInvisible);
        SetProperty(settings, "DeduplicateSegments", dedupe);
        SetProperty(settings, "DeduplicateTolerance", tolerance);
        SetProperty(settings, "IncludedLayers", included ?? new string[0]);
        SetProperty(settings, "ExcludedLayers", excluded ?? new string[0]);
        SetProperty(settings, "TargetLayerKeyword", keyword);
        return settings;
    }

    private static void SetProperty(object target, string name, object value)
    {
        target.GetType().GetProperty(name).SetValue(target, value);
    }

    private static T GetProperty<T>(object target, string name)
    {
        return (T)target.GetType().GetProperty(name).GetValue(target);
    }

    private static object InvokeStatic(string name, params object[] args)
    {
        MethodInfo method = ServiceType.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(method, name);
        try
        {
            return method.Invoke(null, args);
        }
        catch (TargetInvocationException exception)
        {
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }

    private static object Parse(string path, object settings)
    {
        return InvokeStatic("Parse", path, settings);
    }

    private static List<string> LoadAvailableLayers(string path)
    {
        return (List<string>)InvokeStatic("LoadAvailableLayers", path);
    }

    private static string ResolveFilePath(string path)
    {
        return (string)InvokeStatic("ResolveFilePath", path);
    }

    private static bool ShouldImport(string layerName, object settings)
    {
        return (bool)InvokeStatic("ShouldImportLayerByDefault", layerName, settings);
    }

    private static List<Seg> ToSegs(IEnumerable source)
    {
        List<Seg> result = new List<Seg>();
        foreach (object item in source)
        {
            result.Add(new Seg
            {
                Start = GetProperty<Vector3>(item, "Start"),
                End = GetProperty<Vector3>(item, "End"),
                LayerName = GetProperty<string>(item, "LayerName"),
                SourceType = GetProperty<string>(item, "SourceType"),
            });
        }

        return result;
    }

    private static List<Seg> Segments(object parseResult)
    {
        return ToSegs((IEnumerable)GetProperty<object>(parseResult, "Segments"));
    }

    private static List<string> Warnings(object parseResult)
    {
        return GetProperty<List<string>>(parseResult, "Warnings");
    }

    private static Seg SingleSegment(object parseResult)
    {
        List<Seg> segments = Segments(parseResult);
        Assert.AreEqual(1, segments.Count);
        return segments[0];
    }

    private static object NewSegment(Vector3 start, Vector3 end, string layerName, string sourceType)
    {
        return Activator.CreateInstance(GetAssemblyType("CadWallSegment"), start, end, layerName, sourceType);
    }

    private static object NewSegmentList(params object[] segments)
    {
        Type listType = typeof(List<>).MakeGenericType(GetAssemblyType("CadWallSegment"));
        IList list = (IList)Activator.CreateInstance(listType);
        for (int i = 0; i < segments.Length; i++)
        {
            list.Add(segments[i]);
        }

        return list;
    }

    private static void CenterSegmentsAtOrigin(object segmentList, float drawingPlaneY, Vector3 importOffset)
    {
        object service = Activator.CreateInstance(GetAssemblyType("DwgWallImportProcessingService"), true);
        MethodInfo method = service.GetType().GetMethod("CenterSegmentsAtOrigin");
        Assert.IsNotNull(method);
        method.Invoke(service, new object[] { segmentList, drawingPlaneY, importOffset });
    }

    // ---- helpers: assertions ----

    private static void AssertPoint(Vector3 actual, float x, float y, float z)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(1e-4f), "x");
        Assert.That(actual.y, Is.EqualTo(y).Within(1e-4f), "y");
        Assert.That(actual.z, Is.EqualTo(z).Within(1e-4f), "z");
    }

    private static void AssertBoundsCenterXZ(List<Seg> segments, float centerX, float centerZ)
    {
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        for (int i = 0; i < segments.Count; i++)
        {
            foreach (Vector3 point in new[] { segments[i].Start, segments[i].End })
            {
                minX = Mathf.Min(minX, point.x);
                maxX = Mathf.Max(maxX, point.x);
                minZ = Mathf.Min(minZ, point.z);
                maxZ = Mathf.Max(maxZ, point.z);
            }
        }

        Assert.That((minX + maxX) * 0.5f, Is.EqualTo(centerX).Within(1e-4f));
        Assert.That((minZ + maxZ) * 0.5f, Is.EqualTo(centerZ).Within(1e-4f));
    }
}
