using System;
using System.Collections.Generic;
using System.IO;
using LH.Export;
using LH.Schema;

namespace LH.Web.Plan
{
    public sealed class SceneExportResult
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = string.Empty;
        public string Json { get; set; } = string.Empty;
        public List<string> Warnings { get; set; } = new List<string>();
        public List<string> Errors { get; set; } = new List<string>();
    }

    // The editor's export (LhSceneExporter.TryBuildExportJson) for a .lhscene without Unity: the work state and
    // the embedded catalog data (web/data/lh-catalog.json) become the snapshot the shared export rules read.
    public static class SceneExporter
    {
        public const string Legacy = "legacy";
        public const string Extended = "extended";

        private static LhWebCatalogData? catalog;

        public static LhWebCatalogData Catalog => catalog ??= LoadEmbeddedCatalog();

        private static LhDefectMaterialCodeList? defectCodes;

        // The LH defect code snapshot (npm run fetch:defects); an empty list when it is missing or unreadable.
        public static LhDefectMaterialCodeList DefectCodes => defectCodes ??= LoadEmbeddedDefectCodes();

        // mode is "legacy" (the mobile viewer format the editor exports by default) or "extended".
        public static SceneExportResult Export(string lhsceneText, string mode, bool useSceneDefaults = true)
        {
            if (string.IsNullOrWhiteSpace(lhsceneText))
            {
                return Fail("파일이 비어 있습니다.");
            }

            LhWorkStateDto? state;
            try
            {
                state = LhWorkStateJson.FromJson(lhsceneText.TrimStart('﻿'));
            }
            catch (Exception exception)
            {
                return Fail("작업 파일을 읽지 못했습니다: " + exception.Message);
            }

            if (state == null)
            {
                return Fail("작업 파일을 읽지 못했습니다.");
            }

            LhWorkStateExportResult snapshotResult = LhWorkStateExportSnapshotBuilder.Build(state, Catalog, useSceneDefaults);
            if (!snapshotResult.Ok)
            {
                return Fail("편집기가 불러올 수 없는 작업 파일입니다: " + snapshotResult.Error);
            }

            LhSceneExportSnapshot snapshot = snapshotResult.Snapshot;
            var result = new SceneExportResult();
            if (string.Equals(mode, Extended, StringComparison.Ordinal))
            {
                result.Json = LhJson.ToJson(LhSceneExportAssembler.Build(snapshot, LhExportRotationMath.Instance), false);
                result.Ok = true;
                return result;
            }

            if (!string.Equals(mode, Legacy, StringComparison.Ordinal))
            {
                return Fail("알 수 없는 export 형식입니다: " + mode);
            }

            result.Warnings.AddRange(LhSceneExportAssembler.CollectLegacyWarnings(snapshot));
            LhLegacySceneDto legacyScene = LhSceneExportAssembler.BuildLegacy(snapshot, LhExportRotationMath.Instance);
            LhSceneExportValidationResult validation = LhSceneExportValidator.ValidateLegacy(legacyScene);
            for (int i = 0; i < validation.Warnings.Count; i++)
            {
                result.Warnings.Add("LH legacy export validation warning: " + validation.Warnings[i]);
            }

            if (!validation.IsValid)
            {
                for (int i = 0; i < validation.Errors.Count; i++)
                {
                    result.Errors.Add("LH legacy export validation failed: " + validation.Errors[i]);
                }

                result.Error = "검증에 실패해 내보내지 않았습니다.";
                return result;
            }

            result.Json = LhJson.ToJson(legacyScene, false);
            result.Ok = true;
            return result;
        }

        private static LhWebCatalogData LoadEmbeddedCatalog()
        {
            using Stream? stream = typeof(SceneExporter).Assembly.GetManifestResourceStream("lh-catalog.json");
            if (stream == null)
            {
                throw new InvalidOperationException("The embedded catalog data lh-catalog.json is missing.");
            }

            using var reader = new StreamReader(stream);
            return LhJson.FromJson<LhWebCatalogData>(reader.ReadToEnd());
        }

        private static LhDefectMaterialCodeList LoadEmbeddedDefectCodes()
        {
            try
            {
                using Stream? stream = typeof(SceneExporter).Assembly.GetManifestResourceStream("lh-defect-codes.json");
                if (stream == null)
                {
                    return new LhDefectMaterialCodeList();
                }

                using var reader = new StreamReader(stream);
                LhDefectMaterialCodeList? codes = LhJson.FromJson<LhDefectMaterialCodeList>(reader.ReadToEnd());
                return codes?.mtrlList != null ? codes : new LhDefectMaterialCodeList();
            }
            catch (Exception)
            {
                return new LhDefectMaterialCodeList();
            }
        }

        private static SceneExportResult Fail(string error)
        {
            return new SceneExportResult { Ok = false, Error = error };
        }
    }
}
