using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Export
{
    public sealed class LhWorkStateExportResult
    {
        public bool Ok;
        public string Error = string.Empty;
        public LhSceneExportSnapshot Snapshot;
    }

    // Builds the export snapshot straight from a work state, without a Unity scene: it replays what the editor does
    // when it loads a .lhscene (LhWorkStateLoader in edit mode, as the golden exports were made) and what
    // LhSceneExportBuilder then reads from the scene. The catalog data stands in for the Unity assets.
    public static class LhWorkStateExportSnapshotBuilder
    {
        private const float MinimumWallLength = GeometryTolerance.MinimumWallLength;

        // useSceneDefaults: take the texture defaults and wall top from the catalog data, as the editor app does.
        // Without it the snapshot has no texture defaults, like the golden exports made in edit-mode tests.
        public static LhWorkStateExportResult Build(LhWorkStateDto source, LhWebCatalogData catalog, bool useSceneDefaults)
        {
            catalog ??= new LhWebCatalogData();
            string error = Validate(source, catalog);
            if (error.Length > 0)
            {
                return new LhWorkStateExportResult { Ok = false, Error = error };
            }

            LhWorkStateDto state = CloneState(source);
            LhWorkStateNormalizer.Normalize(state);
            LhWorkStateFurnitureRooms.Normalize(state, room => ResolveRoomCode(room.roomCode, room.roomTypeKey, catalog));

            var snapshot = new LhSceneExportSnapshot { StartPoint = Vector3.zero };
            if (useSceneDefaults)
            {
                snapshot.DefaultWallTopY = catalog.defaultWallTopY;
                snapshot.TextureDefaults = new LhExportTextureDefaults
                {
                    Wall = catalog.defaultWallTextureCode ?? string.Empty,
                    Floor = catalog.defaultFloorTextureCode ?? string.Empty,
                    Ceiling = catalog.defaultCeilingTextureCode ?? string.Empty,
                };
            }

            var wallsById = new Dictionary<string, WallRef>(StringComparer.Ordinal);
            AddWalls(state.walls, catalog, snapshot, wallsById);

            var defaults = useSceneDefaults ? snapshot.TextureDefaults : null;
            List<RoomBuild> allRooms = BuildRooms(state.rooms, wallsById, defaults);
            var finalRooms = new List<RoomBuild>();
            for (int i = 0; i < allRooms.Count; i++)
            {
                if (catalog.allowAutomaticRoomGeneration || allRooms[i].Source.Data.IsManualRoom)
                {
                    finalRooms.Add(allRooms[i]);
                }
            }

            ResolveOpeningFacing(snapshot, finalRooms);
            for (int i = 0; i < finalRooms.Count; i++)
            {
                finalRooms[i].Source.RoomCode = ResolveRoomCode(finalRooms[i].Source.Data.RoomCode, finalRooms[i].Source.Data.RoomTypeKey, catalog);
                snapshot.Rooms.Add(finalRooms[i].Source);
            }

            AddFurniture(state.furniture, catalog, allRooms, finalRooms);
            return new LhWorkStateExportResult { Ok = true, Snapshot = snapshot };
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

        private sealed class WallRef
        {
            public WallData Data;
            public int RootIndex;
        }

        private sealed class RoomBuild
        {
            public LhExportRoomSource Source;
            public List<Vector3> Outline;
            public Vector3 Position;
        }

        private static void AddWalls(List<LhWorkWallDto> walls, LhWebCatalogData catalog, LhSceneExportSnapshot snapshot, Dictionary<string, WallRef> wallsById)
        {
            if (walls == null)
            {
                return;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                LhWorkWallDto wallDto = walls[i];
                var source = new LhExportWallSource { Name = WallNames.RootName(i, walls.Count) };
                WallData representative = LhWorkStateNormalizer.HasOpenings(wallDto)
                    ? AddContainer(wallDto, catalog, source)
                    : AddStandalone(wallDto, source);
                snapshot.Walls.Add(source);
                if (representative != null && !string.IsNullOrWhiteSpace(representative.id))
                {
                    wallsById[representative.id] = new WallRef { Data = representative, RootIndex = i };
                }
            }
        }

        private static WallData AddStandalone(LhWorkWallDto wallDto, LhExportWallSource source)
        {
            var data = new WallData(wallDto.start.ToVector3(), wallDto.end.ToVector3(), wallDto.thickness, wallDto.height, wallDto.centerY)
            {
                id = wallDto.id ?? string.Empty,
                TextureCode = wallDto.textureCode ?? string.Empty,
            };

            // Wall.EnsureWallId gives a wall without an id a fresh one.
            if (string.IsNullOrEmpty(data.id))
            {
                data.id = Guid.NewGuid().ToString("N");
            }

            source.RootWall = data;
            source.HierarchyWalls.Add(data);
            return data;
        }

        // The container's walls are the planned segments (pieces shorter than the minimum are not built); the first
        // solid segment takes the saved wall id, as ResolveRepresentativeWall does in edit mode.
        private static WallData AddContainer(LhWorkWallDto wallDto, LhWebCatalogData catalog, LhExportWallSource source)
        {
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
            source.IsContainer = true;
            source.Container = container;

            var openings = new List<OpeningData>();
            for (int i = 0; i < wallDto.openings.Count; i++)
            {
                if (wallDto.openings[i] != null)
                {
                    openings.Add(ToOpeningData(wallDto.openings[i]));
                }
            }

            openings.Sort((left, right) => left.centerDistance.CompareTo(right.centerDistance));
            for (int i = 0; i < openings.Count; i++)
            {
                source.Openings.Add(new LhExportOpeningSource { Data = openings[i], Catalog = FindOpeningType(catalog, openings[i]) });
            }

            var plans = new List<OpeningWallSegmentPlan>();
            OpeningSegmentPlanner.PlanRebuild(container, openings, plans);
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
                source.HierarchyWalls.Add(segment);
                if (firstSolid == null && !plans[i].isOpeningSpan)
                {
                    firstSolid = segment;
                }
            }

            WallData representative = firstSolid ?? (source.HierarchyWalls.Count > 0 ? source.HierarchyWalls[0] : null);
            if (representative != null && !string.IsNullOrWhiteSpace(wallDto.id))
            {
                representative.id = wallDto.id;
            }

            return representative;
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

        // First catalog entry of the opening's type whose key matches its own type's key.
        private static LhExportOpeningCatalogInfo FindOpeningType(LhWebCatalogData catalog, OpeningData opening)
        {
            string key = opening.type == OpeningPlacementType.Door ? opening.doorTypeKey : opening.windowTypeKey;
            string typeName = opening.type.ToString();
            if (!string.IsNullOrWhiteSpace(key) && catalog.openingTypes != null)
            {
                for (int i = 0; i < catalog.openingTypes.Count; i++)
                {
                    LhWebOpeningType entry = catalog.openingTypes[i];
                    if (entry != null &&
                        string.Equals(entry.openingType, typeName, StringComparison.Ordinal) &&
                        string.Equals(entry.typeKey, key, StringComparison.Ordinal))
                    {
                        return new LhExportOpeningCatalogInfo
                        {
                            Found = true,
                            UseParametricModel = entry.useParametricModel,
                            ParametricProfileKey = entry.parametricProfileKey ?? string.Empty,
                            AuthoredSize = entry.authoredSize.ToVector3(),
                            ModelLayoutKind = entry.modelLayoutKind ?? "Auto",
                            CollisionPolicy = entry.collisionPolicy ?? "Auto",
                            Selectable = entry.selectable,
                        };
                    }
                }
            }

            return new LhExportOpeningCatalogInfo();
        }

        private static List<RoomBuild> BuildRooms(List<LhWorkRoomDto> rooms, Dictionary<string, WallRef> wallsById, LhExportTextureDefaults defaults)
        {
            var results = new List<RoomBuild>();
            if (rooms == null)
            {
                return results;
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                LhWorkRoomDto roomDto = rooms[i];
                List<Vector3> sanitized = PolygonUtility.CreateSanitizedPolygonCopy(ToVectors(roomDto.boundaryVertices));
                if (!RoomPolygonValidationUtility.IsValidPolygon(sanitized))
                {
                    continue;
                }

                var wallSet = new List<WallRef>();
                if (roomDto.wallIds != null)
                {
                    for (int j = 0; j < roomDto.wallIds.Count; j++)
                    {
                        string wallId = roomDto.wallIds[j];
                        if (!string.IsNullOrWhiteSpace(wallId) && wallsById.TryGetValue(wallId, out WallRef wall) && !wallSet.Contains(wall))
                        {
                            wallSet.Add(wall);
                        }
                    }
                }

                var data = new RoomData();
                var ids = new List<string>();
                for (int j = 0; j < wallSet.Count; j++)
                {
                    if (!string.IsNullOrWhiteSpace(wallSet[j].Data.id))
                    {
                        ids.Add(wallSet[j].Data.id);
                    }
                }

                data.ApplyLayout(PolygonUtility.CreateSanitizedPolygonCopy(sanitized), PolygonUtility.CalculateGeometry(sanitized), ids, roomDto.isManualRoom);
                data.PlacementOffset = roomDto.placementOffset.ToVector3();
                data.RoomName = roomDto.name ?? string.Empty;
                data.RoomTypeKey = roomDto.roomTypeKey ?? string.Empty;
                data.RoomCode = roomDto.roomCode ?? string.Empty;
                data.RoomNativeCode = roomDto.roomNativeCode ?? string.Empty;
                data.FloorTextureCode = RoomTextureCodes.Effective(roomDto.floorTextureCode, defaults != null ? defaults.Floor : string.Empty);
                data.CeilingTextureCode = RoomTextureCodes.Effective(roomDto.ceilingTextureCode, defaults != null ? defaults.Ceiling : string.Empty);
                if (roomDto.manualWallSelectionEnabled)
                {
                    data.SetManualWallIds(FilterResolvableWallIds(roomDto.manualWallIds, wallsById));
                }
                else
                {
                    data.ClearManualWallSelection();
                }

                var source = new LhExportRoomSource
                {
                    Data = data,
                    ObjectName = WallNames.RoomObjectName(results.Count),
                    WallSet = new List<LhExportRoomWall>(wallSet.Count),
                };
                for (int j = 0; j < wallSet.Count; j++)
                {
                    source.WallSet.Add(new LhExportRoomWall { Data = wallSet[j].Data, RootIndex = wallSet[j].RootIndex });
                }

                results.Add(new RoomBuild
                {
                    Source = source,
                    Outline = new List<Vector3>(data.BoundaryVertices),
                    Position = data.Geometry.Center + data.PlacementOffset,
                });
            }

            return results;
        }

        private static List<string> FilterResolvableWallIds(IReadOnlyList<string> wallIds, Dictionary<string, WallRef> wallsById)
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

        // Opening facing is settled once the rooms exist, against every remaining room outline; then the
        // opening's world transform follows OpeningVisualTransformBuilder.
        private static void ResolveOpeningFacing(LhSceneExportSnapshot snapshot, List<RoomBuild> rooms)
        {
            var polygons = new List<IReadOnlyList<Vector3>>();
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Outline.Count >= 3)
                {
                    polygons.Add(rooms[i].Outline);
                }
            }

            for (int i = 0; i < snapshot.Walls.Count; i++)
            {
                LhExportWallSource wall = snapshot.Walls[i];
                if (!wall.IsContainer)
                {
                    continue;
                }

                Vector3 direction = wall.Container.WallDirection;
                LhExportRotation along = LhExportRotationMath.LookRotation(direction);
                for (int j = 0; j < wall.Openings.Count; j++)
                {
                    LhExportOpeningSource opening = wall.Openings[j];
                    OpeningData data = opening.Data;
                    opening.IsFacingFlipped = OpeningFacing.ResolveFlipped(wall.Container, data.facingMode, data.centerDistance, polygons);
                    Vector3 center = wall.Container.WallStart + direction * data.centerDistance;
                    opening.Position = new Vector3(center.x, data.bottomY + data.height * 0.5f, center.z);
                    opening.Rotation = opening.IsFacingFlipped
                        ? LhExportRotationMath.Combine(along, LhExportRotationMath.Euler(new Vector3(0f, 180f, 0f)))
                        : along;
                    opening.LossyScale = new Vector3(data.depth, data.height, data.width);
                }
            }
        }

        private static void AddFurniture(List<LhWorkFurnitureDto> furniture, LhWebCatalogData catalog, List<RoomBuild> allRooms, List<RoomBuild> finalRooms)
        {
            if (furniture == null)
            {
                return;
            }

            var roomsByName = new Dictionary<string, RoomBuild>(StringComparer.Ordinal);
            for (int i = 0; i < allRooms.Count; i++)
            {
                AddRoomAlias(roomsByName, allRooms[i].Source.Data.RoomName, allRooms[i]);
                AddRoomAlias(roomsByName, allRooms[i].Source.ObjectName, allRooms[i]);
            }

            for (int i = 0; i < furniture.Count; i++)
            {
                LhWorkFurnitureDto furnitureDto = furniture[i];
                LhWebFurnitureItem item = FindFurniture(catalog, furnitureDto);
                if (item == null || string.IsNullOrEmpty(item.prefabName))
                {
                    continue;
                }

                Vector3 position = furnitureDto.position.ToVector3();
                Vector3 eulerAngles = furnitureDto.eulerAngles.ToVector3();
                Vector3 scale = furnitureDto.localScale.ToVector3();
                Bounds bounds = FurnitureWorldBounds(item, position, eulerAngles, scale);

                var defects = new List<FurnitureDefectCatalogEntry>();
                if (furnitureDto.defects != null)
                {
                    for (int j = 0; j < furnitureDto.defects.Count; j++)
                    {
                        LhWorkFurnitureDefectDto defect = furnitureDto.defects[j];
                        if (defect != null)
                        {
                            defects.Add(FurnitureDefects.Create(defect.mntnCd, defect.locCd, defect.mtrlCd));
                        }
                    }
                }
                else
                {
                    FurnitureDefects.CopyInto(item.defects, defects);
                }

                // Load: the saved room is kept while the piece is inside it, else the first room containing it
                // (all rooms exist at that point), else the saved room; its room code goes onto the defects.
                bool hasNamedRoom = !string.IsNullOrWhiteSpace(furnitureDto.roomName) && roomsByName.TryGetValue(furnitureDto.roomName, out _);
                RoomBuild namedRoom = hasNamedRoom ? roomsByName[furnitureDto.roomName] : null;
                RoomBuild loadRoom = ResolveRoom(namedRoom, allRooms, bounds, position) ?? namedRoom;
                if (loadRoom != null)
                {
                    string loadRoomCode = ResolveRoomCode(loadRoom.Source.Data.RoomCode, loadRoom.Source.Data.RoomTypeKey, catalog);
                    if (!string.IsNullOrWhiteSpace(loadRoomCode))
                    {
                        defects = FurnitureDefects.WithRoomCode(defects, loadRoomCode);
                    }
                }

                if (!furnitureDto.isPlaced)
                {
                    continue;
                }

                // Export: the same rule over the rooms that survived the load, keeping the load room.
                RoomBuild exportRoom = ResolveRoom(finalRooms.Contains(loadRoom) ? loadRoom : null, finalRooms, bounds, position);
                if (exportRoom == null)
                {
                    continue;
                }

                var source = new LhExportFurnitureSource
                {
                    Name = string.IsNullOrWhiteSpace(furnitureDto.name) ? item.prefabName : furnitureDto.name,
                    ExportCode = FurnitureCatalogRules.ResolveExportCode(item.exportCode, item.code),
                    NativeCode = item.nativeCode ?? string.Empty,
                    Position = position - exportRoom.Position,
                    EulerAngles = LhExportRotationMath.Instance.EulerAngles(LhExportRotationMath.Euler(eulerAngles)),
                    LocalScale = scale,
                };
                source.Defects.AddRange(defects);
                exportRoom.Source.Furniture.Add(source);
            }
        }

        private static void AddRoomAlias(Dictionary<string, RoomBuild> roomsByName, string name, RoomBuild room)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                roomsByName[name] = room;
            }
        }

        // FurnitureRoomResolver: the current room while it still contains the piece, else the first room that does.
        private static RoomBuild ResolveRoom(RoomBuild current, List<RoomBuild> rooms, Bounds bounds, Vector3 position)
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

        private static LhWebFurnitureItem FindFurniture(LhWebCatalogData catalog, LhWorkFurnitureDto furnitureDto)
        {
            if (catalog.furniture == null || furnitureDto == null)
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
}
