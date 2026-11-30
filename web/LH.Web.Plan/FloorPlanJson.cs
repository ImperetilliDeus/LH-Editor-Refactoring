using System.Text.Json;
using System.Text.Json.Serialization;

namespace LH.Web.Plan
{
    // Source-generated, so the trimmed browser build keeps every property it writes.
    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(PlanLoadResult))]
    internal sealed partial class FloorPlanJsonContext : JsonSerializerContext
    {
    }

    public static class FloorPlanJson
    {
        public static string Serialize(PlanLoadResult result)
        {
            return JsonSerializer.Serialize(result, FloorPlanJsonContext.Default.PlanLoadResult);
        }
    }
}
