using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Fills a Unity mesh with the baseboard (or threshold stone) geometry the core builds for the viewer export as well.
public static class BaseboardMeshBuilder
{
    public static bool Build(
        IReadOnlyList<BaseboardRun> runs,
        float height,
        float thickness,
        float minimumBottomY,
        Vector3 origin,
        Mesh mesh,
        bool includeBackFace = false)
    {
        if (mesh == null)
        {
            return false;
        }

        mesh.Clear();
        if (runs == null || runs.Count == 0)
        {
            return false;
        }

        List<Vector3> vertices = new List<Vector3>(runs.Count * 16);
        List<Vector3> normals = new List<Vector3>(runs.Count * 16);
        List<Vector2> uvs = new List<Vector2>(runs.Count * 16);
        List<int> triangles = new List<int>(runs.Count * 24);
        BaseboardMeshGeometry.AppendRuns(runs, height, thickness, minimumBottomY, origin, vertices, normals, uvs, triangles, includeBackFace);
        if (vertices.Count == 0)
        {
            return false;
        }

        mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return true;
    }
}
