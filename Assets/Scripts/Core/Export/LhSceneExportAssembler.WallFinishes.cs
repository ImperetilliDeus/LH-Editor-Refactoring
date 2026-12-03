using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public static partial class LhSceneExportAssembler
    {
        // The room's wall finish (WallFinishLayoutXZ) as a room-local mesh with the finish's wall texture code, built
        // as the editor view builds it. Rooms whose type gets no finish, and every room when the snapshot carries no
        // baseboard rules, export an empty mesh.
        private static LhSurfaceDto BuildWallFinishSurface(LhExportRoomSource room, Vector3 roomPosition, BuildContext context)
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
            RoomData roomData = room.Data;
            if (settings == null || context.baseboardWalls == null || roomData == null)
            {
                return surface;
            }

            string textureCode = WallFinishRules.FinishTextureCode(roomData.RoomTypeKey, roomData.RoomName, settings.WallFinishRules);
            if (string.IsNullOrEmpty(textureCode))
            {
                return surface;
            }

            var quads = new List<WallFinishQuad>();
            WallFinishLayoutXZ.BuildQuads(roomData.BoundaryVertices, context.baseboardWalls.Inputs, quads);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            WallFinishLayoutXZ.AppendMesh(quads, roomPosition, vertices, normals, uvs, triangles);
            if (vertices.Count == 0)
            {
                return surface;
            }

            surface.meshType = 1;
            surface.texture = textureCode;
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
