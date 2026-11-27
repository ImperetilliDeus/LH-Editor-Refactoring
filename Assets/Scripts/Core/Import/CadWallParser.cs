using System;
using System.Collections.Generic;
using System.IO;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using UnityEngine;

public readonly struct CadWallSegment
{
    public CadWallSegment(Vector3 start, Vector3 end, string layerName, string sourceType)
    {
        Start = start;
        End = end;
        LayerName = layerName ?? string.Empty;
        SourceType = sourceType ?? string.Empty;
    }

    public Vector3 Start { get; }
    public Vector3 End { get; }
    public string LayerName { get; }
    public string SourceType { get; }
}

public sealed class CadWallImportSettings
{
    public float CadUnitToWorldScale { get; set; }
    public bool InvertCadY { get; set; }
    public float DrawingPlaneY { get; set; }
    public Vector3 ImportOffset { get; set; }
    public float MinimumWallLength { get; set; }
    public bool IncludeInvisibleEntities { get; set; }
    public bool DeduplicateSegments { get; set; }
    public float DeduplicateTolerance { get; set; }
    public string[] IncludedLayers { get; set; } = Array.Empty<string>();
    public string[] ExcludedLayers { get; set; } = Array.Empty<string>();
    public string TargetLayerKeyword { get; set; } = string.Empty;
}

public sealed class CadWallImportParseResult
{
    // The file the drawing came from, when it came from a file.
    public string ResolvedPath { get; set; } = string.Empty;
    public List<CadWallSegment> Segments { get; set; } = new List<CadWallSegment>();
    public List<string> AvailableLayers { get; set; } = new List<string>();
    public List<string> Warnings { get; set; } = new List<string>();
}

public enum CadDrawingFormat
{
    Dwg,
    Dxf,
}

// Reads wall line segments from a DWG or DXF drawing given as a stream. Lines and straight polyline edges on the
// chosen layers become segments on the XZ plane; arcs (bulged polyline edges) are skipped with a warning.
// Block inserts are expanded the way AutoCAD draws them: block content is moved by the insert's base point,
// scale, rotation and row/column array, nested inserts combine their transforms, entities on layer "0" inside a
// block take the insert's layer, and a hidden insert or one on an excluded layer hides its content. Insert
// extrusion (a normal other than +Z) is not applied.
public static class CadWallParser
{
    public static bool TryGetFormat(string extension, out CadDrawingFormat format)
    {
        if (string.Equals(extension, ".dwg", StringComparison.OrdinalIgnoreCase))
        {
            format = CadDrawingFormat.Dwg;
            return true;
        }

        if (string.Equals(extension, ".dxf", StringComparison.OrdinalIgnoreCase))
        {
            format = CadDrawingFormat.Dxf;
            return true;
        }

        format = default;
        return false;
    }

    public static CadDocument Read(Stream stream, CadDrawingFormat format)
    {
        if (stream == null)
        {
            throw new ArgumentNullException(nameof(stream));
        }

        return format == CadDrawingFormat.Dwg ? DwgReader.Read(stream) : DxfReader.Read(stream);
    }

    public static List<string> LoadAvailableLayers(Stream stream, CadDrawingFormat format)
    {
        return CollectAvailableLayers(Read(stream, format));
    }

    public static CadWallImportParseResult Parse(Stream stream, CadDrawingFormat format, CadWallImportSettings settings)
    {
        if (settings == null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        return Parse(Read(stream, format), settings);
    }

    public static CadWallImportParseResult Parse(CadDocument document, CadWallImportSettings settings)
    {
        if (settings == null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        var uniqueSegmentKeys = new HashSet<string>(StringComparer.Ordinal);
        var warnings = new List<string>();
        var segments = new List<CadWallSegment>();
        ExtractSegmentsRecursive(document.Entities, PlaneTransform.Identity, null, settings, uniqueSegmentKeys, warnings, segments);

        return new CadWallImportParseResult
        {
            Segments = segments,
            AvailableLayers = CollectAvailableLayers(document),
            Warnings = warnings,
        };
    }

    // Layers used by entities (also inside blocks) plus every layer in the layer table, sorted ignoring case.
    public static List<string> CollectAvailableLayers(CadDocument document)
    {
        var uniqueLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectLayerNamesFromEntities(document.Entities, uniqueLayers);

        if (document.Layers != null)
        {
            foreach (var layer in document.Layers)
            {
                if (layer == null || string.IsNullOrWhiteSpace(layer.Name))
                {
                    continue;
                }

                uniqueLayers.Add(layer.Name);
            }
        }

        var layers = new List<string>(uniqueLayers);
        layers.Sort(StringComparer.OrdinalIgnoreCase);
        return layers;
    }

    public static bool ShouldImportLayerByDefault(string layerName, CadWallImportSettings settings)
    {
        if (string.IsNullOrWhiteSpace(layerName) || settings == null)
        {
            return false;
        }

        if (ContainsLayer(settings.ExcludedLayers, layerName))
        {
            return false;
        }

        if (settings.IncludedLayers != null && settings.IncludedLayers.Length > 0)
        {
            return ContainsLayer(settings.IncludedLayers, layerName);
        }

        if (!string.IsNullOrWhiteSpace(settings.TargetLayerKeyword))
        {
            return layerName.IndexOf(settings.TargetLayerKeyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        return true;
    }

    private static void CollectLayerNamesFromEntities(IEnumerable<Entity> entities, HashSet<string> results)
    {
        if (entities == null || results == null)
        {
            return;
        }

        foreach (Entity entity in entities)
        {
            if (entity == null)
            {
                continue;
            }

            string layerName = GetLayerName(entity);
            if (!string.IsNullOrWhiteSpace(layerName))
            {
                results.Add(layerName);
            }

            if (entity is Insert insert && insert.Block != null)
            {
                CollectLayerNamesFromEntities(insert.Block.Entities, results);
            }
        }
    }

    private static void ExtractSegmentsRecursive(
        IEnumerable<Entity> entities,
        PlaneTransform transform,
        string insertLayer,
        CadWallImportSettings settings,
        HashSet<string> uniqueSegmentKeys,
        List<string> warnings,
        List<CadWallSegment> results)
    {
        if (entities == null || settings == null || uniqueSegmentKeys == null || warnings == null || results == null)
        {
            return;
        }

        foreach (Entity entity in entities)
        {
            if (entity == null)
            {
                continue;
            }

            string layerName = EffectiveLayerName(entity, insertLayer);
            if (entity is Insert insert)
            {
                ExtractInsert(insert, layerName, transform, settings, uniqueSegmentKeys, warnings, results);
                continue;
            }

            if (!ShouldImportEntity(entity, layerName, settings))
            {
                continue;
            }

            switch (entity)
            {
                case Line line:
                    AddSegment(transform, line.StartPoint.X, line.StartPoint.Y, line.EndPoint.X, line.EndPoint.Y, layerName, nameof(Line), settings, uniqueSegmentKeys, results);
                    break;
                case LwPolyline lwPolyline:
                    ExtractLwPolylineSegments(lwPolyline, layerName, transform, settings, uniqueSegmentKeys, warnings, results);
                    break;
                case Polyline2D polyline2D:
                    ExtractPolyline2DSegments(polyline2D, layerName, transform, settings, uniqueSegmentKeys, warnings, results);
                    break;
            }
        }
    }

    // Layer filters choose which layers hold walls, so they apply to the block's entities; only hiding the insert
    // or excluding its layer hides the whole block, as turning a layer off does in AutoCAD.
    private static void ExtractInsert(
        Insert insert,
        string layerName,
        PlaneTransform transform,
        CadWallImportSettings settings,
        HashSet<string> uniqueSegmentKeys,
        List<string> warnings,
        List<CadWallSegment> results)
    {
        if (insert.Block == null ||
            (!settings.IncludeInvisibleEntities && insert.IsInvisible) ||
            ContainsLayer(settings.ExcludedLayers, layerName))
        {
            return;
        }

        int rows = Math.Max(1, (int)insert.RowCount);
        int columns = Math.Max(1, (int)insert.ColumnCount);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                PlaneTransform blockToWorld = transform.Then(PlaneTransform.ForInsert(insert, row, column));
                ExtractSegmentsRecursive(insert.Block.Entities, blockToWorld, layerName, settings, uniqueSegmentKeys, warnings, results);
            }
        }
    }

    // Inside a block, entities on layer "0" belong to the layer of the insert that places them.
    private static string EffectiveLayerName(Entity entity, string insertLayer)
    {
        string layerName = GetLayerName(entity);
        return insertLayer != null && string.Equals(layerName, "0", StringComparison.Ordinal) ? insertLayer : layerName;
    }

    private static bool ShouldImportEntity(Entity entity, string layerName, CadWallImportSettings settings)
    {
        if (!settings.IncludeInvisibleEntities && entity.IsInvisible)
        {
            return false;
        }

        if (!IsLayerIncluded(layerName, settings))
        {
            return false;
        }

        return entity is Line || entity is LwPolyline || entity is Polyline2D;
    }

    private static bool IsLayerIncluded(string layerName, CadWallImportSettings settings)
    {
        if (ContainsLayer(settings.ExcludedLayers, layerName))
        {
            return false;
        }

        if (settings.IncludedLayers == null || settings.IncludedLayers.Length == 0)
        {
            return string.IsNullOrWhiteSpace(settings.TargetLayerKeyword) ||
                   (!string.IsNullOrWhiteSpace(layerName) &&
                    layerName.IndexOf(settings.TargetLayerKeyword, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        return ContainsLayer(settings.IncludedLayers, layerName);
    }

    private static bool ContainsLayer(string[] layers, string layerName)
    {
        if (layers == null || string.IsNullOrWhiteSpace(layerName))
        {
            return false;
        }

        for (int i = 0; i < layers.Length; i++)
        {
            if (string.Equals(layers[i], layerName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void ExtractLwPolylineSegments(
        LwPolyline polyline,
        string layerName,
        PlaneTransform transform,
        CadWallImportSettings settings,
        HashSet<string> uniqueSegmentKeys,
        List<string> warnings,
        List<CadWallSegment> results)
    {
        if (polyline == null || polyline.Vertices == null || polyline.Vertices.Count < 2)
        {
            return;
        }

        for (int i = 0; i < polyline.Vertices.Count; i++)
        {
            LwPolyline.Vertex current = polyline.Vertices[i];
            LwPolyline.Vertex next = i + 1 < polyline.Vertices.Count
                ? polyline.Vertices[i + 1]
                : (polyline.IsClosed ? polyline.Vertices[0] : null);

            if (next == null)
            {
                break;
            }

            if (!Mathf.Approximately((float)current.Bulge, 0f))
            {
                warnings.Add($"Skipped bulged LwPolyline segment on layer '{layerName}'.");
                continue;
            }

            AddSegment(transform, current.Location.X, current.Location.Y, next.Location.X, next.Location.Y, layerName, nameof(LwPolyline), settings, uniqueSegmentKeys, results);
        }
    }

    private static void ExtractPolyline2DSegments(
        Polyline2D polyline,
        string layerName,
        PlaneTransform transform,
        CadWallImportSettings settings,
        HashSet<string> uniqueSegmentKeys,
        List<string> warnings,
        List<CadWallSegment> results)
    {
        if (polyline == null || polyline.Vertices == null || polyline.Vertices.Count < 2)
        {
            return;
        }

        for (int i = 0; i < polyline.Vertices.Count; i++)
        {
            Vertex current = polyline.Vertices[i];
            Vertex next = i + 1 < polyline.Vertices.Count
                ? polyline.Vertices[i + 1]
                : (polyline.IsClosed ? polyline.Vertices[0] : null);

            if (next == null)
            {
                break;
            }

            if (!Mathf.Approximately((float)current.Bulge, 0f))
            {
                warnings.Add($"Skipped bulged Polyline2D segment on layer '{layerName}'.");
                continue;
            }

            AddSegment(transform, current.Location.X, current.Location.Y, next.Location.X, next.Location.Y, layerName, nameof(Polyline2D), settings, uniqueSegmentKeys, results);
        }
    }

    private static void AddSegment(
        PlaneTransform transform,
        double startX,
        double startY,
        double endX,
        double endY,
        string layerName,
        string sourceType,
        CadWallImportSettings settings,
        HashSet<string> uniqueSegmentKeys,
        List<CadWallSegment> results)
    {
        transform.Apply(startX, startY, out startX, out startY);
        transform.Apply(endX, endY, out endX, out endY);
        Vector3 start = ConvertCadPoint(startX, startY, settings);
        Vector3 end = ConvertCadPoint(endX, endY, settings);

        if ((end - start).sqrMagnitude < settings.MinimumWallLength * settings.MinimumWallLength)
        {
            return;
        }

        if (settings.DeduplicateSegments)
        {
            string key = BuildSegmentKey(start, end, settings.DeduplicateTolerance);
            if (!uniqueSegmentKeys.Add(key))
            {
                return;
            }
        }

        results.Add(new CadWallSegment(start, end, layerName, sourceType));
    }

    private static Vector3 ConvertCadPoint(double x, double y, CadWallImportSettings settings)
    {
        float worldX = (float)x * settings.CadUnitToWorldScale;
        float worldZ = (float)y * settings.CadUnitToWorldScale * (settings.InvertCadY ? -1f : 1f);
        return new Vector3(worldX, settings.DrawingPlaneY, worldZ) + settings.ImportOffset;
    }

    private static string BuildSegmentKey(Vector3 start, Vector3 end, float deduplicateTolerance)
    {
        if (ComparePoints(start, end) > 0)
        {
            Vector3 temp = start;
            start = end;
            end = temp;
        }

        return $"{Quantize(start.x, deduplicateTolerance)}|{Quantize(start.z, deduplicateTolerance)}|{Quantize(end.x, deduplicateTolerance)}|{Quantize(end.z, deduplicateTolerance)}";
    }

    private static int ComparePoints(Vector3 left, Vector3 right)
    {
        int xCompare = left.x.CompareTo(right.x);
        if (xCompare != 0)
        {
            return xCompare;
        }

        return left.z.CompareTo(right.z);
    }

    private static long Quantize(float value, float deduplicateTolerance)
    {
        return Convert.ToInt64(Math.Round(value / deduplicateTolerance, MidpointRounding.AwayFromZero));
    }

    private static string GetLayerName(Entity entity)
    {
        return entity?.Layer != null ? entity.Layer.Name : string.Empty;
    }

    // A 2D affine map in drawing units: (x, y) -> (a x + b y + tx, c x + d y + ty).
    private readonly struct PlaneTransform
    {
        private readonly double a;
        private readonly double b;
        private readonly double c;
        private readonly double d;
        private readonly double tx;
        private readonly double ty;

        private PlaneTransform(double a, double b, double c, double d, double tx, double ty)
        {
            this.a = a;
            this.b = b;
            this.c = c;
            this.d = d;
            this.tx = tx;
            this.ty = ty;
        }

        public static PlaneTransform Identity => new PlaneTransform(1, 0, 0, 1, 0, 0);

        // Block coordinates of one array cell to the insert's parent coordinates: subtract the block base point,
        // scale, rotate, then move to the insert point plus the cell's offset along the rotated row and column axes.
        public static PlaneTransform ForInsert(Insert insert, int row, int column)
        {
            double cos = Math.Cos(insert.Rotation);
            double sin = Math.Sin(insert.Rotation);
            double scaleX = insert.XScale;
            double scaleY = insert.YScale;
            double baseX = insert.Block.BlockEntity != null ? insert.Block.BlockEntity.BasePoint.X : 0;
            double baseY = insert.Block.BlockEntity != null ? insert.Block.BlockEntity.BasePoint.Y : 0;
            double offsetX = column * insert.ColumnSpacing;
            double offsetY = row * insert.RowSpacing;

            double a = cos * scaleX;
            double b = -sin * scaleY;
            double c = sin * scaleX;
            double d = cos * scaleY;
            double tx = insert.InsertPoint.X + cos * offsetX - sin * offsetY - (a * baseX + b * baseY);
            double ty = insert.InsertPoint.Y + sin * offsetX + cos * offsetY - (c * baseX + d * baseY);
            return new PlaneTransform(a, b, c, d, tx, ty);
        }

        // This transform applied after inner: points go through inner first.
        public PlaneTransform Then(PlaneTransform inner)
        {
            return new PlaneTransform(
                a * inner.a + b * inner.c,
                a * inner.b + b * inner.d,
                c * inner.a + d * inner.c,
                c * inner.b + d * inner.d,
                a * inner.tx + b * inner.ty + tx,
                c * inner.tx + d * inner.ty + ty);
        }

        public void Apply(double x, double y, out double resultX, out double resultY)
        {
            resultX = a * x + b * y + tx;
            resultY = c * x + d * y + ty;
        }
    }
}
