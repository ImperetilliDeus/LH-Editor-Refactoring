using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public static partial class LhSceneExportAssembler
    {
        // The room's threshold stones and door sills as one room-local mesh standing on the exported floor, built as
        // the editor view builds them: an entrance's strips along its open boundary with other rooms
        // (EntranceThresholdLayoutXZ), and a sill under each door of a room such as a bathroom (DoorSillLayoutXZ).
        // Rooms with neither, and every room when the snapshot carries no baseboard rules, export an empty mesh.
        private static LhSurfaceDto BuildThresholdSurface(int roomIndex, Vector3 roomPosition, float floorWorldY, BuildContext context)
        {
            LhDtoFactory.FillTransform(Vector3.zero, Vector3.zero, Vector3.one, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);
            var surface = new LhSurfaceDto
            {
                position = position,
                angle = angle,
                scale = scale,
                meshType = 0,
                mesh = LhSurfaceMesh.Empty(),
                texture = string.Empty,
            };

            LhExportBaseboardSettings settings = context.baseboardSettings;
            RoomData roomData = context.rooms[roomIndex].Data;
            if (settings == null || context.baseboardWalls == null || roomData == null)
            {
                return surface;
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            if (settings.ThresholdWidth > 0f
                && settings.ThresholdHeight > 0f
                && BaseboardRules.IsEntrance(roomData.RoomTypeKey, roomData.RoomName, settings.EntranceRoomTypeKeywords))
            {
                var others = new List<IReadOnlyList<Vector3>>();
                for (int i = 0; i < context.rooms.Count; i++)
                {
                    RoomData other = context.rooms[i].Data;
                    if (i != roomIndex && other != null)
                    {
                        others.Add(other.BoundaryVertices);
                    }
                }

                var strips = new List<BaseboardRun>();
                EntranceThresholdLayoutXZ.BuildStrips(roomData.BoundaryVertices, others, context.baseboardWalls.Inputs, strips);
                BaseboardMeshGeometry.AppendRuns(
                    strips,
                    settings.ThresholdHeight,
                    settings.ThresholdWidth,
                    floorWorldY,
                    roomPosition,
                    vertices,
                    normals,
                    uvs,
                    triangles,
                    includeBackFace: true);
            }

            AppendDoorSills(roomIndex, roomPosition, floorWorldY, context, vertices, normals, uvs, triangles);
            if (vertices.Count == 0)
            {
                return surface;
            }

            surface.meshType = 1;
            for (int i = 0; i < vertices.Count; i++)
            {
                surface.mesh.vertices.Add(LhVector3Dto.FromVector3(vertices[i]));
                surface.mesh.normals.Add(LhVector3Dto.FromVector3(normals[i]));
                surface.mesh.uvs.Add(LhVector2Dto.FromVector2(uvs[i]));
            }

            surface.mesh.triangles.AddRange(triangles);
            return surface;
        }

        private static void AppendDoorSills(
            int roomIndex,
            Vector3 roomPosition,
            float floorWorldY,
            BuildContext context,
            List<Vector3> vertices,
            List<Vector3> normals,
            List<Vector2> uvs,
            List<int> triangles)
        {
            LhExportBaseboardSettings settings = context.baseboardSettings;
            if (settings.DoorSillHeight <= 0f)
            {
                return;
            }

            var polygons = new List<IReadOnlyList<Vector3>>(context.rooms.Count);
            var sillRooms = new List<bool>(context.rooms.Count);
            for (int i = 0; i < context.rooms.Count; i++)
            {
                RoomData data = context.rooms[i].Data;
                polygons.Add(data?.BoundaryVertices);
                sillRooms.Add(data != null && BaseboardRules.HasDoorSill(data.RoomTypeKey, data.RoomName, settings.DoorSillRoomTypeKeywords));
            }

            var sills = new List<DoorSill>();
            DoorSillLayoutXZ.BuildSills(roomIndex, polygons, sillRooms, context.baseboardWalls.Inputs, sills);
            var run = new List<BaseboardRun>(1) { default };
            for (int i = 0; i < sills.Count; i++)
            {
                run[0] = sills[i].Run;
                BaseboardMeshGeometry.AppendRuns(
                    run,
                    settings.DoorSillHeight,
                    sills[i].Depth,
                    floorWorldY,
                    roomPosition,
                    vertices,
                    normals,
                    uvs,
                    triangles,
                    includeBackFace: true);
            }
        }
    }
}
