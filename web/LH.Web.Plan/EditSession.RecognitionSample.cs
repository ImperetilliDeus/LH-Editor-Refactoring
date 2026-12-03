using System;

namespace LH.Web.Plan
{
    // Keeps what the last applied wall recognition used and made, so that after the person has corrected the plan
    // both can be written out together as a RecognitionSample. Opening or starting a document, or importing a
    // drawing, forgets it.
    public sealed partial class EditSession
    {
        private byte[]? rasterGray;
        private int rasterGrayWidth;
        private int rasterGrayHeight;
        private PlanRasterRequest? rasterRequest;
        private AppliedRecognition? appliedRecognition;

        public bool HasRecognitionSample => appliedRecognition != null;

        // The sample with the document as it is now as the answer, or null with the reason.
        public RecognitionSample? ExportRecognitionSample(string name, string note, out string error)
        {
            if (appliedRecognition == null)
            {
                error = "내보낼 인식 결과가 없습니다. 도면 그림에서 벽 자동 인식을 적용한 뒤 결과를 고치고 내보내세요.";
                return null;
            }

            string? answer = Save(out error);
            if (answer == null)
            {
                return null;
            }

            return new RecognitionSample
            {
                Name = name ?? string.Empty,
                Note = note ?? string.Empty,
                CreatedAt = DateTime.UtcNow.ToString("o"),
                Request = appliedRecognition.Request,
                CreateRooms = appliedRecognition.CreateRooms,
                Width = appliedRecognition.Width,
                Height = appliedRecognition.Height,
                LuminanceGzipBase64 = RecognitionSample.PackLuminance(appliedRecognition.Gray),
                Recognized = appliedRecognition.Recognized,
                Answer = answer,
            };
        }

        private void RememberRasterInput(byte[] gray, int width, int height, PlanRasterRequest request)
        {
            rasterGray = gray;
            rasterGrayWidth = width;
            rasterGrayHeight = height;
            rasterRequest = request;
        }

        // Called once the recognised walls (and rooms) are in the document.
        private void RememberAppliedRecognition(bool createRooms)
        {
            string? recognized = Save(out _);
            appliedRecognition = rasterGray == null || rasterRequest == null || recognized == null
                ? null
                : new AppliedRecognition(rasterGray, rasterGrayWidth, rasterGrayHeight, rasterRequest, createRooms, recognized);
        }

        private void ForgetRecognitionInput()
        {
            rasterGray = null;
            rasterRequest = null;
        }

        private sealed class AppliedRecognition
        {
            public AppliedRecognition(byte[] gray, int width, int height, PlanRasterRequest request, bool createRooms, string recognized)
            {
                Gray = gray;
                Width = width;
                Height = height;
                Request = request;
                CreateRooms = createRooms;
                Recognized = recognized;
            }

            public byte[] Gray { get; }
            public int Width { get; }
            public int Height { get; }
            public PlanRasterRequest Request { get; }
            public bool CreateRooms { get; }
            public string Recognized { get; }
        }
    }
}
