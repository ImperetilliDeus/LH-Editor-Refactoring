using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

internal sealed class DwgWallImportProcessingService
{
    public bool TryResolveImportPath(string path, DwgWallImporter importer, out string resolvedPath)
    {
        resolvedPath = string.Empty;

        if (string.IsNullOrWhiteSpace(path))
        {
            Debug.LogError("[DwgWallImporter] File path is empty or invalid.", importer);
            return false;
        }

        resolvedPath = CadWallImportService.ResolveFilePath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
        {
            Debug.LogError($"[{nameof(DwgWallImporter)}] CAD file not found: {path}", importer);
            return false;
        }

        return true;
    }

    public bool TryParse(
        string resolvedPath,
        CadWallImportSettings settings,
        DwgWallImporter importer,
        out CadWallImportParseResult parseResult)
    {
        parseResult = null;
        try
        {
            Debug.Log("[2/6] Reading CAD file...", importer);
            parseResult = CadWallImportService.Parse(resolvedPath, settings);
            Debug.Log($"[3/6] CAD file read succeeded. Layer count: {parseResult.AvailableLayers.Count}", importer);
            return parseResult != null;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[DwgWallImporter] Failed to read CAD file.\nReason: {ex.Message}\nStack: {ex.StackTrace}", importer);
            return false;
        }
    }

    public void PopulateSegmentsAndWarnings(
        CadWallImportParseResult parseResult,
        List<CadWallSegment> segments,
        List<string> warnings)
    {
        segments.Clear();
        warnings.Clear();
        if (parseResult == null)
        {
            return;
        }

        segments.AddRange(parseResult.Segments);
        warnings.AddRange(parseResult.Warnings);
    }

    public void CenterSegmentsAtOrigin(
        List<CadWallSegment> segmentDefinitions,
        float drawingPlaneY,
        Vector3 importOffset)
    {
        CadWallSegments.CenterAtOrigin(segmentDefinitions, drawingPlaneY, importOffset);
    }

    public string BuildAvailableLayerDebugInfo(IReadOnlyList<string> availableLayers)
    {
        StringBuilder debugInfo = new StringBuilder();
        debugInfo.AppendLine("=== Layers found in CAD document ===");
        if (availableLayers != null)
        {
            for (int i = 0; i < availableLayers.Count; i++)
            {
                debugInfo.AppendLine($"- {availableLayers[i]}");
            }
        }

        debugInfo.AppendLine("=========================================");
        return debugInfo.ToString();
    }
}
