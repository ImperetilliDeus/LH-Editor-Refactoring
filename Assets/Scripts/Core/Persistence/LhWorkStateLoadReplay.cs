using System;
using System.Collections.Generic;
using LH.Export;
using UnityEngine;

// What the editor's scene holds after it loads a .lhscene (LhWorkStateLoader in edit mode, as the golden files
// were made), rebuilt from the work state and the catalog data alone. The web export and the web save read their
// snapshots from it the way the editor reads them from the scene.
public sealed class LhWorkStateReplay
{
    public readonly List<LhReplayedWall> Walls = new List<LhReplayedWall>();
    public readonly List<LhReplayedRoom> Rooms = new List<LhReplayedRoom>();
    // Every piece of furniture the editor instantiates, placed or not, in work-state order.
    public readonly List<LhReplayedFurniture> Furniture = new List<LhReplayedFurniture>();
}

public sealed class LhReplayedWall
{
    public LhWorkWallDto Dto;
    public int RootIndex;
    // The root object's name after WallNamingUtility.NormalizeWallNames.
    public string Name = string.Empty;

    // A standalone wall's data.
    public WallData Wall;

    public bool IsContainer;
    public OpeningContainerData Container;
    // Sorted along the wall, as the container rebuild orders them.
    public readonly List<OpeningData> Openings = new List<OpeningData>();
    // The planned segments the rebuild creates; pieces shorter than the minimum wall length are not built.
    public readonly List<WallData> Segments = new List<WallData>();

    // The wall rooms refer to by the saved id: the standalone wall, or the container's first solid segment.
    public WallData Representative;
}

public sealed class LhReplayedRoom
{
    public LhWorkRoomDto Dto;
    public RoomData Data;
    public string ObjectName = string.Empty;
    public readonly List<LhReplayedWall> WallSet = new List<LhReplayedWall>();
    public List<Vector3> Outline;
    // The room object's world position: geometry center plus placement offset.
    public Vector3 Position;
}

public sealed class LhReplayedFurniture
{
    public LhWorkFurnitureDto Dto;
    public LhWebFurnitureItem Item;
    public string Name = string.Empty;
    public Vector3 Position;
    public Vector3 EulerAngles;
    public Vector3 LocalScale;
    public Bounds WorldBounds;
    // The defects after the load put the load room's code on them.
    public List<FurnitureDefectCatalogEntry> Defects = new List<FurnitureDefectCatalogEntry>();
    // The room the load leaves as the furniture's current room, or null.
    public LhReplayedRoom LoadRoom;
}

public static class LhWorkStateLoadReplay
{
    private const float MinimumWallLength = GeometryTolerance.MinimumWallLength;

    // An empty string and the replay, or the message the editor's load would fail with. The caller's work state
    // is left alone. Texture defaults stand for the room manager's; empty ones keep the saved codes as they are.
    public static string Replay(
        LhWorkStateDto source,
        LhWebCatalogData catalog,
        string defaultFloorTextureCode,
        string defaultCeilingTextureCode,
        out LhWorkStateReplay replay)
    {
        replay = null;
        catalog ??= new LhWebCatalogData();
        string error = Validate(source, catalog);
        if (error.Length > 0)
        {
            return error;
        }

        LhWorkStateDto state = CloneState(source);
        LhWorkStateNormalizer.Normalize(state);
        LhWorkStateFurnitureRooms.Normalize(state, room => ResolveRoomCode(room.roomCode, room.roomTypeKey, catalog));

        replay = new LhWorkStateReplay();
        var wallsById = new Dictionary<string, LhReplayedWall>(StringComparer.Ordinal);
        AddWalls(state.walls, replay, wallsById);
        AddRooms(state.rooms, wallsById, defaultFloorTextureCode ?? string.Empty, defaultCeilingTextureCode ?? string.Empty, replay);
        AddFurniture(state.furniture, catalog, replay);
        return string.Empty;
    }

    // An explicit room code wins; otherwise the code registered for the trimmed room type name.
    public static string ResolveRoomCode(string roomCode, string roomTypeKey, LhWebCatalogData catalog)
    {
        if (!string.IsNullOrWhiteSpace(roomCode))
        {
            return roomCode;
        }

        if (string.IsNullOrWhiteSpace(roomTypeKey) || catalog?.roomTypes == null)
        {
            return string.Empty;
        }

        string name = roomTypeKey.Trim();
        for (int i = 0; i < catalog.roomTypes.Count; i++)
        {
            LhWebRoomType entry = catalog.roomTypes[i];
            if (entry != null && string.Equals(entry.name, name, StringComparison.Ordinal))
            {
                return entry.code.ToString();
            }
        }

        return string.Empty;
    }

    // FurnitureRoomResolver: the current room while it still contains the piece, else the first room that does.
    public static LhReplayedRoom ResolveRoom(LhReplayedRoom current, IReadOnlyList<LhReplayedRoom> rooms, Bounds bounds, Vector3 position)
    {
        if (current != null && FurnitureRoomMembership.ContainsFurniture(current.Outline, bounds, position))
        {
            return current;
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            if (FurnitureRoomMembership.ContainsFurniture(rooms[i].Outline, bounds, position))
            {
                return rooms[i];
            }
        }

        return null;
    }

    public static LhWebFurnitureItem FindFurniture(LhWebCatalogData catalog, LhWorkFurnitureDto furnitureDto)
    {
        if (catalog?.furniture == null || furnitureDto == null)
        {
            return null;
        }

        for (int i = 0; i < catalog.furniture.Count; i++)
        {
            LhWebFurnitureItem item = catalog.furniture[i];
            if (item != null &&
                (FurnitureCatalogRules.MatchesCode(item.code, furnitureDto.catalogCode) ||
                 FurnitureCatalogRules.MatchesCode(item.exportCode, furnitureDto.exportCode) ||
                 FurnitureCatalogRules.MatchesCode(item.nativeCode, furnitureDto.nativeCode)))
            {
                return item;
            }
        }

        return null;
    }

    // The checks LhWorkStateLoader runs before it touches the scene; any failure stops the load.
    private static string Validate(LhWorkStateDto state, LhWebCatalogData catalog)
    {
        if (state == null)
        {
            return "Work state is missing.";
        }

        if (!LhWorkStateDto.IsSupportedVersion(state.version))
        {
            return $"Unsupported work state version: {state.version}.";
        }

        if (state.walls != null)
        {
            for (int i = 0; i < state.walls.Count; i++)
            {
                if (state.walls[i] == null)
                {
                    return $"Wall #{i} is missing.";
                }

                if (FlatLength(state.walls[i].start.ToVector3(), state.walls[i].end.ToVector3()) < MinimumWallLength)
                {
                    return $"Wall #{i} has invalid geometry.";
                }
            }
        }

        if (state.rooms != null)
        {
            for (int i = 0; i < state.rooms.Count; i++)
            {
                if (state.rooms[i] == null)
                {
                    return $"Room #{i} is missing.";
                }

                if (!RoomPolygonValidationUtility.IsValidPolygon(ToVectors(state.rooms[i].boundaryVertices)))
                {
                    return $"Room #{i} has invalid polygon.";
                }
            }
        }

        if (state.furniture != null)
        {
            for (int i = 0; i < state.furniture.Count; i++)
            {
                if (state.furniture[i] == null)
                {
                    return $"Furniture #{i} is missing.";
                }

                LhWebFurnitureItem item = FindFurniture(catalog, state.furniture[i]);
                if (item == null || string.IsNullOrEmpty(item.prefabName))
                {
                    return $"Furniture #{i} cannot resolve a prefab.";
                }
            }
        }

        return string.Empty;
    }

    private static void AddWalls(List<LhWorkWallDto> walls, LhWorkStateReplay replay, Dictionary<string, LhReplayedWall> wallsById)
    {
        if (walls == null)
        {
            return;
        }

        for (int i = 0; i < walls.Count; i++)
        {
            var wall = new LhReplayedWall
            {
                Dto = walls[i],
                RootIndex = i,
                Name = WallNames.RootName(i, walls.Count),
            };
            if (LhWorkStateNormalizer.HasOpenings(walls[i]))
            {
                ReplayContainer(wall);
            }
            else
            {
                ReplayStandalone(wall);
            }

            replay.Walls.Add(wall);
            if (wall.Representative != null && !string.IsNullOrWhiteSpace(wall.Representative.id))
            {
                wallsById[wall.Representative.id] = wall;
            }
        }
    }

    private static void ReplayStandalone(LhReplayedWall wall)
    {
        LhWorkWallDto wallDto = wall.Dto;
        var data = new WallData(wallDto.start.ToVector3(), wallDto.end.ToVector3(), wallDto.thickness, wallDto.height, wallDto.centerY)
        {
            id = wallDto.id ?? string.Empty,
            TextureCode = wallDto.textureCode ?? string.Empty,
        };

        // Wall.EnsureWallId gives a wall without an id a fresh one.
        if (string.IsNullOrEmpty(data.id))
        {
            data.id = NewWallId();
        }

        wall.Wall = data;
        wall.Representative = data;
    }

    // The first solid segment takes the saved wall id, as ResolveRepresentativeWall does in edit mode. The other
    // segments keep no id here; the editor gives them one when Wall.Data is first read.
    private static void ReplayContainer(LhReplayedWall wall)
    {
        LhWorkWallDto wallDto = wall.Dto;
        OpeningContainerData container = default;
        container.Initialize(
            wallDto.start.ToVector3(),
            wallDto.end.ToVector3(),
            wallDto.thickness,
            wallDto.height,
            wallDto.centerY,
            wallDto.startVertexId,
            wallDto.endVertexId,
            wallDto.suppressStartHandle,
            wallDto.suppressEndHandle,
            wallDto.startSplitPoint,
            wallDto.endSplitPoint);
        container.SetPersistentWallId(wallDto.id ?? string.Empty);
        container.SetTextureCode(wallDto.textureCode);
        wall.IsContainer = true;
        wall.Container = container;

        for (int i = 0; i < wallDto.openings.Count; i++)
        {
            if (wallDto.openings[i] != null)
            {
                wall.Openings.Add(ToOpeningData(wallDto.openings[i]));
            }
        }

        wall.Openings.Sort((left, right) => left.centerDistance.CompareTo(right.centerDistance));

        var plans = new List<OpeningWallSegmentPlan>();
        OpeningSegmentPlanner.PlanRebuild(container, wall.Openings, plans);
        WallData firstSolid = null;
        for (int i = 0; i < plans.Count; i++)
        {
            if (FlatLength(plans[i].start, plans[i].end) < MinimumWallLength)
            {
                continue;
            }

            var segment = new WallData(plans[i].start, plans[i].end, wallDto.thickness, wallDto.height, wallDto.centerY)
            {
                TextureCode = container.TextureCode,
            };
            wall.Segments.Add(segment);
            if (firstSolid == null && !plans[i].isOpeningSpan)
            {
                firstSolid = segment;
            }
        }

        WallData representative = firstSolid ?? (wall.Segments.Count > 0 ? wall.Segments[0] : null);
        if (representative != null && !string.IsNullOrWhiteSpace(wallDto.id))
        {
            representative.id = wallDto.id;
        }

        wall.Representative = representative;
    }

    private static OpeningData ToOpeningData(LhWorkOpeningDto openingDto)
    {
        OpeningPlacementType type = LhWorkStateOpenings.ResolveType(openingDto.type);
        OpeningData opening = default;
        opening.Initialize(
            type,
            LhWorkStateOpenings.ResolveTypeKey(type, openingDto, true),
            LhWorkStateOpenings.ResolveTypeKey(type, openingDto, false),
            openingDto.doorOpensRight,
            openingDto.doorVerticalFlip,
            openingDto.centerDistance,
            openingDto.width,
            openingDto.height,
            openingDto.depth,
            openingDto.bottomY);
        opening.facingMode = OpeningFacing.FromStoredValue(openingDto.facingMode);
        return opening;
    }

    private static void AddRooms(
        List<LhWorkRoomDto> rooms,
        Dictionary<string, LhReplayedWall> wallsById,
        string defaultFloorTextureCode,
        string defaultCeilingTextureCode,
        LhWorkStateReplay replay)
    {
        if (rooms == null)
        {
            return;
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            LhWorkRoomDto roomDto = rooms[i];
            List<Vector3> sanitized = PolygonUtility.CreateSanitizedPolygonCopy(ToVectors(roomDto.boundaryVertices));
            if (!RoomPolygonValidationUtility.IsValidPolygon(sanitized))
            {
                continue;
            }

            var room = new LhReplayedRoom { Dto = roomDto, ObjectName = WallNames.RoomObjectName(replay.Rooms.Count) };
            if (roomDto.wallIds != null)
            {
                for (int j = 0; j < roomDto.wallIds.Count; j++)
                {
                    string wallId = roomDto.wallIds[j];
                    if (!string.IsNullOrWhiteSpace(wallId) && wallsById.TryGetValue(wallId, out LhReplayedWall wall) && !room.WallSet.Contains(wall))
                    {
                        room.WallSet.Add(wall);
                    }
                }
            }

            var ids = new List<string>();
            for (int j = 0; j < room.WallSet.Count; j++)
            {
                if (!string.IsNullOrWhiteSpace(room.WallSet[j].Representative.id))
                {
                    ids.Add(room.WallSet[j].Representative.id);
                }
            }

            var data = new RoomData();
            data.ApplyLayout(PolygonUtility.CreateSanitizedPolygonCopy(sanitized), PolygonUtility.CalculateGeometry(sanitized), ids, roomDto.isManualRoom);
            data.PlacementOffset = roomDto.placementOffset.ToVector3();
            data.RoomName = roomDto.name ?? string.Empty;
            data.RoomTypeKey = roomDto.roomTypeKey ?? string.Empty;
            data.RoomCode = roomDto.roomCode ?? string.Empty;
            data.RoomNativeCode = roomDto.roomNativeCode ?? string.Empty;
            data.FloorTextureCode = RoomTextureCodes.Effective(roomDto.floorTextureCode, defaultFloorTextureCode);
            data.CeilingTextureCode = RoomTextureCodes.Effective(roomDto.ceilingTextureCode, defaultCeilingTextureCode);
            if (roomDto.manualWallSelectionEnabled)
            {
                data.SetManualWallIds(FilterResolvableWallIds(roomDto.manualWallIds, wallsById));
            }
            else
            {
                data.ClearManualWallSelection();
            }

            // Unknown values from a newer or hand-edited file fall back to following the room type.
            data.BaseboardMode = Enum.IsDefined(typeof(BaseboardMode), roomDto.baseboardMode) ? (BaseboardMode)roomDto.baseboardMode : BaseboardMode.Auto;
            data.SetBaseboardExcludedWallIds(FilterResolvableWallIds(roomDto.baseboardExcludedWallIds, wallsById));

            room.Data = data;
            room.Outline = new List<Vector3>(data.BoundaryVertices);
            room.Position = data.Geometry.Center + data.PlacementOffset;
            replay.Rooms.Add(room);
        }
    }

    private static List<string> FilterResolvableWallIds(IReadOnlyList<string> wallIds, Dictionary<string, LhReplayedWall> wallsById)
    {
        var results = new List<string>();
        if (wallIds == null)
        {
            return results;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < wallIds.Count; i++)
        {
            string wallId = wallIds[i];
            if (!string.IsNullOrWhiteSpace(wallId) && wallsById.ContainsKey(wallId) && seen.Add(wallId))
            {
                results.Add(wallId);
            }
        }

        return results;
    }

    private static void AddFurniture(List<LhWorkFurnitureDto> furniture, LhWebCatalogData catalog, LhWorkStateReplay replay)
    {
        if (furniture == null)
        {
            return;
        }

        var roomsByName = new Dictionary<string, LhReplayedRoom>(StringComparer.Ordinal);
        for (int i = 0; i < replay.Rooms.Count; i++)
        {
            AddRoomAlias(roomsByName, replay.Rooms[i].Data.RoomName, replay.Rooms[i]);
            AddRoomAlias(roomsByName, replay.Rooms[i].ObjectName, replay.Rooms[i]);
        }

        for (int i = 0; i < furniture.Count; i++)
        {
            LhWorkFurnitureDto furnitureDto = furniture[i];
            LhWebFurnitureItem item = FindFurniture(catalog, furnitureDto);
            if (item == null || string.IsNullOrEmpty(item.prefabName))
            {
                continue;
            }

            var piece = new LhReplayedFurniture
            {
                Dto = furnitureDto,
                Item = item,
                Name = string.IsNullOrWhiteSpace(furnitureDto.name) ? item.prefabName : furnitureDto.name,
                Position = furnitureDto.position.ToVector3(),
                EulerAngles = furnitureDto.eulerAngles.ToVector3(),
                LocalScale = furnitureDto.localScale.ToVector3(),
            };
            piece.WorldBounds = FurnitureWorldBounds(item, piece.Position, piece.EulerAngles, piece.LocalScale);

            // FurnitureInstance.Initialize copies the catalog defects; saved defects replace them.
            if (furnitureDto.defects != null)
            {
                for (int j = 0; j < furnitureDto.defects.Count; j++)
                {
                    LhWorkFurnitureDefectDto defect = furnitureDto.defects[j];
                    if (defect != null)
                    {
                        piece.Defects.Add(FurnitureDefects.Create(defect.mntnCd, defect.locCd, defect.mtrlCd));
                    }
                }
            }
            else
            {
                FurnitureDefects.CopyInto(item.defects, piece.Defects);
            }

            // The saved room is kept while the piece is inside it, else the first room containing it (all rooms
            // exist at that point), else the saved room; its room code goes onto the defects.
            LhReplayedRoom namedRoom = null;
            if (!string.IsNullOrWhiteSpace(furnitureDto.roomName))
            {
                roomsByName.TryGetValue(furnitureDto.roomName, out namedRoom);
            }

            piece.LoadRoom = ResolveRoom(namedRoom, replay.Rooms, piece.WorldBounds, piece.Position) ?? namedRoom;
            if (piece.LoadRoom != null)
            {
                string roomCode = ResolveRoomCode(piece.LoadRoom.Data.RoomCode, piece.LoadRoom.Data.RoomTypeKey, catalog);
                if (!string.IsNullOrWhiteSpace(roomCode))
                {
                    piece.Defects = FurnitureDefects.WithRoomCode(piece.Defects, roomCode);
                }
            }

            replay.Furniture.Add(piece);
        }
    }

    private static void AddRoomAlias(Dictionary<string, LhReplayedRoom> roomsByName, string name, LhReplayedRoom room)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            roomsByName[name] = room;
        }
    }

    // FurnitureInstance.CalculateWorldBounds: the box around every renderer's bounds moved by the instance
    // transform, or the catalog size when the prefab has no renderer.
    private static Bounds FurnitureWorldBounds(LhWebFurnitureItem item, Vector3 position, Vector3 eulerAngles, Vector3 scale)
    {
        LhExportRotation rotation = LhExportRotationMath.Euler(eulerAngles);
        bool any = false;
        Vector3 min = Vector3.zero;
        Vector3 max = Vector3.zero;
        if (item.rendererBoxes != null)
        {
            for (int i = 0; i < item.rendererBoxes.Count; i++)
            {
                LhWebRendererBox box = item.rendererBoxes[i];
                if (box?.corners == null)
                {
                    continue;
                }

                for (int j = 0; j < box.corners.Count; j++)
                {
                    Vector3 local = Vector3.Scale(box.corners[j].ToVector3(), scale);
                    Vector3 world = position + LhExportRotationMath.RotatePoint(rotation, local);
                    if (!any)
                    {
                        min = max = world;
                        any = true;
                    }
                    else
                    {
                        min = Vector3.Min(min, world);
                        max = Vector3.Max(max, world);
                    }
                }
            }
        }

        if (any)
        {
            return new Bounds((min + max) * 0.5f, max - min);
        }

        Vector3 size = Vector3.Scale(item.boundsSize.ToVector3(), scale);
        if (size.sqrMagnitude <= 0.000001f)
        {
            size = Vector3.one;
        }

        return new Bounds(position, size);
    }

    public static string NewWallId()
    {
        return Guid.NewGuid().ToString("N");
    }

    private static float FlatLength(Vector3 start, Vector3 end)
    {
        Vector3 delta = end - start;
        delta.y = 0f;
        return delta.magnitude;
    }

    private static List<Vector3> ToVectors(List<LhWorkVector3Dto> points)
    {
        var results = new List<Vector3>();
        if (points != null)
        {
            for (int i = 0; i < points.Count; i++)
            {
                results.Add(points[i].ToVector3());
            }
        }

        return results;
    }

    // A deep copy, so the normalisation steps leave the caller's work state alone.
    private static LhWorkStateDto CloneState(LhWorkStateDto source)
    {
        var copy = new LhWorkStateDto { version = source.version };
        if (source.walls != null)
        {
            foreach (LhWorkWallDto wall in source.walls)
            {
                copy.walls.Add(wall == null ? null : new LhWorkWallDto
                {
                    id = wall.id,
                    name = wall.name,
                    start = wall.start,
                    end = wall.end,
                    thickness = wall.thickness,
                    height = wall.height,
                    centerY = wall.centerY,
                    textureCode = wall.textureCode,
                    startVertexId = wall.startVertexId,
                    endVertexId = wall.endVertexId,
                    suppressStartHandle = wall.suppressStartHandle,
                    suppressEndHandle = wall.suppressEndHandle,
                    startSplitPoint = wall.startSplitPoint,
                    endSplitPoint = wall.endSplitPoint,
                    openings = CloneOpenings(wall.openings),
                });
            }
        }

        if (source.rooms != null)
        {
            foreach (LhWorkRoomDto room in source.rooms)
            {
                copy.rooms.Add(room == null ? null : new LhWorkRoomDto
                {
                    name = room.name,
                    roomTypeKey = room.roomTypeKey,
                    roomCode = room.roomCode,
                    roomNativeCode = room.roomNativeCode,
                    floorTextureCode = room.floorTextureCode,
                    ceilingTextureCode = room.ceilingTextureCode,
                    isManualRoom = room.isManualRoom,
                    placementOffset = room.placementOffset,
                    boundaryVertices = room.boundaryVertices != null ? new List<LhWorkVector3Dto>(room.boundaryVertices) : null,
                    wallIds = room.wallIds != null ? new List<string>(room.wallIds) : null,
                    manualWallSelectionEnabled = room.manualWallSelectionEnabled,
                    manualWallIds = room.manualWallIds != null ? new List<string>(room.manualWallIds) : null,
                    baseboardMode = room.baseboardMode,
                    baseboardExcludedWallIds = room.baseboardExcludedWallIds != null ? new List<string>(room.baseboardExcludedWallIds) : null,
                });
            }
        }

        if (source.furniture != null)
        {
            foreach (LhWorkFurnitureDto item in source.furniture)
            {
                LhWorkFurnitureDto clone = null;
                if (item != null)
                {
                    clone = new LhWorkFurnitureDto
                    {
                        catalogCode = item.catalogCode,
                        exportCode = item.exportCode,
                        nativeCode = item.nativeCode,
                        name = item.name,
                        furnishLocationCode = item.furnishLocationCode,
                        position = item.position,
                        eulerAngles = item.eulerAngles,
                        localScale = item.localScale,
                        isPlaced = item.isPlaced,
                        roomName = item.roomName,
                        defects = null,
                    };
                    if (item.defects != null)
                    {
                        clone.defects = new List<LhWorkFurnitureDefectDto>();
                        foreach (LhWorkFurnitureDefectDto defect in item.defects)
                        {
                            clone.defects.Add(defect == null ? null : new LhWorkFurnitureDefectDto { mntnCd = defect.mntnCd, locCd = defect.locCd, mtrlCd = defect.mtrlCd });
                        }
                    }
                }

                copy.furniture.Add(clone);
            }
        }

        return copy;
    }

    private static List<LhWorkOpeningDto> CloneOpenings(List<LhWorkOpeningDto> openings)
    {
        if (openings == null)
        {
            return null;
        }

        var copies = new List<LhWorkOpeningDto>(openings.Count);
        foreach (LhWorkOpeningDto opening in openings)
        {
            copies.Add(opening == null ? null : new LhWorkOpeningDto
            {
                type = opening.type,
                doorTypeKey = opening.doorTypeKey,
                windowTypeKey = opening.windowTypeKey,
                prefabKey = opening.prefabKey,
                doorOpensRight = opening.doorOpensRight,
                doorVerticalFlip = opening.doorVerticalFlip,
                facingMode = opening.facingMode,
                centerDistance = opening.centerDistance,
                width = opening.width,
                height = opening.height,
                depth = opening.depth,
                bottomY = opening.bottomY,
            });
        }

        return copies;
    }
}
