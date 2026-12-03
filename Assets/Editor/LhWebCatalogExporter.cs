using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Writes the editor data the web export needs (opening and furniture catalogs, room type codes, scene defaults) to
// web/data/lh-catalog.json, and the pictures and furniture models (GLB) the page shows below web/app/public/catalog.
// WebCatalogDataTests fails when the committed file no longer matches the assets.
public static class LhWebCatalogExporter
{
    public const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string OpeningCatalogPath = "Assets/Resources/OpeningTypeCatalog.asset";
    private const string FurnitureCatalogPath = "Assets/Prefabs/Furniture/FurnitureCatalog.asset";
    private const string RoomTypePath = "Assets/Prefabs/RoomType.asset";

    // Pictures are written below web/app/public/catalog, which the export replaces as a whole.
    private const string ImageFolder = "catalog";
    private const int ImageSize = 128;

    public static string OutputPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "web", "data", "lh-catalog.json");

    public static string PublicPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "web", "app", "public");

    // A file to write below web/app/public: a picture of Source at most Size pixels on its longer side, or the GLB of
    // Model (a plain model, a plain door or window, or a parametric one with a node per part).
    private sealed class ImageJob
    {
        public Texture2D Source;
        public GameObject Model;
        public ModelKind Kind;
        public int Size = ImageSize;
        public string Path;
    }

    private enum ModelKind
    {
        Plain,
        PlainOpening,
        Parts,
    }

    [MenuItem("LH/Web/Export Catalog Data")]
    public static void ExportFromMenu()
    {
        var images = new List<ImageJob>();
        string json = ToJson(Build(images));
        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, json, new UTF8Encoding(false));
        WriteImages(images);
        Debug.Log($"Web catalog data written to {OutputPath} with {images.Count} pictures and models");
    }

    public static string BuildJson()
    {
        return ToJson(Build());
    }

    public static LhWebCatalogData Build()
    {
        return Build(null);
    }

    private static string ToJson(LhWebCatalogData data)
    {
        return LhJson.ToJson(data, true).Replace("\r\n", "\n") + "\n";
    }

    private static LhWebCatalogData Build(List<ImageJob> images)
    {
        var data = new LhWebCatalogData();
        AddOpeningTypes(data, images);
        AddFurniture(data, images);
        AddRoomTypes(data);
        ReadSceneDefaults(data, images);
        return data;
    }

    private static void AddOpeningTypes(LhWebCatalogData data, List<ImageJob> images)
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
            AddOpeningModel(data.openingTypes[data.openingTypes.Count - 1], item, images);
        }
    }

    // The model as WallOpening.ApplyModelPrefab places it: parametric when the catalog says so or the prefab has
    // parts, posed against the authored size when that is valid (else the reference size).
    private static void AddOpeningModel(LhWebOpeningType entry, OpeningTypeCatalogItem item, List<ImageJob> images)
    {
        GameObject prefab = item.ModelPrefab;
        if (prefab == null)
        {
            return;
        }

        Transform root = prefab.transform;
        var parts = new List<Transform>();
        foreach (Transform child in root)
        {
            if (LhWebModelExporter.IsPartName(child.name))
            {
                parts.Add(child);
            }
        }

        ParametricOpeningModel component = prefab.GetComponentInChildren<ParametricOpeningModel>(true);
        bool parametric = item.UseParametricModel || component != null || parts.Count > 0;
        Vector3 authored = item.AuthoredSize;
        bool authoredValid = authored.x > 0.0001f && authored.y > 0.0001f && authored.z > 0.0001f;
        entry.modelLocalPosition = LhWorkVector3Dto.FromVector3(item.ModelLocalPosition);
        entry.modelLocalEulerAngles = LhWorkVector3Dto.FromVector3(item.ModelLocalEulerAngles);
        entry.modelScaleMultiplier = LhWorkVector3Dto.FromVector3(item.ModelScaleMultiplier);
        entry.fitWidth = item.FitWidth;
        entry.fitHeight = item.FitHeight;
        entry.fitDepth = item.FitDepth;
        entry.parametricModel = parametric;
        entry.usesBlenderLocalAxes = item.UsesBlenderLocalAxes;
        entry.modelReferenceSize = LhWorkVector3Dto.FromVector3(parametric && authoredValid ? authored : item.ReferenceSize);
        entry.rootPosition = LhWorkVector3Dto.FromVector3(root.localPosition);
        entry.rootRotation = ToQuaternion(root.localRotation);
        entry.rootScale = LhWorkVector3Dto.FromVector3(root.localScale);
        entry.railingBarPitch = component != null ? new SerializedObject(component).FindProperty("railingBarPitch").floatValue : 0f;
        if (parametric)
        {
            foreach (Transform part in parts)
            {
                MeshFilter filter = part.GetComponent<MeshFilter>();
                bool hasMesh = filter != null && filter.sharedMesh != null;
                entry.parts.Add(new LhWebOpeningPart
                {
                    name = part.name,
                    localPosition = LhWorkVector3Dto.FromVector3(part.localPosition),
                    localRotation = ToQuaternion(part.localRotation),
                    localScale = LhWorkVector3Dto.FromVector3(part.localScale),
                    active = part.gameObject.activeSelf,
                    hasMesh = hasMesh,
                    meshSize = LhWorkVector3Dto.FromVector3(hasMesh ? filter.sharedMesh.bounds.size : Vector3.zero),
                });
            }
        }

        if (LhWebModelExporter.HasMeshes(prefab) || parts.Count > 0)
        {
            entry.model = $"{ImageFolder}/models/openings/{item.TypeKey}.glb";
            images?.Add(new ImageJob { Model = prefab, Kind = parametric ? ModelKind.Parts : ModelKind.PlainOpening, Path = entry.model });
        }
    }

    private static LhWebQuaternion ToQuaternion(Quaternion rotation)
    {
        return new LhWebQuaternion { x = rotation.x, y = rotation.y, z = rotation.z, w = rotation.w };
    }

    private static void AddFurniture(LhWebCatalogData data, List<ImageJob> images)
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
                thumbnail = AddImage(images, item.thumbnail, $"{ImageFolder}/furniture/{item.code}.png"),
                model = AddModel(images, item.prefab, $"{ImageFolder}/models/{item.code}.glb"),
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

    private static void AddSurfaceTextures(LhWebCatalogData data, RoomManager roomManager, List<ImageJob> images)
    {
        AddSurfaceTextures(data, LhWebSurfaceTexture.Wall, roomManager.GetWallMaterials(), images);
        AddSurfaceTextures(data, LhWebSurfaceTexture.Floor, roomManager.GetFloorMaterials(), images);
        AddSurfaceTextures(data, LhWebSurfaceTexture.Ceiling, roomManager.GetCeilingMaterials(), images);
    }

    private static void AddSurfaceTextures(LhWebCatalogData data, string category, IReadOnlyList<Material> materials, List<ImageJob> images)
    {
        if (materials == null)
        {
            return;
        }

        foreach (Material material in materials)
        {
            if (material == null)
            {
                continue;
            }

            Texture2D baseMap = LhWebModelExporter.BaseMap(material, out string property);
            Vector2 tiling = property != null ? material.GetTextureScale(property) : Vector2.one;
            data.surfaceTextures.Add(new LhWebSurfaceTexture
            {
                category = category,
                code = material.name,
                image = AddImage(images, SelectMaterialPanelController.FindThumbnailTexture(material), $"{ImageFolder}/textures/{category.ToLowerInvariant()}/{material.name}.png"),
                texture = AddImage(images, baseMap, $"{ImageFolder}/textures3d/{category.ToLowerInvariant()}/{material.name}.png", LhWebModelExporter.TextureSize),
                tilingX = tiling.x,
                tilingY = tiling.y,
            });
        }
    }

    // The path the picture will have, or empty without a texture; images is null when only the data is wanted.
    private static string AddImage(List<ImageJob> images, Texture2D source, string path, int size = ImageSize)
    {
        if (source == null)
        {
            return string.Empty;
        }

        images?.Add(new ImageJob { Source = source, Size = size, Path = path });
        return path;
    }

    // The path the prefab's GLB will have, or empty when it has no meshes to show.
    private static string AddModel(List<ImageJob> images, GameObject prefab, string path)
    {
        if (!LhWebModelExporter.HasMeshes(prefab))
        {
            return string.Empty;
        }

        images?.Add(new ImageJob { Model = prefab, Path = path });
        return path;
    }

    private static void WriteImages(List<ImageJob> images)
    {
        string folder = Path.Combine(PublicPath, ImageFolder);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, true);
        }

        foreach (ImageJob image in images)
        {
            string target = Path.Combine(PublicPath, image.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.WriteAllBytes(target, image.Model == null
                ? Encode(image.Source, image.Size)
                : image.Kind == ModelKind.Parts
                    ? LhWebModelExporter.ExportParts(image.Model, Encode)
                    : LhWebModelExporter.Export(image.Model, Encode, image.Kind == ModelKind.PlainOpening));
        }
    }

    // Draws the texture into a render target size pixels on its longer side, so its import settings (read access,
    // compression) do not matter.
    private static byte[] Encode(Texture2D source, int size)
    {
        int longest = Mathf.Max(1, size);
        float aspect = source.height > 0 ? source.width / (float)source.height : 1f;
        int width = aspect >= 1f ? longest : Mathf.Max(1, Mathf.RoundToInt(longest * aspect));
        int height = aspect >= 1f ? Mathf.Max(1, Mathf.RoundToInt(longest / aspect)) : longest;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            copy.Apply();
            return copy.EncodeToPNG();
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(copy);
        }
    }

    private static void ReadCadImportDefaults(SerializedObject serialized, LhWebCadImportDefaults defaults)
    {
        defaults.cadUnitToWorldScale = serialized.FindProperty("cadUnitToWorldScale").floatValue;
        defaults.invertCadY = serialized.FindProperty("invertCadY").boolValue;
        defaults.drawingPlaneY = serialized.FindProperty("drawingPlaneY").floatValue;
        defaults.importOffset = LhWorkVector3Dto.FromVector3(serialized.FindProperty("importOffset").vector3Value);
        defaults.minimumWallLength = serialized.FindProperty("minimumWallLength").floatValue;
        defaults.autoCenterImportAtOrigin = serialized.FindProperty("autoCenterImportAtOrigin").boolValue;
        defaults.includeInvisibleEntities = serialized.FindProperty("includeInvisibleEntities").boolValue;
        defaults.deduplicateSegments = serialized.FindProperty("deduplicateSegments").boolValue;
        defaults.deduplicateTolerance = serialized.FindProperty("deduplicateTolerance").floatValue;
        defaults.targetLayerKeyword = serialized.FindProperty("targetLayerKeyword").stringValue ?? string.Empty;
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
            defaults.doorSillHeight = settings.DoorSillHeight;
            defaults.doorSillRoomTypeKeywords = new List<string>(settings.DoorSillRoomTypeKeywords);
            defaults.wallFinishRules = new List<WallFinishRule>();
            for (int i = 0; i < settings.WallFinishRules.Count; i++)
            {
                WallFinishRule rule = settings.WallFinishRules[i];
                if (rule != null)
                {
                    defaults.wallFinishRules.Add(new WallFinishRule(rule.textureCode, rule.roomTypeKeywords?.ToArray()));
                }
            }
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
    private static void ReadSceneDefaults(LhWebCatalogData data, List<ImageJob> images)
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
                    AddSurfaceTextures(data, roomManager, images);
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

                DrawingOverlayManager overlayManager = root.GetComponentInChildren<DrawingOverlayManager>(true);
                if (overlayManager != null)
                {
                    data.overlayDefaults.opacity = new SerializedObject(overlayManager).FindProperty("defaultOpacity").floatValue;
                }

                DwgWallImporter cadImporter = root.GetComponentInChildren<DwgWallImporter>(true);
                if (cadImporter != null)
                {
                    ReadCadImportDefaults(new SerializedObject(cadImporter), data.cadImportDefaults);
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
