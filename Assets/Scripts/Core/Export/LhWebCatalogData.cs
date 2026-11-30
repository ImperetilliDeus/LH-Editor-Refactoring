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
}

// An OpeningTypeCatalog entry, reduced to what the export writes.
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
