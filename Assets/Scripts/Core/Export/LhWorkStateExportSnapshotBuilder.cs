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

    // Builds the export snapshot straight from a work state, without a Unity scene: it reads the replayed load
    // (LhWorkStateLoadReplay) the way LhSceneExportBuilder reads the scene. The catalog data stands in for the
    // Unity assets.
    public static class LhWorkStateExportSnapshotBuilder
    {
        // useSceneDefaults: take the texture defaults and wall top from the catalog data, as the editor app does.
        // Without it the snapshot has no texture defaults, like the golden exports made in edit-mode tests.
        public static LhWorkStateExportResult Build(LhWorkStateDto source, LhWebCatalogData catalog, bool useSceneDefaults)
        {
            catalog ??= new LhWebCatalogData();
            string error = LhWorkStateLoadReplay.Replay(
                source,
                catalog,
                useSceneDefaults ? catalog.defaultFloorTextureCode : string.Empty,
                useSceneDefaults ? catalog.defaultCeilingTextureCode : string.Empty,
                out LhWorkStateReplay replay);
            if (error.Length > 0)
            {
                return new LhWorkStateExportResult { Ok = false, Error = error };
            }

            // Baseboards follow the project's rules, not a scene default, so they are exported either way.
            var snapshot = new LhSceneExportSnapshot { StartPoint = Vector3.zero, Baseboard = ToBaseboardSettings(catalog.baseboardDefaults) };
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

            for (int i = 0; i < replay.Walls.Count; i++)
            {
                snapshot.Walls.Add(ToWallSource(replay.Walls[i], catalog));
            }

            var roomSources = new Dictionary<LhReplayedRoom, LhExportRoomSource>();
            var finalRooms = new List<LhReplayedRoom>();
            for (int i = 0; i < replay.Rooms.Count; i++)
            {
                LhReplayedRoom room = replay.Rooms[i];
                roomSources[room] = ToRoomSource(room);
                if (catalog.allowAutomaticRoomGeneration || room.Data.IsManualRoom)
                {
                    finalRooms.Add(room);
                }
            }

            ResolveOpeningFacing(snapshot, finalRooms);
            for (int i = 0; i < finalRooms.Count; i++)
            {
                LhExportRoomSource roomSource = roomSources[finalRooms[i]];
                roomSource.RoomCode = ResolveRoomCode(roomSource.Data.RoomCode, roomSource.Data.RoomTypeKey, catalog);
                snapshot.Rooms.Add(roomSource);
            }

            AddFurniture(replay, finalRooms, roomSources);
            return new LhWorkStateExportResult { Ok = true, Snapshot = snapshot };
        }

        // An explicit room code wins; otherwise the code registered for the trimmed room type name.
        public static string ResolveRoomCode(string roomCode, string roomTypeKey, LhWebCatalogData catalog)
        {
            return LhWorkStateLoadReplay.ResolveRoomCode(roomCode, roomTypeKey, catalog);
        }

        private static LhExportWallSource ToWallSource(LhReplayedWall wall, LhWebCatalogData catalog)
        {
            var source = new LhExportWallSource { Name = wall.Name };
            if (!wall.IsContainer)
            {
                source.RootWall = wall.Wall;
                source.HierarchyWalls.Add(wall.Wall);
                return source;
            }

            source.IsContainer = true;
            source.Container = wall.Container;
            for (int i = 0; i < wall.Openings.Count; i++)
            {
                source.Openings.Add(new LhExportOpeningSource { Data = wall.Openings[i], Catalog = FindOpeningType(catalog, wall.Openings[i]) });
            }

            source.HierarchyWalls.AddRange(wall.Segments);
            return source;
        }

        private static LhExportRoomSource ToRoomSource(LhReplayedRoom room)
        {
            var source = new LhExportRoomSource
            {
                Data = room.Data,
                ObjectName = room.ObjectName,
                WallSet = new List<LhExportRoomWall>(room.WallSet.Count),
            };
            for (int i = 0; i < room.WallSet.Count; i++)
            {
                source.WallSet.Add(new LhExportRoomWall { Data = room.WallSet[i].Representative, RootIndex = room.WallSet[i].RootIndex });
            }

            return source;
        }

        private static LhExportBaseboardSettings ToBaseboardSettings(LhWebBaseboardDefaults defaults)
        {
            defaults ??= new LhWebBaseboardDefaults();
            var settings = new LhExportBaseboardSettings
            {
                Height = defaults.height,
                Thickness = defaults.thickness,
                DoorCutMargin = defaults.doorCutMargin,
                ThresholdWidth = defaults.thresholdWidth,
                ThresholdHeight = defaults.thresholdHeight,
                DoorSillHeight = defaults.doorSillHeight,
            };
            if (defaults.excludedRoomTypeKeywords != null)
            {
                settings.ExcludedRoomTypeKeywords.AddRange(defaults.excludedRoomTypeKeywords);
            }

            if (defaults.entranceRoomTypeKeywords != null)
            {
                settings.EntranceRoomTypeKeywords.AddRange(defaults.entranceRoomTypeKeywords);
            }

            if (defaults.doorSillRoomTypeKeywords != null)
            {
                settings.DoorSillRoomTypeKeywords.AddRange(defaults.doorSillRoomTypeKeywords);
            }

            if (defaults.wallFinishRules != null)
            {
                settings.WallFinishRules.AddRange(defaults.wallFinishRules);
            }

            return settings;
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

        // Opening facing is settled once the rooms exist, against every remaining room outline; then the
        // opening's world transform follows OpeningVisualTransformBuilder.
        private static void ResolveOpeningFacing(LhSceneExportSnapshot snapshot, List<LhReplayedRoom> rooms)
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

        // Placed furniture goes to the export room: the load room while it survives and still holds the piece,
        // else the first remaining room that does; furniture in no room is left out.
        private static void AddFurniture(LhWorkStateReplay replay, List<LhReplayedRoom> finalRooms, Dictionary<LhReplayedRoom, LhExportRoomSource> roomSources)
        {
            for (int i = 0; i < replay.Furniture.Count; i++)
            {
                LhReplayedFurniture piece = replay.Furniture[i];
                if (!piece.Dto.isPlaced)
                {
                    continue;
                }

                LhReplayedRoom current = finalRooms.Contains(piece.LoadRoom) ? piece.LoadRoom : null;
                LhReplayedRoom exportRoom = LhWorkStateLoadReplay.ResolveRoom(current, finalRooms, piece.WorldBounds, piece.Position);
                if (exportRoom == null)
                {
                    continue;
                }

                var source = new LhExportFurnitureSource
                {
                    Name = piece.Name,
                    ExportCode = FurnitureCatalogRules.ResolveExportCode(piece.Item.exportCode, piece.Item.code),
                    NativeCode = piece.Item.nativeCode ?? string.Empty,
                    Position = piece.Position - exportRoom.Position,
                    EulerAngles = LhExportRotationMath.Instance.EulerAngles(LhExportRotationMath.Euler(piece.EulerAngles)),
                    LocalScale = piece.LocalScale,
                };
                source.Defects.AddRange(piece.Defects);
                roomSources[exportRoom].Furniture.Add(source);
            }
        }
    }
}
