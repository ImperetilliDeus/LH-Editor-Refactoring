using System;
using System.Collections.Generic;

// The editor data an export needs besides the work state, extracted from Unity assets and the scene so the web
// version can export without Unity (menu LH/Web/Export Catalog Data writes web/data/lh-catalog.json).
[Serializable]
public class LhWebCatalogData
{
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;
    public List<LhWebOpeningType> openingTypes = new List<LhWebOpeningType>();
    public List<LhWebFurnitureItem> furniture = new List<LhWebFurnitureItem>();
    // Room type name to room code, from Assets/Prefabs/RoomType.asset as committed.
    public List<LhWebRoomType> roomTypes = new List<LhWebRoomType>();
    // RoomManager defaults in SampleScene; the wall default may contain a space ("W001 1").
    public string defaultWallTextureCode = string.Empty;
    public string defaultFloorTextureCode = string.Empty;
    public string defaultCeilingTextureCode = string.Empty;
    // DrawManager wall height plus surface offset in SampleScene.
    public float defaultWallTopY = RoomCeiling.DefaultWallTopY;
    // RoomManager.allowAutomaticRoomGeneration in SampleScene; when false only manual rooms survive a load.
    public bool allowAutomaticRoomGeneration;
    // WallOpeningPlacementManager defaults in SampleScene, for doors and windows added in the web version.
    public LhWebOpeningDefaults openingDefaults = new LhWebOpeningDefaults();
    // RoomManager, RoomCreateManager and RoomHandleManager values in SampleScene, for rooms drawn in the web version.
    public LhWebRoomDefaults roomDefaults = new LhWebRoomDefaults();
    // FurniturePlacementManager values in SampleScene, for furniture placed in the web version.
    public LhWebFurnitureDefaults furnitureDefaults = new LhWebFurnitureDefaults();
    // The BaseboardSettings asset the scene's BaseboardManager uses, for the web room wall lists.
    public LhWebBaseboardDefaults baseboardDefaults = new LhWebBaseboardDefaults();
    // The wall, floor and ceiling materials the editor's material panel offers (RoomManager lists in SampleScene), in
    // its order, with a small picture the export writes under web/app/public.
    public List<LhWebSurfaceTexture> surfaceTextures = new List<LhWebSurfaceTexture>();
    // DwgWallImporter values in SampleScene, for DWG/DXF drawings imported in the web version.
    public LhWebCadImportDefaults cadImportDefaults = new LhWebCadImportDefaults();
    // The drawing overlay's starting opacity (DrawingOverlayManager in SampleScene) and its calibration panel limits.
    public LhWebOverlayDefaults overlayDefaults = new LhWebOverlayDefaults();

    // The catalog piece a saved or placed piece names, matched as the editor matches catalog codes.
    public LhWebFurnitureItem FindFurniture(string code)
    {
        if (furniture == null || string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        for (int i = 0; i < furniture.Count; i++)
        {
            if (furniture[i] != null && FurnitureCatalogRules.MatchesCode(furniture[i].code, code))
            {
                return furniture[i];
            }
        }

        return null;
    }

    // The catalog entry an opening's model key names, matched as the editor matches it.
    public bool TryFindOpeningType(OpeningPlacementType type, string typeKey, out LhWebOpeningType entry)
    {
        entry = null;
        if (openingTypes == null)
        {
            return false;
        }

        for (int i = 0; i < openingTypes.Count; i++)
        {
            LhWebOpeningType candidate = openingTypes[i];
            if (candidate != null &&
                OpeningEditRules.MatchesCatalogEntry(candidate.Type, candidate.typeKey, candidate.displayName, type, typeKey))
            {
                entry = candidate;
                return true;
            }
        }

        return false;
    }
}

// The editor's furniture placement settings.
[Serializable]
public class LhWebFurnitureDefaults
{
    public float rotationStepDegrees = 15f;
    public float placementYOffset;
    public bool snapToGrid;
    public float gridSize = 10f;
    public float overlapPadding = 0.05f;
}

// A material the material panel offers; code is the material name, which .lhscene stores (it may hold a space).
[Serializable]
public class LhWebSurfaceTexture
{
    public const string Wall = "Wall";
    public const string Floor = "Floor";
    public const string Ceiling = "Ceiling";

    public string category = string.Empty;
    public string code = string.Empty;
    // Path below web/app/public, or empty when the editor shows no picture either.
    public string image = string.Empty;
    // The material's base map at 3D size below web/app/public, or empty, and its tiling: the editor lays surfaces
    // out at 0.01 texture units per world unit and the material repeats the texture tilingX by tilingY times in that.
    public string texture = string.Empty;
    public float tilingX = 1f;
    public float tilingY = 1f;
}

// The editor's drawing overlay settings: the opacity a new overlay starts with, the calibration panel's starting
// distance and fine rotation range, and the size a PDF page is drawn at (longest side, as PdfThumbnailLoader).
[Serializable]
public class LhWebOverlayDefaults
{
    public float opacity = 0.18f;
    public float realDistanceMeters = 3f;
    public float fineRotationLimitDegrees = 5f;
    public int pdfLongestSidePixels = 2048;
}

// The editor's DWG/DXF import settings (DwgWallImporter), in world units except the CAD unit scale.
[Serializable]
public class LhWebCadImportDefaults
{
    public float cadUnitToWorldScale = 0.01f;
    public bool invertCadY;
    public float drawingPlaneY;
    public LhWorkVector3Dto importOffset;
    public float minimumWallLength = 0.01f;
    public bool autoCenterImportAtOrigin = true;
    public bool includeInvisibleEntities;
    public bool deduplicateSegments = true;
    public float deduplicateTolerance = 0.001f;
    public string targetLayerKeyword = "WALL";

    // The parser settings the editor builds (DwgWallImportExecutionBuilder.CreateImportSettings), with the scale
    // the user typed and the layers they ticked.
    public CadWallImportSettings ToSettings(float cadUnitToWorldScale, string[] includedLayers)
    {
        return new CadWallImportSettings
        {
            CadUnitToWorldScale = cadUnitToWorldScale,
            InvertCadY = invertCadY,
            DrawingPlaneY = drawingPlaneY,
            ImportOffset = importOffset.ToVector3(),
            MinimumWallLength = minimumWallLength,
            IncludeInvisibleEntities = includeInvisibleEntities,
            DeduplicateSegments = deduplicateSegments,
            DeduplicateTolerance = deduplicateTolerance,
            IncludedLayers = includedLayers ?? Array.Empty<string>(),
            ExcludedLayers = Array.Empty<string>(),
            TargetLayerKeyword = targetLayerKeyword ?? string.Empty,
        };
    }
}

// The editor's baseboard settings, in world units.
[Serializable]
public class LhWebBaseboardDefaults
{
    public float height = 0.8f;
    public float thickness = 0.12f;
    public float doorCutMargin;
    public List<string> excludedRoomTypeKeywords = new List<string>();

    // Entrance threshold stones; the defaults apply to catalog files written before they existed.
    public float thresholdWidth = 2f;
    public float thresholdHeight = 0.1f;
    public List<string> entranceRoomTypeKeywords = new List<string> { "현관" };

    // Door sills under the doors of bathrooms and toilets; the defaults apply to catalog files written before them.
    public float doorSillHeight = 0.2f;
    public List<string> doorSillRoomTypeKeywords = new List<string> { "욕실", "화장실" };

    // Wall finishes by room type; the defaults apply to catalog files written before them.
    public List<WallFinishRule> wallFinishRules = WallFinishRules.Defaults();
}

// The editor's room drawing and corner editing settings, in world units.
[Serializable]
public class LhWebRoomDefaults
{
    // Where a new room's floor sits relative to the drawing plane (RoomManager.roomSpawnLocalOffset).
    public LhWorkVector3Dto placementOffset = new LhWorkVector3Dto { x = 0f, y = 0.01f, z = 0f };
    // Shortest edge of a drawn outline: max(minimumPolygonEdgeLength, min(minimumRoomWidth, minimumRoomHeight)).
    public float drawMinimumEdgeLength = 0.1f;
    // A click this close to the first point of a draft closes it.
    public float closeDistance = 0.2f;
    // Shortest edge while dragging a room corner (RoomHandleManager.minimumRoomEdgeLength).
    public float cornerMinimumEdgeLength = 0.1f;
    // RoomHandleManager.wallSnapDistance for the Shift wall-face snap.
    public float wallFaceSnapDistance = 10f;
}

// New-opening sizes and the side wall the editor's opening tool uses, in millimetres as the scene stores them.
[Serializable]
public class LhWebOpeningDefaults
{
    private const float MillimetersPerUnit = 100f;

    public float doorWidthMillimeters = 900f;
    public float doorHeightMillimeters = 2100f;
    public float doorDepthMillimeters = 50f;
    public float doorBottomOffsetMillimeters = 0f;
    public float windowWidthMillimeters = 900f;
    public float windowHeightMillimeters = 1200f;
    public float windowDepthMillimeters = 50f;
    public float windowBottomOffsetMillimeters = 50f;
    public float minimumSideWallMillimeters = 100f;

    public float MinimumSideWall => minimumSideWallMillimeters / MillimetersPerUnit;

    public OpeningEditDefaults ToEditDefaults()
    {
        return new OpeningEditDefaults
        {
            DoorWidth = doorWidthMillimeters / MillimetersPerUnit,
            DoorHeight = doorHeightMillimeters / MillimetersPerUnit,
            DoorDepth = doorDepthMillimeters / MillimetersPerUnit,
            DoorBottomOffset = doorBottomOffsetMillimeters / MillimetersPerUnit,
            WindowWidth = windowWidthMillimeters / MillimetersPerUnit,
            WindowHeight = windowHeightMillimeters / MillimetersPerUnit,
            WindowDepth = windowDepthMillimeters / MillimetersPerUnit,
            WindowBottomOffset = windowBottomOffsetMillimeters / MillimetersPerUnit,
            MinimumSideWall = MinimumSideWall,
            MinimumSegmentLength = GeometryTolerance.MinimumWallLength,
        };
    }
}

// An OpeningTypeCatalog entry, reduced to what the export writes and new openings are sized by.
[Serializable]
public class LhWebOpeningType
{
    // "Door" or "Window".
    public string openingType = string.Empty;
    public string typeKey = string.Empty;
    public bool useParametricModel;
    public string parametricProfileKey = string.Empty;
    public LhWorkVector3Dto authoredSize;
    // Enum names as the export writes them ("Auto", "DoorLike", ...).
    public string modelLayoutKind = "Auto";
    public string collisionPolicy = "Auto";
    public bool selectable = true;
    // Sizing, in world units as the catalog asset stores it.
    public string displayName = string.Empty;
    public LhWorkVector3Dto referenceSize;
    public LhWorkVector3Dto minSize;
    public LhWorkVector3Dto maxSize;
    public bool useDefaultBottomOffset;
    public float defaultBottomOffset;

    // The 3D model (WallOpening.ApplyModelPrefab): the prefab as GLB below web/app/public, or empty; the catalog's
    // model offset, turn and scale multiplier; which axes a plain model is stretched along (scale = size / the
    // reference size); whether the model is parametric (ParametricOpeningSolver poses its parts, posed against
    // modelReferenceSize) and the prefab root's own transform, railing bar pitch and authored parts.
    public string model = string.Empty;
    public LhWorkVector3Dto modelLocalPosition;
    public LhWorkVector3Dto modelLocalEulerAngles;
    public LhWorkVector3Dto modelScaleMultiplier = new LhWorkVector3Dto { x = 1f, y = 1f, z = 1f };
    public bool fitWidth = true;
    public bool fitHeight = true;
    public bool fitDepth = true;
    public bool parametricModel;
    public bool usesBlenderLocalAxes;
    public LhWorkVector3Dto modelReferenceSize = new LhWorkVector3Dto { x = 1f, y = 1f, z = 1f };
    public LhWorkVector3Dto rootPosition;
    public LhWebQuaternion rootRotation = new LhWebQuaternion();
    public LhWorkVector3Dto rootScale = new LhWorkVector3Dto { x = 1f, y = 1f, z = 1f };
    public float railingBarPitch;
    public List<LhWebOpeningPart> parts = new List<LhWebOpeningPart>();

    public OpeningPlacementType Type => string.Equals(openingType, OpeningPlacementType.Window.ToString(), StringComparison.Ordinal)
        ? OpeningPlacementType.Window
        : OpeningPlacementType.Door;

    public OpeningSizeDefinition SizeDefinition => new OpeningSizeDefinition
    {
        referenceSize = referenceSize.ToVector3(),
        useParametricModel = useParametricModel,
        parametricProfileKey = parametricProfileKey,
        useDefaultBottomOffset = useDefaultBottomOffset,
        defaultBottomOffset = defaultBottomOffset,
        sizeLimits = new OpeningSizeLimits(minSize.ToVector3(), maxSize.ToVector3()),
    };
}

// A rotation as Unity stores it (x, y, z, w).
[Serializable]
public class LhWebQuaternion
{
    public float x;
    public float y;
    public float z;
    public float w = 1f;
}

// An authored part of a parametric door or window prefab: a root child named Fixed_* or Stretch_*, as the prefab
// has it, with its own mesh's bounds size (ParametricPartSource).
[Serializable]
public class LhWebOpeningPart
{
    public string name = string.Empty;
    public LhWorkVector3Dto localPosition;
    public LhWebQuaternion localRotation = new LhWebQuaternion();
    public LhWorkVector3Dto localScale = new LhWorkVector3Dto { x = 1f, y = 1f, z = 1f };
    public bool active = true;
    public bool hasMesh;
    public LhWorkVector3Dto meshSize;

    public ParametricPartSource ToSource()
    {
        return new ParametricPartSource
        {
            Name = name,
            LocalPosition = localPosition.ToVector3(),
            LocalScale = localScale.ToVector3(),
            Active = active,
            HasMesh = hasMesh,
            MeshSize = meshSize.ToVector3(),
        };
    }
}

// A FurnitureCatalog entry plus the prefab's renderer boxes, which decide the room a placed piece belongs to.
[Serializable]
public class LhWebFurnitureItem
{
    public string code = string.Empty;
    public string exportCode = string.Empty;
    public string nativeCode = string.Empty;
    public string prefabName = string.Empty;
    public LhWorkVector3Dto boundsSize;
    public List<FurnitureDefectCatalogEntry> defects = new List<FurnitureDefectCatalogEntry>();
    // Placement: the menu name (blank: the prefab name), the offset from the pointer, the starting rotation, the
    // prefab root's own scale and the catalog multiplier as resolved (a new piece's scale is their product).
    public string displayName = string.Empty;
    public LhWorkVector3Dto placementOffset;
    public LhWorkVector3Dto defaultEulerAngles;
    public LhWorkVector3Dto rootScale = new LhWorkVector3Dto { x = 1f, y = 1f, z = 1f };
    public float scaleMultiplier = FurnitureCatalogRules.DefaultScaleMultiplier;
    // The menu picture below web/app/public, or empty without one.
    public string thumbnail = string.Empty;
    // The prefab's meshes and materials as GLB below web/app/public (in the prefab root's space), or empty.
    public string model = string.Empty;
    // Each renderer's local bounds as eight corners in the prefab root's space; an instance's world bounds are the
    // box around these corners moved by the instance transform, as Renderer.bounds is.
    public List<LhWebRendererBox> rendererBoxes = new List<LhWebRendererBox>();
}

[Serializable]
public class LhWebRendererBox
{
    public List<LhWorkVector3Dto> corners = new List<LhWorkVector3Dto>();
}

[Serializable]
public class LhWebRoomType
{
    public string name = string.Empty;
    public int code;
}
