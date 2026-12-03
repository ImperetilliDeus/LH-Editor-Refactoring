using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace LH.Web.Plan
{
    // One floor plan for measuring the wall recognition: the picture's luminance exactly as it was recognised, the
    // calibration and settings, what recognition made (Recognized) and the document after a person corrected it
    // (Answer), both as .lhscene text. The page writes it as a .lhsample.json file; LH.Web.Bench scores folders of them.
    public sealed class RecognitionSample
    {
        public const int CurrentVersion = 1;

        public int Version { get; set; } = CurrentVersion;
        // The drawing picture's file name.
        public string Name { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        // UTC, ISO 8601.
        public string CreatedAt { get; set; } = string.Empty;
        public PlanRasterRequest Request { get; set; } = new PlanRasterRequest();
        public bool CreateRooms { get; set; }
        // The luminance bytes (Width x Height, possibly scaled down from Request.PixelWidth x PixelHeight), gzipped.
        public int Width { get; set; }
        public int Height { get; set; }
        public string LuminanceGzipBase64 { get; set; } = string.Empty;
        public string Recognized { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;

        public byte[] Luminance()
        {
            using var packed = new MemoryStream(Convert.FromBase64String(LuminanceGzipBase64 ?? string.Empty));
            using var gzip = new GZipStream(packed, CompressionMode.Decompress);
            using var bytes = new MemoryStream();
            gzip.CopyTo(bytes);
            return bytes.ToArray();
        }

        public static string PackLuminance(byte[] gray)
        {
            using var packed = new MemoryStream();
            using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, true))
            {
                gzip.Write(gray, 0, gray.Length);
            }

            return Convert.ToBase64String(packed.ToArray());
        }

        public string ToJson()
        {
            return JsonSerializer.Serialize(this, FloorPlanJsonContext.Default.RecognitionSample);
        }

        // Null when the text is not a sample.
        public static RecognitionSample? FromJson(string json)
        {
            try
            {
                return JsonSerializer.Deserialize(json, FloorPlanJsonContext.Default.RecognitionSample);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
