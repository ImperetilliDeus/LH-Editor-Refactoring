using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using LH.Web.Plan;

namespace LH.Web.Interop
{
    // What the web page can call. Everything crosses the boundary as strings: the page passes file text and
    // gets JSON back, so no .NET object is held by JavaScript.
    [SupportedOSPlatform("browser")]
    public static partial class LhCoreExports
    {
        [JSExport]
        public static string CoreVersion()
        {
            return typeof(LhWorkStateDto).Assembly.GetName().Version?.ToString() ?? "0.0.0.0";
        }

        // Never throws: an unreadable file comes back as { ok: false, error }.
        [JSExport]
        public static string LoadPlan(string lhsceneText)
        {
            return FloorPlanJson.Serialize(FloorPlanBuilder.Load(lhsceneText));
        }

        // mode is "legacy" or "extended". Never throws: { ok, error, json, warnings, errors }.
        [JSExport]
        public static string ExportScene(string lhsceneText, string mode)
        {
            return FloorPlanJson.Serialize(SceneExporter.Export(lhsceneText, mode));
        }
    }
}
