using System;
using System.Collections.Generic;
using UnityEngine;

// Turns a scene snapshot into the saved work state. A wall line with doors and windows is saved as one wall
// whose id stands for all of its segments, and every wall id a room refers to is rewritten to the saved id.
// Walls shorter than MinimumRoomWallReferenceLength are still saved, but rooms cannot refer to them.
public static class LhWorkStateAssembler
{
    public const float MinimumRoomWallReferenceLength = 0.05f;

    public static LhWorkStateDto Build(LhWorkStateSceneSnapshot snapshot)
    {
        var savedIdsBySourceId = new Dictionary<string, string>(StringComparer.Ordinal);
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        if (snapshot == null)
        {
            return state;
        }

        for (int i = 0; i < snapshot.Walls.Count; i++)
        {
            LhWorkStateWallSource wall = snapshot.Walls[i];
            if (wall != null)
            {
                state.walls.Add(wall.IsContainer ? BuildContainerWall(wall, savedIdsBySourceId) : BuildStandaloneWall(wall, savedIdsBySourceId));
            }
        }

        for (int i = 0; i < snapshot.Rooms.Count; i++)
        {
            LhWorkStateRoomSource room = snapshot.Rooms[i];
            if (room != null)
            {
                state.rooms.Add(BuildRoom(room, savedIdsBySourceId));
            }
        }

        for (int i = 0; i < snapshot.Furniture.Count; i++)
        {
            LhWorkStateFurnitureSource furniture = snapshot.Furniture[i];
            if (furniture != null)
            {
                state.furniture.Add(BuildFurniture(furniture));
            }
        }

        return state;
    }

    // A room is saved under its own name, or under its scene object's name when it has none.
    public static string RoomDisplayName(string roomName, string objectName)
    {
        return !string.IsNullOrEmpty(roomName) ? roomName : objectName ?? string.Empty;
    }

    // Saved id of a wall line: its persistent id, else the first segment id, else the scene object's name.
    public static string ContainerWallId(LhWorkStateWallSource wall)
    {
        if (!string.IsNullOrWhiteSpace(wall.Container.PersistentWallId))
        {
            return wall.Container.PersistentWallId;
        }

        for (int i = 0; i < wall.SegmentWalls.Count; i++)
        {
            string id = WallId(wall.SegmentWalls[i]);
            if (!string.IsNullOrEmpty(id))
            {
                return id;
            }
        }

        return wall.Name ?? string.Empty;
    }

    // The wall line's own texture, else that of the first segment that has one (scenes from before wall lines
    // stored it).
    public static string ContainerTextureCode(LhWorkStateWallSource wall)
    {
        if (!string.IsNullOrWhiteSpace(wall.Container.TextureCode))
        {
            return wall.Container.TextureCode;
        }

        for (int i = 0; i < wall.SegmentWalls.Count; i++)
        {
            WallData segment = wall.SegmentWalls[i];
            if (segment != null && !string.IsNullOrWhiteSpace(segment.TextureCode))
            {
                return segment.TextureCode;
            }
        }

        return string.Empty;
    }

    public static string OpeningPrefabKey(OpeningData opening)
    {
        return opening.type == OpeningPlacementType.Door
            ? opening.doorTypeKey ?? string.Empty
            : opening.windowTypeKey ?? string.Empty;
    }

    // Maps saved-state wall references through the id table, dropping unknown ids and repeats.
    public static List<string> NormalizeWallIds(IReadOnlyList<string> values, IReadOnlyDictionary<string, string> savedIdsBySourceId)
    {
        var results = new List<string>();
        if (values == null)
        {
            return results;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < values.Count; i++)
        {
            string sourceId = values[i] ?? string.Empty;
            if (savedIdsBySourceId == null || !savedIdsBySourceId.TryGetValue(sourceId, out string savedId))
            {
                continue;
            }

            if (seenIds.Add(savedId))
            {
                results.Add(savedId);
            }
        }

        return results;
    }

    private static LhWorkWallDto BuildStandaloneWall(LhWorkStateWallSource wall, Dictionary<string, string> savedIdsBySourceId)
    {
        WallData data = wall.Wall;
        RegisterWallId(data, WallId(data), savedIdsBySourceId);
        return new LhWorkWallDto
        {
            id = WallId(data),
            name = wall.Name ?? string.Empty,
            start = LhWorkVector3Dto.FromVector3(data != null ? data.startPoint : Vector3.zero),
            end = LhWorkVector3Dto.FromVector3(data != null ? data.endPoint : Vector3.zero),
            thickness = data != null ? data.thickness : 0f,
            height = data != null ? data.height : 0f,
            centerY = data != null ? data.centerY : 0f,
            textureCode = data != null ? data.TextureCode ?? string.Empty : string.Empty,
            startVertexId = wall.StartVertexId,
            endVertexId = wall.EndVertexId,
            suppressStartHandle = wall.SuppressStartHandle,
            suppressEndHandle = wall.SuppressEndHandle,
            startSplitPoint = wall.StartSplitPoint,
            endSplitPoint = wall.EndSplitPoint,
            openings = new List<LhWorkOpeningDto>(),
        };
    }

    private static LhWorkWallDto BuildContainerWall(LhWorkStateWallSource wall, Dictionary<string, string> savedIdsBySourceId)
    {
        OpeningContainerData container = wall.Container;
        string savedId = ContainerWallId(wall);
        if (!string.IsNullOrWhiteSpace(container.PersistentWallId) && container.WallLength >= MinimumRoomWallReferenceLength)
        {
            savedIdsBySourceId[container.PersistentWallId] = savedId;
        }

        for (int i = 0; i < wall.SegmentWalls.Count; i++)
        {
            RegisterWallId(wall.SegmentWalls[i], savedId, savedIdsBySourceId);
        }

        return new LhWorkWallDto
        {
            id = savedId,
            name = wall.Name ?? string.Empty,
            start = LhWorkVector3Dto.FromVector3(container.WallStart),
            end = LhWorkVector3Dto.FromVector3(container.WallEnd),
            thickness = container.WallThickness,
            height = container.WallHeight,
            centerY = container.CenterY,
            textureCode = ContainerTextureCode(wall),
            startVertexId = container.OuterStartVertexId,
            endVertexId = container.OuterEndVertexId,
            suppressStartHandle = container.SuppressOuterStartHandle,
            suppressEndHandle = container.SuppressOuterEndHandle,
            startSplitPoint = container.OuterStartSplitPoint,
            endSplitPoint = container.OuterEndSplitPoint,
            openings = BuildOpenings(wall.Openings),
        };
    }

    // Sorted along the wall. List.Sort is not stable, so openings at the same distance keep the order this
    // sort happens to give them, exactly as before the move to the core.
    private static List<LhWorkOpeningDto> BuildOpenings(IReadOnlyList<OpeningData> openings)
    {
        var results = new List<LhWorkOpeningDto>();
        for (int i = 0; i < openings.Count; i++)
        {
            OpeningData opening = openings[i];
            results.Add(new LhWorkOpeningDto
            {
                type = opening.type.ToString(),
                doorTypeKey = opening.doorTypeKey ?? string.Empty,
                windowTypeKey = opening.windowTypeKey ?? string.Empty,
                prefabKey = OpeningPrefabKey(opening),
                doorOpensRight = opening.doorOpensRight,
                doorVerticalFlip = opening.doorVerticalFlip,
                facingMode = (int)opening.facingMode,
                centerDistance = opening.centerDistance,
                width = opening.width,
                height = opening.height,
                depth = opening.depth,
                bottomY = opening.bottomY,
            });
        }

        results.Sort((left, right) => left.centerDistance.CompareTo(right.centerDistance));
        return results;
    }

    private static LhWorkRoomDto BuildRoom(LhWorkStateRoomSource room, IReadOnlyDictionary<string, string> savedIdsBySourceId)
    {
        RoomData data = room.Data;
        if (data == null)
        {
            return new LhWorkRoomDto { name = room.ObjectName ?? string.Empty, baseboardMode = (int)BaseboardMode.Auto };
        }

        return new LhWorkRoomDto
        {
            name = RoomDisplayName(data.RoomName, room.ObjectName),
            roomTypeKey = data.RoomTypeKey ?? string.Empty,
            roomCode = data.RoomCode ?? string.Empty,
            roomNativeCode = data.RoomNativeCode ?? string.Empty,
            floorTextureCode = data.FloorTextureCode ?? string.Empty,
            ceilingTextureCode = data.CeilingTextureCode ?? string.Empty,
            isManualRoom = data.IsManualRoom,
            placementOffset = LhWorkVector3Dto.FromVector3(data.PlacementOffset),
            boundaryVertices = ToVectorDtos(data.BoundaryVertices),
            wallIds = NormalizeWallIds(data.WallIds, savedIdsBySourceId),
            manualWallSelectionEnabled = data.ManualWallSelectionEnabled,
            manualWallIds = NormalizeWallIds(data.ManualWallIds, savedIdsBySourceId),
            baseboardMode = (int)data.BaseboardMode,
            baseboardExcludedWallIds = NormalizeWallIds(data.BaseboardExcludedWallIds, savedIdsBySourceId),
        };
    }

    private static LhWorkFurnitureDto BuildFurniture(LhWorkStateFurnitureSource furniture)
    {
        var defects = new List<LhWorkFurnitureDefectDto>();
        for (int i = 0; i < furniture.Defects.Count; i++)
        {
            FurnitureDefectCatalogEntry defect = furniture.Defects[i];
            if (defect == null)
            {
                continue;
            }

            defects.Add(new LhWorkFurnitureDefectDto
            {
                mntnCd = FurnitureDefects.ExportMntnCd(furniture.RoomCode, defect.mntnCd),
                locCd = defect.locCd ?? string.Empty,
                mtrlCd = defect.mtrlCd ?? string.Empty,
            });
        }

        return new LhWorkFurnitureDto
        {
            catalogCode = furniture.CatalogCode ?? string.Empty,
            exportCode = furniture.ExportCode ?? string.Empty,
            nativeCode = furniture.NativeCode ?? string.Empty,
            name = furniture.Name ?? string.Empty,
            furnishLocationCode = furniture.FurnishLocationCode ?? string.Empty,
            position = LhWorkVector3Dto.FromVector3(furniture.Position),
            eulerAngles = LhWorkVector3Dto.FromVector3(furniture.EulerAngles),
            localScale = LhWorkVector3Dto.FromVector3(furniture.LocalScale),
            isPlaced = furniture.IsPlaced,
            roomName = furniture.RoomName ?? string.Empty,
            defects = defects,
        };
    }

    private static void RegisterWallId(WallData wall, string savedId, Dictionary<string, string> savedIdsBySourceId)
    {
        if (wall == null || !wall.MeetsMinimumLength(MinimumRoomWallReferenceLength))
        {
            return;
        }

        string sourceId = WallId(wall);
        if (!string.IsNullOrEmpty(sourceId))
        {
            savedIdsBySourceId[sourceId] = savedId ?? string.Empty;
        }
    }

    private static string WallId(WallData wall)
    {
        return wall != null ? wall.id ?? string.Empty : string.Empty;
    }

    private static List<LhWorkVector3Dto> ToVectorDtos(IReadOnlyList<Vector3> values)
    {
        var results = new List<LhWorkVector3Dto>();
        if (values == null)
        {
            return results;
        }

        for (int i = 0; i < values.Count; i++)
        {
            results.Add(LhWorkVector3Dto.FromVector3(values[i]));
        }

        return results;
    }
}
