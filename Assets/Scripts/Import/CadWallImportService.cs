using System;
using System.Collections.Generic;
using System.IO;

// Opens CAD files for CadWallParser, which reads drawings from streams.
public static class CadWallImportService
{
    public static string ResolveFilePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));
    }

    public static bool ShouldImportLayerByDefault(string layerName, CadWallImportSettings settings)
    {
        return CadWallParser.ShouldImportLayerByDefault(layerName, settings);
    }

    public static List<string> LoadAvailableLayers(string path)
    {
        string resolvedPath = ResolveFilePath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
        {
            return new List<string>();
        }

        CadDrawingFormat format = GetFormat(resolvedPath);
        using (FileStream stream = File.OpenRead(resolvedPath))
        {
            return CadWallParser.LoadAvailableLayers(stream, format);
        }
    }

    public static CadWallImportParseResult Parse(string path, CadWallImportSettings settings)
    {
        if (settings == null)
        {
            throw new ArgumentNullException(nameof(settings));
        }

        string resolvedPath = ResolveFilePath(path);
        if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
        {
            throw new FileNotFoundException("CAD file not found.", path);
        }

        CadDrawingFormat format = GetFormat(resolvedPath);
        CadWallImportParseResult result;
        using (FileStream stream = File.OpenRead(resolvedPath))
        {
            result = CadWallParser.Parse(stream, format, settings);
        }

        result.ResolvedPath = resolvedPath;
        return result;
    }

    private static CadDrawingFormat GetFormat(string path)
    {
        string extension = Path.GetExtension(path);
        if (!CadWallParser.TryGetFormat(extension, out CadDrawingFormat format))
        {
            throw new NotSupportedException($"Unsupported CAD extension '{extension}'. Only .dwg and .dxf are supported.");
        }

        return format;
    }
}
