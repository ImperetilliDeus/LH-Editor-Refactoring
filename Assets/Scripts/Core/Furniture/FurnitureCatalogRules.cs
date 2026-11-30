using System;

// Rules for furniture catalog codes and scale.
public static class FurnitureCatalogRules
{
    public const float DefaultScaleMultiplier = 0.1f;

    public static float ResolveScale(float scaleMultiplier)
    {
        return scaleMultiplier > 0f ? scaleMultiplier : DefaultScaleMultiplier;
    }

    // A blank export code falls back to the catalog code.
    public static string ResolveExportCode(string exportCode, string catalogCode)
    {
        return string.IsNullOrWhiteSpace(exportCode) ? catalogCode : exportCode;
    }

    // Key for per-item state: the first non-blank of code, export code and native code, else the fallback name.
    public static string ItemKey(string code, string exportCode, string nativeCode, string fallbackName)
    {
        if (!string.IsNullOrWhiteSpace(code))
        {
            return code;
        }

        if (!string.IsNullOrWhiteSpace(exportCode))
        {
            return exportCode;
        }

        if (!string.IsNullOrWhiteSpace(nativeCode))
        {
            return nativeCode;
        }

        return fallbackName ?? string.Empty;
    }

    // Both codes non-blank and ordinally equal.
    public static bool MatchesCode(string left, string right)
    {
        return !string.IsNullOrWhiteSpace(left) &&
               !string.IsNullOrWhiteSpace(right) &&
               string.Equals(left, right, StringComparison.Ordinal);
    }
}
