using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Writes the editor data the web export needs (opening and furniture catalogs, room type codes, scene defaults) to
// web/data/lh-catalog.json. WebCatalogDataTests fails when the committed file no longer matches the assets.
public static class LhWebCatalogExporter
{
    public const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string OpeningCatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";
    private const string FurnitureCatalogPath = "Assets/Prefabs/Furniture/FurnitureCatalog.asset";
    private const string RoomTypePath = "Assets/Prefabs/RoomType.asset";

    public static string OutputPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "web", "data", "lh-catalog.json");

    [MenuItem("LH/Web/Export Catalog Data")]
    public static void ExportFromMenu()
    {
        string json = BuildJson();
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, json, new UTF8Encoding(false));
        Debug.Log($"Web catalog data written to {OutputPath}");
    }

    public static string BuildJson()
    {
        return LhJson.ToJson(Build(), true).Replace("\r\n", "\n") + "\n";
    }

    public static LhWebCatalogData Build()
    {
        var data = new LhWebCatalogData();
        AddOpeningTypes(data);
        AddFurniture(data);
        AddRoomTypes(data);
        ReadSceneDefaults(data);
        return data;
    }

    private static void AddOpeningTypes(LhWebCatalogData data)
    {
        OpeningTypeCatalog catalog = AssetDatabase.LoadAssetAtPath<OpeningTypeCatalog>(OpeningCatalogPath);
        if (catalog == null)
        {
            return;
        }

        foreach (OpeningTypeCatalogItem item in catalog.Items)
        {
            if (item == null)
            {
                continue;
            }

            data.openingTypes.Add(new LhWebOpeningType
            {
                openingType = item.OpeningType.ToString(),
                typeKey = item.TypeKey ?? string.Empty,
                useParametricModel = item.UseParametricModel,
                parametricProfileKey = item.ParametricProfileKey ?? string.Empty,
                authoredSize = LhWorkVector3Dto.FromVector3(item.AuthoredSize),
                modelLayoutKind = item.ModelLayoutKind.ToString(),
                collisionPolicy = item.CollisionPolicy.ToString(),
                selectable = item.Selectable,
                displayName = item.DisplayName ?? string.Empty,
                referenceSize = LhWorkVector3Dto.FromVector3(item.ReferenceSize),
                minSize = LhWorkVector3Dto.FromVector3(item.MinSize),
                maxSize = LhWorkVector3Dto.FromVector3(item.MaxSize),
                useDefaultBottomOffset = item.UseDefaultBottomOffset,
                defaultBottomOffset = item.SizeDefinition.defaultBottomOffset,
            });
        }
    }

    private static void AddFurniture(LhWebCatalogData data)
    {
        FurnitureCatalog catalog = AssetDatabase.LoadAssetAtPath<FurnitureCatalog>(FurnitureCatalogPath);
        if (catalog == null)
        {
            return;
        }

        foreach (FurnitureCatalogItem item in catalog.Items)
        {
            if (item == null)
            {
                continue;
            }

            var entry = new LhWebFurnitureItem
            {
                code = item.code ?? string.Empty,
                exportCode = item.exportCode ?? string.Empty,
                nativeCode = item.nativeCode ?? string.Empty,
                prefabName = item.prefab != null ? item.prefab.name : string.Empty,
                boundsSize = LhWorkVector3Dto.FromVector3(item.boundsSize),
                displayName = item.displayName ?? string.Empty,
                placementOffset = LhWorkVector3Dto.FromVector3(item.placementOffset),
                defaultEulerAngles = LhWorkVector3Dto.FromVector3(item.defaultEulerAngles),
                rootScale = LhWorkVector3Dto.FromVector3(item.prefab != null ? item.prefab.transform.localScale : Vector3.one),
                scaleMultiplier = item.ResolvedScaleMultiplier,
            };
            FurnitureDefects.CopyInto(item.defects, entry.defects);
            AddRendererBoxes(item.prefab, entry);
            data.furniture.Add(entry);
        }
    }

    // FurnitureInstance.CalculateWorldBounds encloses the bounds of every enabled renderer under the instance.
    private static void AddRendererBoxes(GameObject prefab, LhWebFurnitureItem entry)
    {
        if (prefab == null)
        {
            return;
        }

        Matrix4x4 rootFromWorld = prefab.transform.worldToLocalMatrix;
        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            Matrix4x4 rootFromRenderer = rootFromWorld * renderer.transform.localToWorldMatrix;
            Bounds local = renderer.localBounds;
            var box = new LhWebRendererBox();
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                Vector3 point = local.center + Vector3.Scale(local.extents, sign);
                box.corners.Add(LhWorkVector3Dto.FromVector3(rootFromRenderer.MultiplyPoint3x4(point)));
            }

            entry.rendererBoxes.Add(box);
        }
    }

    private static void AddRoomTypes(LhWebCatalogData data)
    {
        RoomTypePreset preset = AssetDatabase.LoadAssetAtPath<RoomTypePreset>(RoomTypePath);
        if (preset == null || preset.presets == null)
        {
            return;
        }

        foreach (RoomTypePreset.RoomType roomType in preset.presets)
        {
            if (roomType != null)
            {
                data.roomTypes.Add(new LhWebRoomType { name = roomType.name ?? string.Empty, code = roomType.code });
            }
        }
    }

    private static void ReadRoomDefaults(GameObject root, LhWebRoomDefaults defaults)
    {
        RoomManager roomManager = root.GetComponentInChildren<RoomManager>(true);
        if (roomManager != null)
        {
            defaults.placementOffset = LhWorkVector3Dto.FromVector3(new SerializedObject(roomManager).FindProperty("roomSpawnLocalOffset").vector3Value);
        }

        RoomCreateManager createManager = root.GetComponentInChildren<RoomCreateManager>(true);
        if (createManager != null)
        {
            var serialized = new SerializedObject(createManager);
            float minimumSide = Mathf.Min(serialized.FindProperty("minimumRoomWidth").floatValue, serialized.FindProperty("minimumRoomHeight").floatValue);
            defaults.drawMinimumEdgeLength = Mathf.Max(serialized.FindProperty("minimumPolygonEdgeLength").floatValue, minimumSide);
            defaults.closeDistance = serialized.FindProperty("polygonCloseDistance").floatValue;
        }

        RoomHandleManager handleManager = root.GetComponentInChildren<RoomHandleManager>(true);
        if (handleManager != null)
        {
            var serialized = new SerializedObject(handleManager);
            defaults.cornerMinimumEdgeLength = serialized.FindProperty("minimumRoomEdgeLength").floatValue;
            defaults.wallFaceSnapDistance = serialized.FindProperty("wallSnapDistance").floatValue;
        }
    }

    private static void ReadOpeningDefaults(SerializedObject serialized, LhWebOpeningDefaults defaults)
    {
        defaults.doorWidthMillimeters = serialized.FindProperty("defaultDoorWidthMillimeters").floatValue;
        defaults.doorHeightMillimeters = serialized.FindProperty("defaultDoorHeightMillimeters").floatValue;
        defaults.doorDepthMillimeters = serialized.FindProperty("defaultDoorDepthMillimeters").floatValue;
        defaults.doorBottomOffsetMillimeters = serialized.FindProperty("defaultDoorBottomOffsetMillimeters").floatValue;
        defaults.windowWidthMillimeters = serialized.FindProperty("defaultWindowWidthMillimeters").floatValue;
        defaults.windowHeightMillimeters = serialized.FindProperty("defaultWindowHeightMillimeters").floatValue;
        defaults.windowDepthMillimeters = serialized.FindProperty("defaultWindowDepthMillimeters").floatValue;
        defaults.windowBottomOffsetMillimeters = serialized.FindProperty("defaultWindowBottomOffsetMillimeters").floatValue;
        defaults.minimumSideWallMillimeters = serialized.FindProperty("minimumSideWallMillimeters").floatValue;
    }

    // BaseboardManager falls back to the Resources asset when its scene field is empty.
    private static void ReadBaseboardDefaults(BaseboardSettings settings, LhWebBaseboardDefaults defaults)
    {
        bool created = false;
        if (settings == null)
        {
            settings = BaseboardSettings.LoadOrCreateDefault(out created);
        }

        try
        {
            defaults.height = settings.Height;
            defaults.thickness = settings.Thickness;
            defaults.doorCutMargin = settings.DoorCutMargin;
            defaults.excludedRoomTypeKeywords = new List<string>(settings.ExcludedRoomTypeKeywords);
            defaults.thresholdWidth = settings.ThresholdWidth;
            defaults.thresholdHeight = settings.ThresholdHeight;
            defaults.entranceRoomTypeKeywords = new List<string>(settings.EntranceRoomTypeKeywords);
        }
        finally
        {
            if (created)
            {
                Object.DestroyImmediate(settings);
            }
        }
    }

    // Reads the serialized RoomManager, DrawManager and WallOpeningPlacementManager values of the editor scene, opening it additively when it is
    // not already open.
    private static void ReadSceneDefaults(LhWebCatalogData data)
    {
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = !scene.isLoaded;
        if (openedHere)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        }

        try
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                RoomManager roomManager = root.GetComponentInChildren<RoomManager>(true);
                if (roomManager != null)
                {
                    var serialized = new SerializedObject(roomManager);
                    data.defaultFloorTextureCode = serialized.FindProperty("defaultFloorTextureCode").stringValue ?? string.Empty;
                    data.defaultWallTextureCode = serialized.FindProperty("defaultWallTextureCode").stringValue ?? string.Empty;
                    data.defaultCeilingTextureCode = serialized.FindProperty("defaultCeilingTextureCode").stringValue ?? string.Empty;
                    data.allowAutomaticRoomGeneration = serialized.FindProperty("allowAutomaticRoomGeneration").boolValue;
                }

                DrawManager drawManager = root.GetComponentInChildren<DrawManager>(true);
                if (drawManager != null)
                {
                    data.defaultWallTopY = drawManager.DefaultWallTopY;
                }

                WallOpeningPlacementManager openingManager = root.GetComponentInChildren<WallOpeningPlacementManager>(true);
                if (openingManager != null)
                {
                    ReadOpeningDefaults(new SerializedObject(openingManager), data.openingDefaults);
                }

                ReadRoomDefaults(root, data.roomDefaults);

                FurniturePlacementManager placementManager = root.GetComponentInChildren<FurniturePlacementManager>(true);
                if (placementManager != null)
                {
                    var serialized = new SerializedObject(placementManager);
                    data.furnitureDefaults.rotationStepDegrees = serialized.FindProperty("rotationStepDegrees").floatValue;
                    data.furnitureDefaults.placementYOffset = serialized.FindProperty("placementYOffset").floatValue;
                    data.furnitureDefaults.snapToGrid = serialized.FindProperty("snapToGrid").boolValue;
                    data.furnitureDefaults.gridSize = serialized.FindProperty("gridSize").floatValue;
                    data.furnitureDefaults.overlapPadding = serialized.FindProperty("overlapPadding").floatValue;
                }

                BaseboardManager baseboardManager = root.GetComponentInChildren<BaseboardManager>(true);
                if (baseboardManager != null)
                {
                    var settings = new SerializedObject(baseboardManager).FindProperty("settings").objectReferenceValue as BaseboardSettings;
                    ReadBaseboardDefaults(settings, data.baseboardDefaults);
                }
            }
        }
        finally
        {
            if (openedHere)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
