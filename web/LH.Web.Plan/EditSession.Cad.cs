using System;
using System.Collections.Generic;
using System.IO;
using ACadSharp;

namespace LH.Web.Plan
{
    // DWG/DXF import, as the editor's DwgWallImporter does it: the drawing's layers are listed with the editor's
    // default ticks, then the ticked layers' lines become walls (one wall per line) after the existing walls and
    // rooms are cleared; furniture stays. The drawing is read once and kept until it is imported or closed, where the
    // editor reads the file again on import.
    public sealed partial class EditSession
    {
        private CadDocument? cadDocument;

        // The drawing's layers with the editor's default ticks; an empty list and the reason when it cannot be read.
        public List<PlanCadLayer> CadOpen(Stream stream, string extension, out string error)
        {
            cadDocument = null;
            error = string.Empty;
            var layers = new List<PlanCadLayer>();
            if (!CadWallParser.TryGetFormat(extension, out CadDrawingFormat format))
            {
                error = "DWG 또는 DXF 파일만 가져올 수 있습니다.";
                return layers;
            }

            try
            {
                cadDocument = CadWallParser.Read(stream, format);
            }
            catch (Exception exception)
            {
                error = "도면을 읽지 못했습니다: " + exception.Message;
                return layers;
            }

            CadWallImportSettings settings = CadDefaults.ToSettings(CadDefaults.cadUnitToWorldScale, Array.Empty<string>());
            foreach (string layer in CadWallParser.CollectAvailableLayers(cadDocument))
            {
                layers.Add(new PlanCadLayer { Name = layer, Ticked = CadWallParser.ShouldImportLayerByDefault(layer, settings) });
            }

            return layers;
        }

        public bool HasCadDrawing => cadDocument != null;

        // Walls from the ticked layers' lines (DwgWallImporter.ImportFromPath and DwgWallImportSceneApplier.Apply).
        // Nothing changes when the scale or the layers are refused or no line is left.
        public CadImportOutcome CadImport(float cadUnitToWorldScale, IReadOnlyList<string> layers)
        {
            var outcome = new CadImportOutcome();
            if (cadDocument == null)
            {
                outcome.Error = "가져올 도면이 없습니다. 파일을 다시 고르세요.";
                return outcome;
            }

            if (!(cadUnitToWorldScale > 0f) || float.IsInfinity(cadUnitToWorldScale))
            {
                outcome.Error = "CAD 축척은 0보다 큰 숫자여야 합니다.";
                return outcome;
            }

            if (layers == null || layers.Count == 0)
            {
                outcome.Error = "가져올 레이어를 하나 이상 고르세요.";
                return outcome;
            }

            var included = new string[layers.Count];
            for (int i = 0; i < layers.Count; i++)
            {
                included[i] = layers[i];
            }

            CadWallImportSettings settings = CadDefaults.ToSettings(cadUnitToWorldScale, included);
            CadWallImportParseResult parsed = CadWallParser.Parse(cadDocument, settings);
            outcome.Warnings.AddRange(parsed.Warnings);
            if (CadDefaults.autoCenterImportAtOrigin)
            {
                CadWallSegments.CenterAtOrigin(parsed.Segments, settings.DrawingPlaneY, settings.ImportOffset);
            }

            if (parsed.Segments.Count == 0)
            {
                outcome.Error = "고른 레이어에 가져올 선이 없습니다.";
                return outcome;
            }

            Select(-1);
            SelectRoom(-1);
            appliedRecognition = null;
            document.walls.Clear();
            document.rooms.Clear();
            ForgetRemovedRooms();
            foreach (CadWallSegment segment in parsed.Segments)
            {
                if (AddWall(segment.Start, segment.End))
                {
                    outcome.WallCount++;
                }
                else
                {
                    outcome.SkippedCount++;
                }
            }

            outcome.Ok = true;
            cadDocument = null;
            return outcome;
        }

        public void CadClose()
        {
            cadDocument = null;
        }

        public LhWebCadImportDefaults CadDefaults => catalog.cadImportDefaults ?? new LhWebCadImportDefaults();
    }

    // A layer of the drawing being imported, and whether the import dialog starts with it ticked.
    public sealed class PlanCadLayer
    {
        public string Name { get; set; } = string.Empty;
        public bool Ticked { get; set; }
    }

    public sealed class CadImportOutcome
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = string.Empty;
        public int WallCount { get; set; }
        // Lines too short to become a wall.
        public int SkippedCount { get; set; }
        public List<string> Warnings { get; } = new List<string>();
    }
}
