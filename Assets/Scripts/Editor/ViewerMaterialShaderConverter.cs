using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

// The LH viewer renders with the Built-in pipeline, so URP/Lit materials copied from this
// project show up magenta there. This rewrites a material YAML to the Built-in Standard shader,
// keeping its colours and mapping the URP surface settings onto Standard's equivalents.
// Pure text processing so it can run without a Unity instance for the viewer project.
public static class ViewerMaterialShaderConverter
{
    public const string UrpLitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7";

    private const string UrpLitShaderReference = "{fileID: 4800000, guid: " + UrpLitShaderGuid + ", type: 3}";
    private const string StandardShaderReference = "{fileID: 46, guid: 0000000000000000f000000000000000, type: 0}";
    private const int TransparentRenderQueue = 3000;

    public static bool IsUrpLitMaterial(string materialText)
    {
        return materialText != null && materialText.Contains("m_Shader: " + UrpLitShaderReference);
    }

    public static string ConvertUrpLitToStandard(string materialText)
    {
        if (!IsUrpLitMaterial(materialText))
        {
            return materialText;
        }

        string newLine = materialText.Contains("\r\n") ? "\r\n" : "\n";
        string result = materialText.Replace("m_Shader: " + UrpLitShaderReference, "m_Shader: " + StandardShaderReference);

        string smoothness = ReadFloat(result, "_Smoothness");
        if (smoothness != null)
        {
            result = SetFloat(result, "_Glossiness", smoothness, newLine);
        }

        bool transparent = "1" == ReadFloat(result, "_Surface");
        bool premultiplied = "1" == ReadFloat(result, "_Blend");
        List<string> keywords = new List<string>();

        if (transparent)
        {
            // Standard modes: 2 = Fade (alpha blend), 3 = Transparent (premultiplied).
            result = SetFloat(result, "_Mode", premultiplied ? "3" : "2", newLine);
            result = SetFloat(result, "_SrcBlend", premultiplied ? "1" : "5", newLine);
            result = SetFloat(result, "_DstBlend", "10", newLine);
            result = SetFloat(result, "_ZWrite", "0", newLine);
            result = Regex.Replace(result, @"(?m)^(\s*m_CustomRenderQueue: )-?\d+", "${1}" + TransparentRenderQueue);
            result = Regex.Replace(result, @"(?m)^(\s*RenderType: )\w+", "${1}Transparent");
            keywords.Add(premultiplied ? "_ALPHAPREMULTIPLY_ON" : "_ALPHABLEND_ON");
        }
        else
        {
            result = SetFloat(result, "_Mode", "0", newLine);
            result = SetFloat(result, "_SrcBlend", "1", newLine);
            result = SetFloat(result, "_DstBlend", "0", newLine);
            result = SetFloat(result, "_ZWrite", "1", newLine);
        }

        if (HasTexture(result, "_BumpMap"))
        {
            keywords.Add("_NORMALMAP");
        }

        if (HasTexture(result, "_MetallicGlossMap"))
        {
            keywords.Add("_METALLICGLOSSMAP");
        }

        if (ReadValidKeywords(materialText).Contains("_EMISSION"))
        {
            keywords.Add("_EMISSION");
        }

        if ("1" == ReadFloat(result, "_SmoothnessTextureChannel"))
        {
            keywords.Add("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }

        keywords.Sort(System.StringComparer.Ordinal);
        return WriteValidKeywords(result, keywords, newLine);
    }

    private static string ReadFloat(string text, string name)
    {
        Match match = Regex.Match(text, @"(?m)^\s*- " + Regex.Escape(name) + @": (?<value>[-+0-9.eE]+)\s*$");
        return match.Success ? match.Groups["value"].Value : null;
    }

    private static string SetFloat(string text, string name, string value, string newLine)
    {
        Regex existing = new Regex(@"(?m)^(?<prefix>\s*- " + Regex.Escape(name) + @": )[-+0-9.eE]+(?=\s*$)");
        if (existing.IsMatch(text))
        {
            return existing.Replace(text, "${prefix}" + value, 1);
        }

        Match floats = Regex.Match(text, @"(?m)^(?<indent>\s*)m_Floats:\r?\n(?<item>\s*)- ");
        if (!floats.Success)
        {
            return text;
        }

        int insertAt = floats.Index + floats.Value.Length - floats.Groups["item"].Length - 2;
        string line = floats.Groups["item"].Value + "- " + name + ": " + value + newLine;
        return text.Insert(insertAt, line);
    }

    private static bool HasTexture(string text, string name)
    {
        Match match = Regex.Match(text, @"(?m)^\s*- " + Regex.Escape(name) + @":\s*\r?\n\s*m_Texture: \{fileID: (?<id>-?\d+)");
        return match.Success && "0" != match.Groups["id"].Value;
    }

    private static List<string> ReadValidKeywords(string text)
    {
        List<string> keywords = new List<string>();
        Match block = Regex.Match(text, @"(?m)^(?<indent>[ ]*)m_ValidKeywords:[ ]*\r?\n(?<items>(?:\k<indent>- [^\r\n]*\r?\n)*)");
        if (!block.Success)
        {
            return keywords;
        }

        foreach (Match item in Regex.Matches(block.Groups["items"].Value, @"- (?<keyword>[^\r\n]+)"))
        {
            keywords.Add(item.Groups["keyword"].Value.Trim());
        }

        return keywords;
    }

    private static string WriteValidKeywords(string text, List<string> keywords, string newLine)
    {
        Regex block = new Regex(@"(?m)^(?<indent>[ ]*)m_ValidKeywords:(?:[ ]*\[\])?[ ]*\r?\n(?:\k<indent>- [^\r\n]*\r?\n)*");
        Match match = block.Match(text);
        if (!match.Success)
        {
            return text;
        }

        string indent = match.Groups["indent"].Value;
        StringBuilder builder = new StringBuilder();
        if (keywords.Count == 0)
        {
            builder.Append(indent).Append("m_ValidKeywords: []").Append(newLine);
        }
        else
        {
            builder.Append(indent).Append("m_ValidKeywords:").Append(newLine);
            foreach (string keyword in keywords)
            {
                builder.Append(indent).Append("- ").Append(keyword).Append(newLine);
            }
        }

        return text.Substring(0, match.Index) + builder + text.Substring(match.Index + match.Length);
    }
}
