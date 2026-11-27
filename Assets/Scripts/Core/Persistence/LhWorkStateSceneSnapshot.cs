using System.Collections.Generic;
using UnityEngine;

// What saving a work state needs from the scene, already read off the scene objects. Lists keep scene order,
// which decides the saved order and, when ids repeat, which one wins.
public sealed class LhWorkStateSceneSnapshot
{
    public readonly List<LhWorkStateWallSource> Walls = new List<LhWorkStateWallSource>();
    public readonly List<LhWorkStateRoomSource> Rooms = new List<LhWorkStateRoomSource>();
    public readonly List<LhWorkStateFurnitureSource> Furniture = new List<LhWorkStateFurnitureSource>();
}

// One saved wall: a standalone wall, or a wall line holding doors and windows, which is saved as a single wall
// although the scene splits it into segment walls around the openings.
public sealed class LhWorkStateWallSource
{
    public string Name = string.Empty;

    public WallData Wall;
    public int StartVertexId;
    public int EndVertexId;
    public bool SuppressStartHandle;
    public bool SuppressEndHandle;
    public bool StartSplitPoint;
    public bool EndSplitPoint;

    public bool IsContainer;
    public OpeningContainerData Container;
    // Segment walls and openings in hierarchy order. A segment may have no data.
    public readonly List<WallData> SegmentWalls = new List<WallData>();
    public readonly List<OpeningData> Openings = new List<OpeningData>();
}

public sealed class LhWorkStateRoomSource
{
    public RoomData Data;
    // The scene object's name, saved when the room has no name of its own.
    public string ObjectName = string.Empty;
}

public sealed class LhWorkStateFurnitureSource
{
    public string CatalogCode = string.Empty;
    public string ExportCode = string.Empty;
    public string NativeCode = string.Empty;
    public string Name = string.Empty;
    public string FurnishLocationCode = string.Empty;
    public Vector3 Position;
    public Vector3 EulerAngles;
    public Vector3 LocalScale;
    public bool IsPlaced;
    public string RoomName = string.Empty;
    // Code of the room the furniture stands in; when set it replaces each defect's own room code.
    public string RoomCode = string.Empty;
    public readonly List<FurnitureDefectCatalogEntry> Defects = new List<FurnitureDefectCatalogEntry>();
}
