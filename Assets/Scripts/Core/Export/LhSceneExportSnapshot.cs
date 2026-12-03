using System.Collections.Generic;
using UnityEngine;

namespace LH.Export
{
    // What the viewer export needs from the scene, already read off the scene objects. Lists keep scene order,
    // which decides output order and the sequential wall ids.
    public sealed class LhSceneExportSnapshot
    {
        public Vector3 StartPoint;
        // One entry per export root (a wall line with openings, or a standalone wall), in first-seen order.
        public readonly List<LhExportWallSource> Walls = new List<LhExportWallSource>();
        public readonly List<LhExportRoomSource> Rooms = new List<LhExportRoomSource>();
        // The project's default texture codes, or null when there is no room manager; then codes are exported as
        // stored, without trimming or defaults.
        public LhExportTextureDefaults TextureDefaults;
        // Height of a default wall's top above the floor, used for the ceiling of a room whose walls are unknown.
        public float DefaultWallTopY = RoomCeiling.DefaultWallTopY;
        // The baseboard rules the editor uses, or null to export every room's baseboard empty.
        public LhExportBaseboardSettings Baseboard;
    }

    public sealed class LhExportBaseboardSettings
    {
        public float Height;
        public float Thickness;
        public float DoorCutMargin;
        public readonly List<string> ExcludedRoomTypeKeywords = new List<string>();

        // Entrance threshold stones: strip width into the entrance and height above the floor, and the room type
        // words that mark an entrance.
        public float ThresholdWidth;
        public float ThresholdHeight;
        public readonly List<string> EntranceRoomTypeKeywords = new List<string>();

        // Door sills: height above the floor, and the room type words of the rooms whose doors get one.
        public float DoorSillHeight;
        public readonly List<string> DoorSillRoomTypeKeywords = new List<string>();

        // Wall finishes: the room type words and the wall texture code a room's side of its walls gets.
        public readonly List<WallFinishRule> WallFinishRules = new List<WallFinishRule>();
    }

    public sealed class LhExportTextureDefaults
    {
        public string Wall = string.Empty;
        public string Floor = string.Empty;
        public string Ceiling = string.Empty;
    }

    public sealed class LhExportWallSource
    {
        // The root's scene object name: the legacy wall id is read from its digits.
        public string Name = string.Empty;
        // The wall on the root itself, if any, and every wall under the root (the root's own included) in
        // hierarchy order.
        public WallData RootWall;
        public readonly List<WallData> HierarchyWalls = new List<WallData>();

        public bool IsContainer;
        public OpeningContainerData Container;
        // The container's openings in hierarchy order.
        public readonly List<LhExportOpeningSource> Openings = new List<LhExportOpeningSource>();
    }

    public sealed class LhExportOpeningSource
    {
        public OpeningData Data;
        public bool IsFacingFlipped;
        // World transform of the opening model, used by the extended format.
        public Vector3 Position;
        public LhExportRotation Rotation = LhExportRotation.Identity;
        public Vector3 LossyScale = Vector3.one;
        public LhExportOpeningCatalogInfo Catalog = new LhExportOpeningCatalogInfo();
    }

    // The opening type catalog entry matching the opening's type and key, when there is one.
    public sealed class LhExportOpeningCatalogInfo
    {
        public bool Found;
        public bool UseParametricModel;
        public string ParametricProfileKey = string.Empty;
        public Vector3 AuthoredSize;
        public string ModelLayoutKind = "Auto";
        public string CollisionPolicy = "Auto";
        public bool Selectable = true;
    }

    public sealed class LhExportRoomSource
    {
        public RoomData Data;
        public string ObjectName = string.Empty;
        // The room's code: its own, else its room type's.
        public string RoomCode = string.Empty;
        // The walls the room was built from, or null when the room has none recorded. Entries keep their
        // place even when the wall is gone (Data null).
        public List<LhExportRoomWall> WallSet;
        // Placed furniture standing in this room, in hierarchy order.
        public readonly List<LhExportFurnitureSource> Furniture = new List<LhExportFurnitureSource>();
    }

    public sealed class LhExportRoomWall
    {
        public WallData Data;
        // Index into LhSceneExportSnapshot.Walls of the root that exports this wall, or -1.
        public int RootIndex = -1;
    }

    public sealed class LhExportFurnitureSource
    {
        public string Name = string.Empty;
        public string ExportCode = string.Empty;
        public string NativeCode = string.Empty;
        // Transform relative to the room: position in the room's local space, rotation relative to the room's,
        // and the furniture's own local scale.
        public Vector3 Position;
        public Vector3 EulerAngles;
        public Vector3 LocalScale;
        public readonly List<FurnitureDefectCatalogEntry> Defects = new List<FurnitureDefectCatalogEntry>();
    }
}
