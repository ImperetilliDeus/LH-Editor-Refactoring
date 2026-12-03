using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public static partial class LhSceneExportAssembler
    {
        private static List<LhRoomDto> BuildRooms(LhSceneExportSnapshot snapshot, BuildContext context)
        {
            var results = new List<LhRoomDto>(snapshot.Rooms.Count);
            for (int i = 0; i < snapshot.Rooms.Count; i++)
            {
                LhExportRoomSource room = snapshot.Rooms[i];
                RoomData roomData = room.Data;
                Vector3 roomPosition = roomData.Geometry.Center + roomData.PlacementOffset;
                LhDtoFactory.FillTransform(roomPosition, Vector3.zero, Vector3.one, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);

                var furniture = new List<LhFurnitureDto>(room.Furniture.Count);
                for (int f = 0; f < room.Furniture.Count; f++)
                {
                    LhExportFurnitureSource item = room.Furniture[f];
                    furniture.Add(new LhFurnitureDto
                    {
                        name = item.Name,
                        code = item.ExportCode ?? string.Empty,
                        nativeCode = item.NativeCode ?? string.Empty,
                        position = LhVector3Dto.FromVector3(item.Position),
                        angle = LhVector3Dto.FromVector3(item.EulerAngles),
                        scale = LhVector3Dto.FromVector3(item.LocalScale),
                        defects = BuildFurnitureDefects(item, room.RoomCode),
                    });
                }

                results.Add(new LhRoomDto
                {
                    id = BuildRoomId(room),
                    name = RoomName(room),
                    code = room.RoomCode,
                    roomTypeKey = roomData.RoomTypeKey ?? string.Empty,
                    nativeCode = roomData.RoomNativeCode ?? string.Empty,
                    position = position,
                    angle = angle,
                    scale = scale,
                    walls = BuildRoomWallReferences(room, context),
                    floor = BuildSurface(room, i, roomPosition, DefaultFloorWorldY, FloorTextureCode(room, context), false, context),
                    ceil = BuildSurface(room, i, roomPosition, CeilingWorldY(room, context), CeilingTextureCode(room, context), false, context),
                    baseboard = BuildBaseboardSurface(room, roomPosition, DefaultFloorWorldY, context),
                    threshold = BuildThresholdSurface(i, roomPosition, DefaultFloorWorldY, context),
                    wallFinish = BuildWallFinishSurface(room, roomPosition, context),
                    furnish = furniture,
                });
            }

            return results;
        }

        private static List<LhLegacyRoomDto> BuildLegacyRooms(LhSceneExportSnapshot snapshot, BuildContext context)
        {
            var results = new List<LhLegacyRoomDto>(snapshot.Rooms.Count);
            for (int i = 0; i < snapshot.Rooms.Count; i++)
            {
                LhExportRoomSource room = snapshot.Rooms[i];
                RoomData roomData = room.Data;
                Vector3 roomPosition = roomData.Geometry.Center + roomData.PlacementOffset;
                LhDtoFactory.FillTransform(roomPosition, Vector3.zero, Vector3.one, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);

                var furniture = new List<LhLegacyFurnitureDto>(room.Furniture.Count);
                for (int f = 0; f < room.Furniture.Count; f++)
                {
                    LhExportFurnitureSource item = room.Furniture[f];
                    furniture.Add(new LhLegacyFurnitureDto
                    {
                        code = item.ExportCode ?? string.Empty,
                        position = LhVector3Dto.FromVector3(item.Position),
                        angle = LhVector3Dto.FromVector3(item.EulerAngles),
                        scale = LhVector3Dto.FromVector3(item.LocalScale),
                        defects = BuildFurnitureDefects(item, room.RoomCode),
                    });
                }

                results.Add(new LhLegacyRoomDto
                {
                    name = RoomName(room),
                    code = room.RoomCode,
                    position = position,
                    angle = angle,
                    scale = scale,
                    walls = BuildRoomWallReferences(room, context),
                    floor = BuildSurface(room, i, roomPosition, LegacyFloorWorldY, FloorTextureCode(room, context), true, context, false),
                    ceil = BuildSurface(room, i, roomPosition, CeilingWorldY(room, context), CeilingTextureCode(room, context), true, context, true),
                    baseboard = BuildBaseboardSurface(room, roomPosition, LegacyFloorWorldY, context),
                    threshold = BuildThresholdSurface(i, roomPosition, LegacyFloorWorldY, context),
                    wallFinish = BuildWallFinishSurface(room, roomPosition, context),
                    furnish = furniture,
                });
            }

            return results;
        }

        private static string RoomName(LhExportRoomSource room)
        {
            return string.IsNullOrWhiteSpace(room.Data.RoomName) ? room.ObjectName : room.Data.RoomName;
        }

        private static string BuildRoomId(LhExportRoomSource room)
        {
            if (!string.IsNullOrWhiteSpace(room.RoomCode))
            {
                return $"room_{room.RoomCode}";
            }

            if (!string.IsNullOrWhiteSpace(room.ObjectName))
            {
                return $"room_{SanitizeIdToken(room.ObjectName)}";
            }

            return "room";
        }

        private static List<LhFurnitureDefectDto> BuildFurnitureDefects(LhExportFurnitureSource furniture, string roomCode)
        {
            var results = new List<LhFurnitureDefectDto>();
            for (int i = 0; i < furniture.Defects.Count; i++)
            {
                FurnitureDefectCatalogEntry entry = furniture.Defects[i];
                if (entry == null)
                {
                    continue;
                }

                results.Add(new LhFurnitureDefectDto
                {
                    mntnCd = FurnitureDefects.ExportMntnCd(roomCode, entry.mntnCd),
                    locCd = entry.locCd ?? string.Empty,
                    mtrlCd = entry.mtrlCd ?? string.Empty,
                });
            }

            return results;
        }

        // The room's own wall references mapped to export ids, skipping short walls; a room without usable
        // references falls back to the walls it was built from.
        private static List<int> BuildRoomWallReferences(LhExportRoomSource room, BuildContext context)
        {
            var results = new List<int>();
            var addedIds = new HashSet<int>();
            IReadOnlyList<string> wallIds = RoomWallReferenceIds(room.Data);
            for (int i = 0; i < wallIds.Count; i++)
            {
                string wallIdKey = wallIds[i];
                if (string.IsNullOrWhiteSpace(wallIdKey) ||
                    !context.wallIdsByDataId.TryGetValue(wallIdKey, out int wallId) ||
                    !context.wallDataById.TryGetValue(wallIdKey, out WallData wallData) ||
                    !IsReferenceable(wallData) ||
                    !addedIds.Add(wallId))
                {
                    continue;
                }

                results.Add(wallId);
            }

            if (results.Count > 0 || room.WallSet == null)
            {
                return results;
            }

            for (int i = 0; i < room.WallSet.Count; i++)
            {
                LhExportRoomWall wall = room.WallSet[i];
                if (wall == null ||
                    !IsReferenceable(wall.Data) ||
                    !context.wallIdsByRootIndex.TryGetValue(wall.RootIndex, out int wallId) ||
                    !addedIds.Add(wallId))
                {
                    continue;
                }

                results.Add(wallId);
            }

            return results;
        }

        private static IReadOnlyList<string> RoomWallReferenceIds(RoomData roomData)
        {
            IReadOnlyList<string> effectiveWallIds = roomData.EffectiveWallIds;
            if (effectiveWallIds != null && effectiveWallIds.Count > 0)
            {
                return effectiveWallIds;
            }

            return roomData.WallIds ?? (IReadOnlyList<string>)new List<string>();
        }

        // The top of the tallest wall the room refers to, else of the walls it was built from, else a default wall's
        // top above the room's floor.
        private static float CeilingWorldY(LhExportRoomSource room, BuildContext context)
        {
            RoomData roomData = room.Data;
            float bestY = roomData.Geometry.Center.y;
            bool foundWallData = false;
            IReadOnlyList<string> wallIds = RoomWallReferenceIds(roomData);
            for (int i = 0; i < wallIds.Count; i++)
            {
                string wallId = wallIds[i];
                if (string.IsNullOrWhiteSpace(wallId) || !context.wallDataById.TryGetValue(wallId, out WallData wallData))
                {
                    continue;
                }

                foundWallData = true;
                float wallTopY = WallTopY(wallData);
                if (wallTopY > bestY)
                {
                    bestY = wallTopY;
                }
            }

            if (foundWallData)
            {
                return bestY;
            }

            if (room.WallSet != null)
            {
                for (int i = 0; i < room.WallSet.Count; i++)
                {
                    WallData wallData = room.WallSet[i] != null ? room.WallSet[i].Data : null;
                    if (wallData == null)
                    {
                        continue;
                    }

                    foundWallData = true;
                    if (WallTopY(wallData) > bestY)
                    {
                        bestY = WallTopY(wallData);
                    }
                }
            }

            // Without any wall the ceiling would sit on the floor and vanish; put it where a default wall ends.
            return foundWallData ? bestY : RoomCeiling.FallbackWorldY(roomData.Geometry.Center.y, context.defaultWallTopY);
        }

        private static float WallTopY(WallData wall)
        {
            return wall.centerY + wall.height * 0.5f;
        }

        private static string FloorTextureCode(LhExportRoomSource room, BuildContext context)
        {
            return context.textureDefaults != null
                ? RoomTextureCodes.Effective(room.Data.FloorTextureCode, context.textureDefaults.Floor)
                : room.Data.FloorTextureCode ?? string.Empty;
        }

        private static string CeilingTextureCode(LhExportRoomSource room, BuildContext context)
        {
            return context.textureDefaults != null
                ? RoomTextureCodes.Effective(room.Data.CeilingTextureCode, context.textureDefaults.Ceiling)
                : room.Data.CeilingTextureCode ?? string.Empty;
        }

        private static LhSurfaceDto BuildSurface(
            LhExportRoomSource room,
            int roomIndex,
            Vector3 roomPosition,
            float worldY,
            string textureCode,
            bool legacyExact,
            BuildContext context,
            bool flipNormals = false)
        {
            IReadOnlyList<Vector3> boundaryVertices = SurfaceBoundaryVertices(room);
            Vector3 localPosition = new Vector3(0f, worldY - roomPosition.y, 0f);
            List<List<Vector3>> surfaceRegions = SurfaceRegions(roomIndex, boundaryVertices, context);
            bool useCustomMesh = surfaceRegions != null;
            Vector3 surfaceScale = useCustomMesh ? Vector3.one : SurfaceScale(boundaryVertices);
            LhDtoFactory.FillTransform(localPosition, Vector3.zero, surfaceScale, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);

            return new LhSurfaceDto
            {
                position = position,
                angle = angle,
                scale = scale,
                meshType = useCustomMesh ? 1 : 0,
                mesh = useCustomMesh
                    ? LhSurfaceMesh.FromRegions(surfaceRegions, roomPosition, flipNormals ? Vector3.down : Vector3.up, legacyExact)
                    : LhSurfaceMesh.Empty(),
                texture = textureCode ?? string.Empty,
            };
        }

        // Overlap-trimmed regions when another room covers part of this one, else the whole outline.
        private static List<List<Vector3>> SurfaceRegions(int roomIndex, IReadOnlyList<Vector3> boundaryVertices, BuildContext context)
        {
            if (context.surfaceRegionsByRoomIndex.TryGetValue(roomIndex, out List<List<Vector3>> regions))
            {
                return regions;
            }

            if (boundaryVertices == null || boundaryVertices.Count < 3)
            {
                return null;
            }

            return new List<List<Vector3>> { new List<Vector3>(boundaryVertices) };
        }

        // The stored outline, else one rebuilt from the walls the room was built from.
        private static IReadOnlyList<Vector3> SurfaceBoundaryVertices(LhExportRoomSource room)
        {
            IReadOnlyList<Vector3> boundaryVertices = room.Data.BoundaryVertices;
            if (boundaryVertices != null && boundaryVertices.Count >= 3)
            {
                return boundaryVertices;
            }

            if (room.WallSet == null || room.WallSet.Count < 3)
            {
                return boundaryVertices;
            }

            var walls = new List<WallData>(room.WallSet.Count);
            for (int i = 0; i < room.WallSet.Count; i++)
            {
                walls.Add(room.WallSet[i] != null ? room.WallSet[i].Data : null);
            }

            List<Vector3> rebuilt = LhSurfaceMesh.PolygonFromWalls(walls);
            return rebuilt != null && rebuilt.Count >= 3 ? rebuilt : boundaryVertices;
        }

        private static Vector3 SurfaceScale(IReadOnlyList<Vector3> boundaryVertices)
        {
            if (boundaryVertices == null || boundaryVertices.Count == 0)
            {
                return Vector3.one;
            }

            Vector3 min = boundaryVertices[0];
            Vector3 max = boundaryVertices[0];
            for (int i = 1; i < boundaryVertices.Count; i++)
            {
                min = Vector3.Min(min, boundaryVertices[i]);
                max = Vector3.Max(max, boundaryVertices[i]);
            }

            Vector3 size = max - min;
            if (size.x <= 0.0001f)
            {
                size.x = 1f;
            }

            if (size.z <= 0.0001f)
            {
                size.z = 1f;
            }

            return new Vector3(size.x, 1f, size.z);
        }
    }
}
