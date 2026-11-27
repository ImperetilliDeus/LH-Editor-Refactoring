using System;
using System.Collections.Generic;
using System.IO;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using NUnit.Framework;
using UnityEngine;

// Pins the stream based CAD wall parser in LH.Core: no file path is involved anywhere in these tests.
public class CadWallParserTests
{
    // ---- TryGetFormat ----

    [Test]
    public void TryGetFormat_DwgAndDxf_AreCaseInsensitive()
    {
        Assert.IsTrue(CadWallParser.TryGetFormat(".dwg", out CadDrawingFormat dwg));
        Assert.AreEqual(CadDrawingFormat.Dwg, dwg);
        Assert.IsTrue(CadWallParser.TryGetFormat(".DXF", out CadDrawingFormat dxf));
        Assert.AreEqual(CadDrawingFormat.Dxf, dxf);
        Assert.IsTrue(CadWallParser.TryGetFormat(".Dwg", out dwg));
        Assert.AreEqual(CadDrawingFormat.Dwg, dwg);
    }

    [Test]
    public void TryGetFormat_OtherExtensions_ReturnFalse()
    {
        Assert.IsFalse(CadWallParser.TryGetFormat(".txt", out _));
        Assert.IsFalse(CadWallParser.TryGetFormat("dwg", out _));
        Assert.IsFalse(CadWallParser.TryGetFormat("", out _));
        Assert.IsFalse(CadWallParser.TryGetFormat(null, out _));
    }

    // ---- Parse from streams ----

    [Test]
    public void Parse_DxfStream_AppliesScaleInvertPlaneAndOffset()
    {
        byte[] bytes = DxfBytes(doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 100, 200, 300, 400));
        });

        CadWallImportParseResult result = ParseBytes(bytes, CadDrawingFormat.Dxf, NewSettings(scale: 0.01f, invertY: true, planeY: 0.5f, offset: new Vector3(10f, 100f, 20f)));

        Assert.AreEqual(1, result.Segments.Count);
        AssertPoint(result.Segments[0].Start, 11f, 100.5f, 18f);
        AssertPoint(result.Segments[0].End, 13f, 100.5f, 16f);
        Assert.AreEqual("Walls", result.Segments[0].LayerName);
        Assert.AreEqual("Line", result.Segments[0].SourceType);
        Assert.AreEqual(string.Empty, result.ResolvedPath);
    }

    [Test]
    public void Parse_DwgStream_ProducesTheSameSegmentsAsTheEquivalentDxfStream()
    {
        Action<CadDocument> build = doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLine(walls, 1, 2, 5, 2));
            doc.Entities.Add(NewLwPolyline(walls, true, new[] { new XY(0, 0), new XY(4, 0), new XY(4, 3) }));
        };
        CadWallImportSettings settings = NewSettings(scale: 0.5f, invertY: true, planeY: 0.25f, offset: new Vector3(1f, 2f, 3f));

        CadWallImportParseResult fromDxf = ParseBytes(DxfBytes(build), CadDrawingFormat.Dxf, settings);
        CadWallImportParseResult fromDwg = ParseBytes(DwgBytes(build), CadDrawingFormat.Dwg, settings);

        Assert.AreEqual(4, fromDxf.Segments.Count);
        Assert.AreEqual(fromDxf.Segments.Count, fromDwg.Segments.Count);
        for (int i = 0; i < fromDxf.Segments.Count; i++)
        {
            AssertPoint(fromDwg.Segments[i].Start, fromDxf.Segments[i].Start.x, fromDxf.Segments[i].Start.y, fromDxf.Segments[i].Start.z);
            AssertPoint(fromDwg.Segments[i].End, fromDxf.Segments[i].End.x, fromDxf.Segments[i].End.y, fromDxf.Segments[i].End.z);
            Assert.AreEqual(fromDxf.Segments[i].LayerName, fromDwg.Segments[i].LayerName);
            Assert.AreEqual(fromDxf.Segments[i].SourceType, fromDwg.Segments[i].SourceType);
        }

        CollectionAssert.AreEqual(fromDxf.AvailableLayers, fromDwg.AvailableLayers);
    }

    [Test]
    public void Parse_ClosedAndOpenPolylines_YieldEdgesAndSourceTypes()
    {
        byte[] bytes = DxfBytes(doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            doc.Entities.Add(NewLwPolyline(walls, false, new[] { new XY(0, 0), new XY(4, 0), new XY(4, 3) }));
            doc.Entities.Add(NewPolyline2D(walls, true, new[] { new XY(10, 0), new XY(14, 0), new XY(14, 3) }));
        });

        CadWallImportParseResult result = ParseBytes(bytes, CadDrawingFormat.Dxf, NewSettings());

        // open LwPolyline: 2 edges, closed Polyline2D triangle: 3 edges
        Assert.AreEqual(5, result.Segments.Count);
        Assert.AreEqual("LwPolyline", result.Segments[0].SourceType);
        Assert.AreEqual("LwPolyline", result.Segments[1].SourceType);
        Assert.AreEqual("Polyline2D", result.Segments[2].SourceType);
        AssertPoint(result.Segments[1].End, 4f, 0f, 3f);
        AssertPoint(result.Segments[4].Start, 14f, 0f, 3f);
        AssertPoint(result.Segments[4].End, 10f, 0f, 0f);
    }

    [Test]
    public void Parse_Document_NeedsNoFileOrStream()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings(scale: 2f));

        Assert.AreEqual(1, result.Segments.Count);
        AssertPoint(result.Segments[0].End, 8f, 0f, 0f);
        CollectionAssert.AreEqual(new[] { "0", "Walls" }, result.AvailableLayers);
    }

    // ---- Available layers ----

    [Test]
    public void Parse_AvailableLayers_ComeFromTheSameReadSortedAndIgnoreFilters()
    {
        byte[] bytes = DxfBytes(doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            AddLayer(doc, "empty-layer");
            doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
        });

        CadWallImportParseResult result = ParseBytes(bytes, CadDrawingFormat.Dxf, NewSettings(included: new[] { "Walls" }));

        Assert.AreEqual(1, result.Segments.Count);
        CollectionAssert.AreEqual(new[] { "0", "empty-layer", "Walls" }, result.AvailableLayers);
    }

    [Test]
    public void LoadAvailableLayers_Stream_SortsCaseInsensitivelyAndIncludesTableAndBlockLayers()
    {
        byte[] bytes = DxfBytes(doc =>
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

        List<string> layers = CadWallParser.LoadAvailableLayers(new MemoryStream(bytes), CadDrawingFormat.Dxf);

        CollectionAssert.AreEqual(new[] { "0", "Alpha", "beta", "BlockOnly", "gamma" }, layers);
    }

    [Test]
    public void LoadAvailableLayers_DwgStream_ListsTableOnlyLayer()
    {
        byte[] bytes = DwgBytes(doc =>
        {
            AddLayer(doc, "OnlyInTable");
            doc.Entities.Add(NewLine(AddLayer(doc, "Walls"), 0, 0, 1, 0));
        });

        List<string> layers = CadWallParser.LoadAvailableLayers(new MemoryStream(bytes), CadDrawingFormat.Dwg);

        CollectionAssert.Contains(layers, "OnlyInTable");
        CollectionAssert.Contains(layers, "Walls");
        CollectionAssert.AreEqual(SortedCopy(layers), layers);
    }

    [Test]
    public void CollectAvailableLayers_Document_IncludesTableOnlyLayer()
    {
        CadDocument doc = new CadDocument();
        AddLayer(doc, "zeta");
        AddLayer(doc, "Alpha");

        CollectionAssert.AreEqual(new[] { "0", "Alpha", "zeta" }, CadWallParser.CollectAvailableLayers(doc));
    }

    // ---- Layer filters ----

    [Test]
    public void Parse_ExcludedLayers_WinOverIncludedLayers()
    {
        CadDocument doc = new CadDocument();
        Layer a = AddLayer(doc, "A");
        Layer b = AddLayer(doc, "B");
        doc.Entities.Add(NewLine(a, 0, 0, 4, 0));
        doc.Entities.Add(NewLine(b, 0, 5, 4, 5));

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings(included: new[] { "A", "B" }, excluded: new[] { "b" }));

        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual("A", result.Segments[0].LayerName);
    }

    [Test]
    public void Parse_IncludedLayers_AreCaseInsensitiveAndOverrideKeyword()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        Layer other = AddLayer(doc, "Other");
        doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
        doc.Entities.Add(NewLine(other, 0, 5, 4, 5));

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings(included: new[] { "WALLS" }, keyword: "other"));

        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual("Walls", result.Segments[0].LayerName);
    }

    [Test]
    public void Parse_TargetLayerKeyword_MatchesSubstringCaseInsensitively()
    {
        CadDocument doc = new CadDocument();
        Layer wallA = AddLayer(doc, "WALL_A");
        Layer door = AddLayer(doc, "Door");
        Layer wallB = AddLayer(doc, "a-wall-b");
        doc.Entities.Add(NewLine(wallA, 0, 0, 4, 0));
        doc.Entities.Add(NewLine(door, 0, 5, 4, 5));
        doc.Entities.Add(NewLine(wallB, 0, 10, 4, 10));

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings(keyword: "Wall"));

        Assert.AreEqual(2, result.Segments.Count);
        Assert.AreEqual("WALL_A", result.Segments[0].LayerName);
        Assert.AreEqual("a-wall-b", result.Segments[1].LayerName);
    }

    // ---- Bulges ----

    [Test]
    public void Parse_BulgedLwPolylineSegment_IsSkippedWithWarning()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        LwPolyline polyline = NewLwPolyline(walls, false, new[] { new XY(0, 0), new XY(2, 0), new XY(2, 2), new XY(0, 2) });
        polyline.Vertices[1].Bulge = 0.5;
        doc.Entities.Add(polyline);

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings());

        Assert.AreEqual(2, result.Segments.Count);
        AssertPoint(result.Segments[0].End, 2f, 0f, 0f);
        AssertPoint(result.Segments[1].Start, 2f, 0f, 2f);
        CollectionAssert.AreEqual(new[] { "Skipped bulged LwPolyline segment on layer 'Walls'." }, result.Warnings);
    }

    [Test]
    public void Parse_BulgedPolyline2DSegment_IsSkippedWithWarning()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        Polyline2D polyline = NewPolyline2D(walls, false, new[] { new XY(0, 0), new XY(2, 0), new XY(2, 2), new XY(0, 2) });
        polyline.Vertices[1].Bulge = 0.5;
        doc.Entities.Add(polyline);

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings());

        Assert.AreEqual(2, result.Segments.Count);
        CollectionAssert.AreEqual(new[] { "Skipped bulged Polyline2D segment on layer 'Walls'." }, result.Warnings);
    }

    // ---- Blocks ----

    [Test]
    public void Parse_InsertedBlockEntities_ArePlacedByTheInsertTransform()
    {
        byte[] bytes = DxfBytes(doc =>
        {
            Layer walls = AddLayer(doc, "Walls");
            BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 2, 0));
            doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(100, 50, 0), XScale = 3, YScale = 3, Rotation = 1.0, Layer = walls });
        });

        CadWallImportParseResult result = ParseBytes(bytes, CadDrawingFormat.Dxf, NewSettings());

        Assert.AreEqual(1, result.Segments.Count);
        AssertPoint(result.Segments[0].Start, 100f, 0f, 50f);
        AssertPoint(result.Segments[0].End, 103.241814f, 0f, 55.048826f);
        Assert.AreEqual("Walls", result.Segments[0].LayerName);
    }

    [Test]
    public void Parse_BlockBasePoint_IsSubtractedBeforePlacing()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 10, 0, 12, 0));
        block.BlockEntity.BasePoint = new XYZ(10, 0, 0);
        doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(100, 50, 0), Layer = walls });

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings());

        Assert.AreEqual(1, result.Segments.Count);
        AssertPoint(result.Segments[0].Start, 100f, 0f, 50f);
        AssertPoint(result.Segments[0].End, 102f, 0f, 50f);
    }

    [Test]
    public void Parse_NestedInserts_CombineTheirTransforms()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        BlockRecord inner = AddBlock(doc, "Inner", NewLine(walls, 0, 0, 1, 0));
        BlockRecord outer = AddBlock(doc, "Outer");
        outer.BlockEntity.BasePoint = new XYZ(10, 0, 0);
        outer.Entities.Add(new Insert(inner) { InsertPoint = new XYZ(20, 0, 0), Layer = walls });
        doc.Entities.Add(new Insert(outer) { InsertPoint = new XYZ(100, 50, 0), XScale = 2, YScale = 2, Rotation = Math.PI / 2, Layer = walls });

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings());

        // Inner line at (10,0) relative to the outer base point, doubled and turned a quarter: (100,70)-(100,72).
        Assert.AreEqual(1, result.Segments.Count);
        AssertPoint(result.Segments[0].Start, 100f, 0f, 70f);
        AssertPoint(result.Segments[0].End, 100f, 0f, 72f);
    }

    [Test]
    public void Parse_InsertArray_PlacesOneCopyPerRowAndColumn()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 1, 0));
        doc.Entities.Add(new Insert(block) { RowCount = 2, ColumnCount = 2, RowSpacing = 5, ColumnSpacing = 3, Layer = walls });

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings());

        Assert.AreEqual(4, result.Segments.Count);
        AssertPoint(result.Segments[0].Start, 0f, 0f, 0f);
        AssertPoint(result.Segments[1].Start, 3f, 0f, 0f);
        AssertPoint(result.Segments[2].Start, 0f, 0f, 5f);
        AssertPoint(result.Segments[3].Start, 3f, 0f, 5f);
    }

    [Test]
    public void Parse_HiddenInsert_HidesItsContentUnlessHiddenEntitiesAreIncluded()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 2, 0));
        doc.Entities.Add(new Insert(block) { IsInvisible = true, Layer = walls });

        Assert.AreEqual(0, CadWallParser.Parse(doc, NewSettings()).Segments.Count);
        Assert.AreEqual(1, CadWallParser.Parse(doc, NewSettings(includeInvisible: true)).Segments.Count);
    }

    [Test]
    public void Parse_LayerZeroInsideABlock_TakesTheInsertLayer()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "A-WALL");
        Layer furniture = AddLayer(doc, "Furniture");
        BlockRecord block = AddBlock(doc, "Blk", new Line { StartPoint = new XYZ(0, 0, 0), EndPoint = new XYZ(2, 0, 0) });
        doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(0, 0, 0), Layer = walls });
        doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(0, 10, 0), Layer = furniture });

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings(keyword: "wall"));

        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual("A-WALL", result.Segments[0].LayerName);
        AssertPoint(result.Segments[0].Start, 0f, 0f, 0f);
    }

    [Test]
    public void Parse_WallLayerContentInsideABlockOnAnotherLayer_StillMatchesTheKeyword()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "A-WALL");
        Layer blocks = AddLayer(doc, "Blocks");
        BlockRecord block = AddBlock(doc, "Blk", NewLine(walls, 0, 0, 2, 0));
        doc.Entities.Add(new Insert(block) { InsertPoint = new XYZ(5, 5, 0), Layer = blocks });

        CadWallImportParseResult result = CadWallParser.Parse(doc, NewSettings(keyword: "wall"));

        Assert.AreEqual(1, result.Segments.Count);
        Assert.AreEqual("A-WALL", result.Segments[0].LayerName);
        AssertPoint(result.Segments[0].Start, 5f, 0f, 5f);
    }

    // ---- Dedupe ----

    [Test]
    public void Parse_DeduplicateSegments_RemovesReversedAndNearDuplicates()
    {
        CadDocument doc = new CadDocument();
        Layer walls = AddLayer(doc, "Walls");
        doc.Entities.Add(NewLine(walls, 0, 0, 4, 0));
        doc.Entities.Add(NewLine(walls, 4, 0, 0, 0));
        doc.Entities.Add(NewLine(walls, 0.001, 0, 4.001, 0));
        doc.Entities.Add(NewLine(walls, 0, 1, 4, 1));

        CadWallImportParseResult deduped = CadWallParser.Parse(doc, NewSettings(dedupe: true, tolerance: 0.1f));
        CadWallImportParseResult raw = CadWallParser.Parse(doc, NewSettings(dedupe: false, tolerance: 0.1f));

        Assert.AreEqual(2, deduped.Segments.Count);
        AssertPoint(deduped.Segments[1].Start, 0f, 0f, 1f);
        Assert.AreEqual(4, raw.Segments.Count);
    }

    // ---- Errors ----

    [Test]
    public void Parse_NullSettings_ThrowsArgumentNullException()
    {
        ArgumentNullException fromStream = Assert.Throws<ArgumentNullException>(
            () => CadWallParser.Parse(new MemoryStream(), CadDrawingFormat.Dxf, null));
        ArgumentNullException fromDocument = Assert.Throws<ArgumentNullException>(
            () => CadWallParser.Parse(new CadDocument(), null));

        Assert.AreEqual("settings", fromStream.ParamName);
        Assert.AreEqual("settings", fromDocument.ParamName);
    }

    [Test]
    public void ReadAndParse_NullStream_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => CadWallParser.Read(null, CadDrawingFormat.Dxf));
        Assert.Throws<ArgumentNullException>(() => CadWallParser.LoadAvailableLayers(null, CadDrawingFormat.Dwg));
        Assert.Throws<ArgumentNullException>(() => CadWallParser.Parse((Stream)null, CadDrawingFormat.Dxf, NewSettings()));
    }

    // ---- ShouldImportLayerByDefault ----

    [Test]
    public void ShouldImportLayerByDefault_BlankLayerOrNullSettings_ReturnsFalse()
    {
        CadWallImportSettings settings = NewSettings();

        Assert.IsFalse(CadWallParser.ShouldImportLayerByDefault(null, settings));
        Assert.IsFalse(CadWallParser.ShouldImportLayerByDefault("   ", settings));
        Assert.IsFalse(CadWallParser.ShouldImportLayerByDefault("Walls", null));
    }

    [Test]
    public void ShouldImportLayerByDefault_AppliesExcludeIncludeKeywordInOrder()
    {
        Assert.IsFalse(CadWallParser.ShouldImportLayerByDefault("FURNITURE", NewSettings(excluded: new[] { "Furniture" }, included: new[] { "furniture" })));

        CadWallImportSettings included = NewSettings(included: new[] { "Walls", "Doors" }, keyword: "zzz");
        Assert.IsTrue(CadWallParser.ShouldImportLayerByDefault("walls", included));
        Assert.IsFalse(CadWallParser.ShouldImportLayerByDefault("zzz", included));

        CadWallImportSettings keyword = NewSettings(keyword: "WALL");
        Assert.IsTrue(CadWallParser.ShouldImportLayerByDefault("a-wall-b", keyword));
        Assert.IsFalse(CadWallParser.ShouldImportLayerByDefault("Door", keyword));

        Assert.IsTrue(CadWallParser.ShouldImportLayerByDefault("Anything", NewSettings()));
    }

    // ---- CenterAtOrigin ----

    [Test]
    public void CenterAtOrigin_ShiftsBoundsCenterToOffsetXZAndKeepsYLayerAndSource()
    {
        List<CadWallSegment> segments = new List<CadWallSegment>
        {
            new CadWallSegment(new Vector3(10f, 0.7f, 20f), new Vector3(14f, 0.7f, 20f), "Walls", "Line"),
            new CadWallSegment(new Vector3(14f, 0.7f, 20f), new Vector3(14f, 0.7f, 26f), "Other", "LwPolyline"),
        };

        CadWallSegments.CenterAtOrigin(segments, 0f, new Vector3(1f, 5f, 2f));

        // Bounds centre (12, 23) moves to (1, 2): shift of (-11, -21).
        AssertPoint(segments[0].Start, -1f, 0.7f, -1f);
        AssertPoint(segments[0].End, 3f, 0.7f, -1f);
        AssertPoint(segments[1].End, 3f, 0.7f, 5f);
        Assert.AreEqual("Walls", segments[0].LayerName);
        Assert.AreEqual("Line", segments[0].SourceType);
        Assert.AreEqual("Other", segments[1].LayerName);
        Assert.AreEqual("LwPolyline", segments[1].SourceType);
    }

    [Test]
    public void CenterAtOrigin_AlreadyCenteredEmptyOrNull_IsNoOp()
    {
        List<CadWallSegment> segments = new List<CadWallSegment>
        {
            new CadWallSegment(new Vector3(-2f, 0f, -1f), new Vector3(2f, 0f, 1f), "Walls", "Line"),
        };

        CadWallSegments.CenterAtOrigin(segments, 0f, Vector3.zero);
        CadWallSegments.CenterAtOrigin(new List<CadWallSegment>(), 0f, Vector3.zero);
        CadWallSegments.CenterAtOrigin(null, 0f, Vector3.zero);

        AssertPoint(segments[0].Start, -2f, 0f, -1f);
        AssertPoint(segments[0].End, 2f, 0f, 1f);
    }

    // ---- helpers ----

    private static CadWallImportParseResult ParseBytes(byte[] bytes, CadDrawingFormat format, CadWallImportSettings settings)
    {
        using (MemoryStream stream = new MemoryStream(bytes))
        {
            return CadWallParser.Parse(stream, format, settings);
        }
    }

    private static byte[] DxfBytes(Action<CadDocument> build)
    {
        CadDocument document = new CadDocument();
        build(document);
        MemoryStream stream = new MemoryStream();
        DxfWriter.Write(stream, document, false);
        return stream.ToArray();
    }

    private static byte[] DwgBytes(Action<CadDocument> build)
    {
        CadDocument document = new CadDocument();
        build(document);
        MemoryStream stream = new MemoryStream();
        DwgWriter.Write(stream, document);
        return stream.ToArray();
    }

    private static List<string> SortedCopy(List<string> source)
    {
        List<string> copy = new List<string>(source);
        copy.Sort(StringComparer.OrdinalIgnoreCase);
        return copy;
    }

    private static CadWallImportSettings NewSettings(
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
        return new CadWallImportSettings
        {
            CadUnitToWorldScale = scale,
            InvertCadY = invertY,
            DrawingPlaneY = planeY,
            ImportOffset = offset,
            MinimumWallLength = minLength,
            IncludeInvisibleEntities = includeInvisible,
            DeduplicateSegments = dedupe,
            DeduplicateTolerance = tolerance,
            IncludedLayers = included ?? new string[0],
            ExcludedLayers = excluded ?? new string[0],
            TargetLayerKeyword = keyword,
        };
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

    private static void AssertPoint(Vector3 actual, float x, float y, float z)
    {
        Assert.That(actual.x, Is.EqualTo(x).Within(1e-4f), "x");
        Assert.That(actual.y, Is.EqualTo(y).Within(1e-4f), "y");
        Assert.That(actual.z, Is.EqualTo(z).Within(1e-4f), "z");
    }
}
