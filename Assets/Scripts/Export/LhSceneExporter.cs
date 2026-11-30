using System.IO;
using System.Collections.Generic;
using LH.Schema;
using UnityEngine;
using UnityEngine.UI;

namespace LH.Export
{
    public class LhSceneExporter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform wallRoot;
        [SerializeField] private RoomManager roomManager;
        [SerializeField] private Button exportButton;

        [Header("Export")]
        [SerializeField] private string exportFilePath = "Exports/lh_scene.json";
        [SerializeField] private string defaultFileName = "lh_scene";
        [SerializeField] private Vector3 startPoint = Vector3.zero;
        [SerializeField] private bool prettyPrint = true;
        [SerializeField] private LhSceneExportBuilder.ExportMode exportMode = LhSceneExportBuilder.ExportMode.LegacyExact;

        private void Awake()
        {
            ResolveReferences();
            BindEvents();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        public void ExportToConfiguredPath()
        {
            string resolvedPath = ResolveExportPath();
            ExportToPath(resolvedPath);
        }

        public void OpenSaveDialogAndExport()
        {
            string path = ShowSaveFileDialog();
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            ExportToPath(path);
        }

        public void ExportToPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                Debug.LogWarning("LH export skipped: path is empty.");
                return;
            }

            var warnings = new List<string>();
            var errors = new List<string>();
            bool built = TryBuildExportJson(wallRoot, roomManager, startPoint, exportMode, prettyPrint, warnings, errors, out string json);
            for (int i = 0; i < warnings.Count; i++)
            {
                Debug.LogWarning(warnings[i], this);
            }

            for (int i = 0; i < errors.Count; i++)
            {
                Debug.LogError(errors[i], this);
            }

            if (!built)
            {
                return;
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (FileStream stream = File.Create(path))
            {
                LhJsonText.Write(stream, json);
            }
            Debug.Log($"LH scene exported: {path}");
        }

        // Builds the export JSON from the scene without touching the file system. Warnings and errors are
        // appended in the order they used to be logged; on a failed legacy validation json is null.
        public static bool TryBuildExportJson(
            Transform wallRoot,
            RoomManager roomManager,
            Vector3 startPoint,
            LhSceneExportBuilder.ExportMode exportMode,
            bool prettyPrint,
            List<string> warnings,
            List<string> errors,
            out string json)
        {
            json = null;
            CollectExportScene(wallRoot, roomManager, out List<Wall> walls, out Room[] rooms);
            object sceneDto;
            if (exportMode == LhSceneExportBuilder.ExportMode.LegacyExact)
            {
                warnings?.AddRange(LhSceneExportBuilder.CollectLegacyWarnings(walls));
                LhLegacySceneDto legacyScene = LhSceneExportBuilder.BuildLegacy(startPoint, walls, rooms);
                LhSceneExportValidationResult validation = LhSceneExportValidator.ValidateLegacy(legacyScene);
                for (int i = 0; i < validation.Warnings.Count; i++)
                {
                    warnings?.Add($"LH legacy export validation warning: {validation.Warnings[i]}");
                }

                if (!validation.IsValid)
                {
                    for (int i = 0; i < validation.Errors.Count; i++)
                    {
                        errors?.Add($"LH legacy export validation failed: {validation.Errors[i]}");
                    }

                    return false;
                }

                sceneDto = legacyScene;
            }
            else
            {
                sceneDto = LhSceneExportBuilder.Build(startPoint, walls, rooms);
            }

            json = LhJson.ToJson(sceneDto, prettyPrint);
            return true;
        }

        // The scene as the export sees it, for building the export outside this class (with other rotation maths).
        public static LhSceneExportSnapshot CreateExportSnapshot(Transform wallRoot, RoomManager roomManager, Vector3 startPoint)
        {
            CollectExportScene(wallRoot, roomManager, out List<Wall> walls, out Room[] rooms);
            return LhSceneExportBuilder.CreateSnapshot(startPoint, walls, rooms);
        }

        private static void CollectExportScene(Transform wallRoot, RoomManager roomManager, out List<Wall> walls, out Room[] rooms)
        {
            walls = new List<Wall>();
            WallHierarchyUtility.CollectWalls(wallRoot, walls, true);
            walls.RemoveAll(IsExportExcludedWall);
            if (roomManager != null)
            {
                roomManager.RefreshAllRooms();
            }

            rooms = roomManager != null ? roomManager.GetAllRooms().ToArray() : FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void ResolveReferences()
        {
            if (roomManager == null)
            {
                LayerUtility.ResolveObject(ref roomManager);
            }

            if (wallRoot == null)
            {
                Transform existing = LayerUtility.FindWallRoot(true);
                if (existing != null)
                {
                    wallRoot = existing;
                }
            }
        }

        private void BindEvents()
        {
            if (exportButton == null)
            {
                return;
            }

            exportButton.onClick.RemoveListener(OpenSaveDialogAndExport);
            exportButton.onClick.AddListener(OpenSaveDialogAndExport);
        }

        private void UnbindEvents()
        {
            if (exportButton == null)
            {
                return;
            }

            exportButton.onClick.RemoveListener(OpenSaveDialogAndExport);
        }

        private string ResolveExportPath()
        {
            if (Path.IsPathRooted(exportFilePath))
            {
                return exportFilePath;
            }

            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", exportFilePath));
        }

        private string ShowSaveFileDialog()
        {
#if !UNITY_EDITOR
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Debug.LogWarning($"[{nameof(LhSceneExporter)}] Runtime save dialog is only implemented for Windows Player.");
                return ResolveExportPath();
            }
#endif
            return NativeFileDialog.SaveFile(
                "Export LH Scene JSON",
                GetInitialDirectory(),
                GetInitialFileName(),
                "json",
                new[]
                {
                    new FileDialogFilter("JSON Files", "json"),
                    new FileDialogFilter("All Files", "*"),
                });
        }

        private string GetInitialDirectory()
        {
            string resolvedPath = ResolveExportPath();
            string directory = Path.GetDirectoryName(resolvedPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                return directory;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return projectRoot;
        }

        private string GetInitialFileName()
        {
            string configuredName = Path.GetFileNameWithoutExtension(exportFilePath);
            if (!string.IsNullOrWhiteSpace(configuredName))
            {
                return configuredName;
            }

            return string.IsNullOrWhiteSpace(defaultFileName) ? "lh_scene" : defaultFileName;
        }

        private static bool IsExportExcludedWall(Wall wall)
        {
            return wall != null &&
                   wall.name.Equals("WallPreview", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
