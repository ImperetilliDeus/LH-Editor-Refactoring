using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public static partial class LhSceneExportAssembler
    {
        // An entrance's threshold stones as a room-local mesh standing on the exported floor: strips along the open
        // boundary with other rooms (EntranceThresholdLayoutXZ), built as the editor view builds them. Other rooms,
        // and every room when the snapshot carries no baseboard rules, export an empty mesh.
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
            if (settings == null
                || context.baseboardWalls == null
                || roomData == null
                || settings.ThresholdWidth <= 0f
                || settings.ThresholdHeight <= 0f
                || !BaseboardRules.IsEntrance(roomData.RoomTypeKey, roomData.RoomName, settings.EntranceRoomTypeKeywords))
            {
                return surface;
            }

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
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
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
    }
}
