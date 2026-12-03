using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // Walls recognised from a calibrated drawing picture (RasterWallRecognizer), with doors and windows in the gaps
    // the walls were bridged across. Recognition only fills a preview kept here; applying it clears the walls and
    // rooms (furniture stays), as the DWG/DXF import does, and lays the walls where the overlay shows the picture, so
    // the picture stays under them for checking.
    public sealed partial class EditSession
    {
        // Shares of the remaining dark ink no wall covers above this are reported.
        private const float UnrecognizedWarningShare = 0.03f;
        // Bridged gaps narrower than this are not doors or windows.
        private const float MinimumOpeningMm = 400f;
        // How far past the wall face a gap's two sides are looked at to tell an outside wall: 0.3 m.
        private const float OutsideProbeDistance = 3f;
        // The catalog models recognised doors and windows get (여닫이문, 현관문, 창문, 창호); the first of the type
        // when one is missing. A balcony window stands on the floor and is 2.1 m high.
        private const string RecognizedDoorTypeKey = "F001";
        private const string RecognizedEntranceDoorTypeKey = "E003";
        private const string RecognizedWindowTypeKey = "W001";
        private const string RecognizedBalconyWindowTypeKey = "S003";
        private const float BalconyWindowHeight = 21f;

        private DrawingOverlayDocument? rasterOverlay;
        private List<PlanRasterWall>? rasterWalls;
        private List<PlanRasterOpening>? rasterOpenings;

        // gray holds width x height luminance bytes of the picture, possibly scaled down from the calibrated
        // picture's request.PixelWidth x request.PixelHeight.
        public RasterRecognizeOutcome RasterRecognize(byte[] gray, int width, int height, PlanRasterRequest request)
        {
            RasterClose();
            var outcome = new RasterRecognizeOutcome();
            if (gray == null || request == null || width <= 0 || height <= 0 || gray.Length < width * height
                || request.PixelWidth <= 0 || request.PixelHeight <= 0)
            {
                outcome.Error = "그림을 읽지 못했습니다. 도면 그림을 다시 불러오세요.";
                return outcome;
            }

            DrawingOverlayDocument overlay = OverlayDocument(request.PixelWidth, request.PixelHeight, request.Ax, request.Ay, request.Bx, request.By, request.RealDistanceMm, request.RotationDeg);
            if (!DrawingOverlayCalibrationService.TrySolve(overlay, out DrawingOverlayTransform solved))
            {
                outcome.Error = "도면 그림 보정이 끝나지 않았습니다. 두 기준점과 실제 거리를 먼저 정하세요.";
                return outcome;
            }

            if (!(request.MinThicknessMm > 0f) || request.MaxThicknessMm < request.MinThicknessMm || request.MinLengthMm < 0f || request.MaxGapMm < 0f)
            {
                outcome.Error = "최소 벽 두께는 0보다 크고 최대 벽 두께보다 작아야 하며, 길이와 틈 폭은 0 이상이어야 합니다.";
                return outcome;
            }

            overlay.solved = solved;
            float sampleScale = (float)width / request.PixelWidth;
            float mmPerSample = solved.mmPerPixel / sampleScale;
            var settings = new RasterWallRecognitionSettings
            {
                darkThreshold = Mathf.Clamp(request.DarkThreshold, 0, 255),
                minThicknessPx = Mathf.Max(1, Mathf.RoundToInt(request.MinThicknessMm / mmPerSample)),
                maxThicknessPx = Mathf.Max(1, Mathf.RoundToInt(request.MaxThicknessMm / mmPerSample)),
                minLengthPx = request.MinLengthMm / mmPerSample,
                bridgeGaps = request.BridgeGaps,
                maxGapPx = request.MaxGapMm / mmPerSample,
                minOpeningPx = MinimumOpeningMm / mmPerSample,
                maxEndGapPx = request.PlaceOpenings && request.BridgeGaps ? RasterWallRecognizer.MaxDoorWidthMm / mmPerSample : 0f,
            };

            RasterWallRecognitionResult recognized = RasterWallRecognizer.Recognize(gray, width, height, settings);
            var walls = new List<PlanRasterWall>();
            foreach (RasterWallSegment segment in recognized.Segments)
            {
                walls.Add(new PlanRasterWall
                {
                    Ax = segment.Start.x / sampleScale,
                    Ay = segment.Start.y / sampleScale,
                    Bx = segment.End.x / sampleScale,
                    By = segment.End.y / sampleScale,
                    ThicknessPx = segment.ThicknessPx / sampleScale,
                    ThicknessMm = RoundedThickness(segment.ThicknessPx / sampleScale * solved.unitPerPixel) * MillimetersPerUnit,
                });
            }

            if (recognized.UnrecognizedShare > UnrecognizedWarningShare)
            {
                outcome.Warnings.Add($"어두운 영역의 {recognized.UnrecognizedShare * 100f:0}%를 벽으로 읽지 못했습니다. 사선 벽, 아주 두꺼운 벽, 어두운 가구일 수 있습니다. 어두움 기준이나 최대 벽 두께를 바꿔 보세요.");
            }

            List<PlanRasterOpening> openings = request.PlaceOpenings
                ? RecognizedOpenings(recognized, walls, sampleScale, overlay)
                : new List<PlanRasterOpening>();
            rasterOverlay = overlay;
            rasterWalls = walls;
            rasterOpenings = openings;
            RememberRasterInput(gray, width, height, request);
            outcome.Ok = true;
            outcome.Walls = walls;
            outcome.Openings = openings;
            return outcome;
        }

        public bool HasRasterWalls => rasterWalls != null;

        // Replaces the walls and rooms with the recognised walls and their doors and windows, and with createRooms
        // adds a room for every area they close off. Nothing changes when there is nothing to apply.
        public RasterApplyOutcome RasterApply(bool createRooms = false)
        {
            var outcome = new RasterApplyOutcome();
            if (rasterWalls == null || rasterOverlay == null)
            {
                outcome.Error = "적용할 인식 결과가 없습니다. 다시 인식하세요.";
                return outcome;
            }

            if (rasterWalls.Count == 0)
            {
                outcome.Error = "찾은 벽이 없습니다. 설정을 바꿔 다시 인식하세요.";
                return outcome;
            }

            Select(-1);
            SelectRoom(-1);
            document.walls.Clear();
            document.rooms.Clear();
            ForgetRemovedRooms();
            var added = new LhWorkWallDto?[rasterWalls.Count];
            for (int i = 0; i < rasterWalls.Count; i++)
            {
                PlanRasterWall wall = rasterWalls[i];
                Vector3 start = PixelToWorld(wall.Ax, wall.Ay, rasterOverlay);
                Vector3 end = PixelToWorld(wall.Bx, wall.By, rasterOverlay);
                if (AddWall(start, end, RoundedThickness(wall.ThicknessPx * rasterOverlay.solved.unitPerPixel)))
                {
                    added[i] = document.walls[document.walls.Count - 1];
                    outcome.WallCount++;
                }
            }

            foreach (PlanRasterOpening opening in rasterOpenings ?? new List<PlanRasterOpening>())
            {
                LhWorkWallDto? wall = opening.WallIndex >= 0 && opening.WallIndex < added.Length ? added[opening.WallIndex] : null;
                if (wall != null && AddRecognizedOpening(wall, opening, rasterOverlay))
                {
                    if (opening.IsWindow)
                    {
                        outcome.WindowCount++;
                    }
                    else
                    {
                        outcome.DoorCount++;
                    }
                }
            }

            if (createRooms)
            {
                outcome.RoomCount = AutoCreateRooms().CreatedCount;
            }

            RememberAppliedRecognition(createRooms);
            RasterClose();

            outcome.Ok = true;
            return outcome;
        }

        public void RasterClose()
        {
            rasterOverlay = null;
            rasterWalls = null;
            rasterOpenings = null;
            ForgetRecognitionInput();
        }

        // The doors and windows for the gaps the recognised walls were bridged across. A gap with the outside on one
        // side (no closed area there, see RoomAutoDetect) is in an outside wall; RasterWallRecognizer.ClassifyOpening
        // decides the rest, and open passages are left out.
        private static List<PlanRasterOpening> RecognizedOpenings(RasterWallRecognitionResult recognized, List<PlanRasterWall> walls, float sampleScale, DrawingOverlayDocument overlay)
        {
            var openings = new List<PlanRasterOpening>();
            if (recognized.Openings.Count == 0)
            {
                return openings;
            }

            var autoWalls = new List<RoomAutoWall>(walls.Count);
            foreach (PlanRasterWall wall in walls)
            {
                autoWalls.Add(new RoomAutoWall { Start = PixelToWorld(wall.Ax, wall.Ay, overlay), End = PixelToWorld(wall.Bx, wall.By, overlay) });
            }

            List<List<Vector3>> areas = RoomAutoDetect.FindEnclosedOutlines(autoWalls, AutoRoomMinimumArea, AutoRoomClosureWidth);
            foreach (RasterWallOpening found in recognized.Openings)
            {
                if (found.WallIndex < 0 || found.WallIndex >= walls.Count)
                {
                    continue;
                }

                var opening = new PlanRasterOpening
                {
                    WallIndex = found.WallIndex,
                    Ax = found.Start.x / sampleScale,
                    Ay = found.Start.y / sampleScale,
                    Bx = found.End.x / sampleScale,
                    By = found.End.y / sampleScale,
                };
                // The two sides are probed across the wall in the picture (before: smaller cross coordinate), so
                // each matches its SideInk.
                bool horizontal = Mathf.Abs(found.End.x - found.Start.x) >= Mathf.Abs(found.End.y - found.Start.y);
                float reach = walls[found.WallIndex].ThicknessPx * 0.5f + OutsideProbeDistance / overlay.solved.unitPerPixel;
                float middleX = (opening.Ax + opening.Bx) * 0.5f;
                float middleY = (opening.Ay + opening.By) * 0.5f;
                bool outsideBefore = !InsideAny(PixelToWorld(middleX - (horizontal ? 0f : reach), middleY - (horizontal ? reach : 0f), overlay), areas);
                bool outsideAfter = !InsideAny(PixelToWorld(middleX + (horizontal ? 0f : reach), middleY + (horizontal ? reach : 0f), overlay), areas);
                float outsideInk = outsideBefore ? found.InkBefore : outsideAfter ? found.InkAfter : 0f;
                opening.WidthMm = FlatLength(PixelToWorld(opening.Ax, opening.Ay, overlay), PixelToWorld(opening.Bx, opening.By, overlay)) * MillimetersPerUnit;
                RasterOpeningKind kind = RasterWallRecognizer.ClassifyOpening(outsideBefore || outsideAfter, found.AtWallEnd, outsideInk, opening.WidthMm, found.FrameContrast);
                if (kind != RasterOpeningKind.None)
                {
                    opening.Kind = kind.ToString();
                    openings.Add(opening);
                }
            }

            return openings;
        }

        private static bool InsideAny(Vector3 point, List<List<Vector3>> areas)
        {
            foreach (List<Vector3> area in areas)
            {
                if (PolygonXZ.ContainsPoint(point, area))
                {
                    return true;
                }
            }

            return false;
        }

        // A door or window of the recognised model over the gap's stretch of the wall, kept clear of the openings
        // already on it.
        private bool AddRecognizedOpening(LhWorkWallDto wall, PlanRasterOpening recognized, DrawingOverlayDocument overlay)
        {
            OpeningPlacementType type = recognized.IsWindow ? OpeningPlacementType.Window : OpeningPlacementType.Door;
            bool balcony = string.Equals(recognized.Kind, nameof(RasterOpeningKind.BalconyWindow), StringComparison.Ordinal);
            string typeKey = RecognizedTypeKey(type, PreferredTypeKey(recognized.Kind));
            OpeningEditDefaults defaults = catalog.openingDefaults.ToEditDefaults();
            if (balcony)
            {
                defaults.WindowHeight = BalconyWindowHeight;
                defaults.WindowBottomOffset = 0f;
            }

            Vector3 start = PixelToWorld(recognized.Ax, recognized.Ay, overlay);
            Vector3 end = PixelToWorld(recognized.Bx, recognized.By, overlay);
            OpeningContainerData container = ToContainer(wall);
            List<OpeningData> openings = SortedOpenings(wall);
            if (!OpeningEditRules.TryCreateAt(
                    container,
                    openings,
                    type,
                    typeKey,
                    SizeDefinition(type, typeKey),
                    defaults,
                    OpeningEditRules.ProjectCenterDistance(container, (start + end) * 0.5f),
                    FlatLength(start, end),
                    out OpeningData opening))
            {
                return false;
            }

            openings.Add(opening);
            WriteOpenings(wall, openings, -1);
            return true;
        }

        private static string PreferredTypeKey(string kind)
        {
            switch (kind)
            {
                case nameof(RasterOpeningKind.EntranceDoor):
                    return RecognizedEntranceDoorTypeKey;
                case nameof(RasterOpeningKind.Window):
                    return RecognizedWindowTypeKey;
                case nameof(RasterOpeningKind.BalconyWindow):
                    return RecognizedBalconyWindowTypeKey;
                default:
                    return RecognizedDoorTypeKey;
            }
        }

        private string RecognizedTypeKey(OpeningPlacementType type, string preferred)
        {
            if (catalog.TryFindOpeningType(type, preferred, out _))
            {
                return preferred;
            }

            foreach (LhWebOpeningType entry in catalog.openingTypes ?? new List<LhWebOpeningType>())
            {
                if (entry != null && entry.Type == type && !string.IsNullOrWhiteSpace(entry.typeKey))
                {
                    return entry.typeKey;
                }
            }

            return preferred;
        }

        // The overlay calibration the page solves with EditSolveOverlay: two picked pixels, their real distance and
        // the fine rotation, with the picture centre on the world origin.
        internal static DrawingOverlayDocument OverlayDocument(int pixelWidth, int pixelHeight, double ax, double ay, double bx, double by, double realDistanceMm, double manualRotationDeg)
        {
            var overlay = new DrawingOverlayDocument();
            overlay.source.pixelWidth = pixelWidth;
            overlay.source.pixelHeight = pixelHeight;
            overlay.calibration.anchorPixelA = new Vector2((float)ax, (float)ay);
            overlay.calibration.anchorPixelB = new Vector2((float)bx, (float)by);
            overlay.calibration.hasAnchorA = true;
            overlay.calibration.hasAnchorB = true;
            overlay.calibration.realDistanceMm = (float)realDistanceMm;
            overlay.calibration.manualRotationOffsetDeg = (float)manualRotationDeg;
            return overlay;
        }

        private static Vector3 PixelToWorld(float x, float y, DrawingOverlayDocument overlay)
        {
            Vector2 world = DrawingOverlayCalibrationService.PixelToWorldXZ(new Vector2(x, y), overlay);
            return new Vector3(world.x, PlaneY, world.y);
        }

        // World units rounded to 10 mm, never below 50 mm.
        private static float RoundedThickness(float units)
        {
            return Mathf.Max(0.5f, (float)Math.Round(units * 10f) / 10f);
        }
    }

    // The recognition settings, in millimetres except the luminance threshold; new ones hold the dialog's defaults.
    public class PlanRasterSettings
    {
        public int DarkThreshold { get; set; } = 50;
        public float MinThicknessMm { get; set; } = 80f;
        public float MaxThicknessMm { get; set; } = 600f;
        public float MinLengthMm { get; set; } = 150f;
        public bool BridgeGaps { get; set; } = true;
        public float MaxGapMm { get; set; } = 4000f;
        // Doors and windows in the bridged gaps.
        public bool PlaceOpenings { get; set; } = true;
    }

    // What the recognition dialog sends: the calibration (as for EditSolveOverlay, in the calibrated picture's
    // pixels) and the settings.
    public sealed class PlanRasterRequest : PlanRasterSettings
    {
        public int PixelWidth { get; set; }
        public int PixelHeight { get; set; }
        public double Ax { get; set; }
        public double Ay { get; set; }
        public double Bx { get; set; }
        public double By { get; set; }
        public double RealDistanceMm { get; set; }
        public double RotationDeg { get; set; }
    }

    // A recognised wall in the calibrated picture's pixels (top left origin), with the thickness it will get.
    public sealed class PlanRasterWall
    {
        public float Ax { get; set; }
        public float Ay { get; set; }
        public float Bx { get; set; }
        public float By { get; set; }
        public float ThicknessPx { get; set; }
        public float ThicknessMm { get; set; }
    }

    // A door or window found in a recognised wall's gap, in the calibrated picture's pixels on the wall's centre
    // line. Kind is a RasterOpeningKind name: "Door", "EntranceDoor", "Window" or "BalconyWindow".
    public sealed class PlanRasterOpening
    {
        public int WallIndex { get; set; }
        public string Kind { get; set; } = string.Empty;
        public float Ax { get; set; }
        public float Ay { get; set; }
        public float Bx { get; set; }
        public float By { get; set; }
        public float WidthMm { get; set; }

        [System.Text.Json.Serialization.JsonIgnore]
        public bool IsWindow => string.Equals(Kind, nameof(RasterOpeningKind.Window), StringComparison.Ordinal)
            || string.Equals(Kind, nameof(RasterOpeningKind.BalconyWindow), StringComparison.Ordinal);
    }

    public sealed class RasterRecognizeOutcome
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = string.Empty;
        public List<PlanRasterWall> Walls { get; set; } = new List<PlanRasterWall>();
        public List<PlanRasterOpening> Openings { get; set; } = new List<PlanRasterOpening>();
        public List<string> Warnings { get; } = new List<string>();
    }

    public sealed class RasterApplyOutcome
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = string.Empty;
        public int WallCount { get; set; }
        public int DoorCount { get; set; }
        public int WindowCount { get; set; }
        public int RoomCount { get; set; }
    }
}
