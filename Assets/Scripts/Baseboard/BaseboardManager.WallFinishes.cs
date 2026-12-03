using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class BaseboardManager
{
    private readonly List<WallFinishQuad> finishQuads = new List<WallFinishQuad>();
    private readonly List<Vector3> finishVertices = new List<Vector3>();
    private readonly List<Vector3> finishNormals = new List<Vector3>();
    private readonly List<Vector2> finishUvs = new List<Vector2>();
    private readonly List<int> finishTriangles = new List<int>();

    // Each room whose type has a wall finish (WallFinishRules) gets its side of the walls covered in that wall
    // texture (WallFinishLayoutXZ); the viewer export carries the same faces in the room's wallFinish surface.
    private int BuildWallFinishes(int usedPieces)
    {
        RoomManager roomManagerInstance = RoomManager.Instance;
        if (roomManagerInstance == null)
        {
            return usedPieces;
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            Room room = rooms[i];
            if (room == null || room.Data == null)
            {
                continue;
            }

            string textureCode = WallFinishRules.FinishTextureCode(room.Data.RoomTypeKey, room.RoomName, settings.WallFinishRules);
            Material material = string.IsNullOrEmpty(textureCode) ? null : roomManagerInstance.ResolveWallMaterial(textureCode);
            if (material == null)
            {
                continue;
            }

            finishQuads.Clear();
            WallFinishLayoutXZ.BuildQuads(room.BoundaryVertices, wallInputs, finishQuads);
            finishVertices.Clear();
            finishNormals.Clear();
            finishUvs.Clear();
            finishTriangles.Clear();
            WallFinishLayoutXZ.AppendMesh(finishQuads, Vector3.zero, finishVertices, finishNormals, finishUvs, finishTriangles);
            if (finishVertices.Count == 0)
            {
                continue;
            }

            MeshFilter piece = GetOrCreatePiece(usedPieces);
            Mesh mesh = piece.sharedMesh;
            mesh.Clear();
            mesh.indexFormat = finishVertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(finishVertices);
            mesh.SetNormals(finishNormals);
            mesh.SetUVs(0, finishUvs);
            mesh.SetTriangles(finishTriangles, 0);
            mesh.RecalculateBounds();

            piece.gameObject.name = $"WallFinish_{room.RoomName}";
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
            piece.gameObject.SetActive(true);
            usedPieces++;
        }

        finishQuads.Clear();
        return usedPieces;
    }
}
