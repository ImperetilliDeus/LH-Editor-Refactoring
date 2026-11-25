using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Builds one mesh out of baseboard runs: a box per run with its back against the wall and its bottom on the floor.
// Only the front, top and end faces are emitted because the back and bottom are never visible.
public static class BaseboardMeshBuilder
{
    private const float MetersPerUnit = 0.1f;

    public static bool Build(
        IReadOnlyList<BaseboardRun> runs,
        float height,
        float thickness,
        float minimumBottomY,
        Vector3 origin,
        Mesh mesh)
    {
        if (mesh == null)
        {
            return false;
        }

        mesh.Clear();
        if (runs == null || runs.Count == 0 || height <= 0f || thickness <= 0f)
        {
            return false;
        }

        List<Vector3> vertices = new List<Vector3>(runs.Count * 16);
        List<Vector3> normals = new List<Vector3>(runs.Count * 16);
        List<Vector2> uvs = new List<Vector2>(runs.Count * 16);
        List<int> triangles = new List<int>(runs.Count * 24);
        for (int i = 0; i < runs.Count; i++)
        {
            AddRun(runs[i], height, thickness, minimumBottomY, origin, vertices, normals, uvs, triangles);
        }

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

    private static void AddRun(
        BaseboardRun run,
        float height,
        float thickness,
        float minimumBottomY,
        Vector3 origin,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> triangles)
    {
        Vector3 along = run.End - run.Start;
        along.y = 0f;
        float length = along.magnitude;
        if (length < GeometryTolerance.MinimumWallLength)
        {
            return;
        }

        Vector3 direction = along / length;
        Vector3 inward = new Vector3(run.InwardNormal.x, 0f, run.InwardNormal.z).normalized;
        float bottom = Mathf.Max(run.BottomY, minimumBottomY);
        float top = bottom + height;

        Vector3 backStart = new Vector3(run.Start.x, 0f, run.Start.z) - origin;
        Vector3 backEnd = backStart + along;
        Vector3 frontStart = backStart + inward * thickness;
        Vector3 frontEnd = backEnd + inward * thickness;
        Vector3 down = Vector3.up * bottom;
        Vector3 up = Vector3.up * top;
        float u = length * MetersPerUnit;
        float v = height * MetersPerUnit;
        float w = thickness * MetersPerUnit;

        AddQuad(frontStart + down, frontEnd + down, frontEnd + up, frontStart + up, inward, u, v, vertices, normals, uvs, triangles);
        AddQuad(backStart + up, backEnd + up, frontEnd + up, frontStart + up, Vector3.up, u, w, vertices, normals, uvs, triangles);
        AddQuad(backStart + down, frontStart + down, frontStart + up, backStart + up, -direction, w, v, vertices, normals, uvs, triangles);
        AddQuad(frontEnd + down, backEnd + down, backEnd + up, frontEnd + up, direction, w, v, vertices, normals, uvs, triangles);
    }

    // Corners go around the quad; the winding is flipped when needed so the face is visible from the normal side.
    private static void AddQuad(
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d,
        Vector3 normal,
        float uSize,
        float vSize,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> triangles)
    {
        int index = vertices.Count;
        vertices.Add(a);
        vertices.Add(b);
        vertices.Add(c);
        vertices.Add(d);
        for (int i = 0; i < 4; i++)
        {
            normals.Add(normal);
        }

        uvs.Add(new Vector2(0f, 0f));
        uvs.Add(new Vector2(uSize, 0f));
        uvs.Add(new Vector2(uSize, vSize));
        uvs.Add(new Vector2(0f, vSize));

        // Unity treats a triangle as front-facing toward Cross(b - a, c - a).
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f)
        {
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
            triangles.Add(index);
            triangles.Add(index + 2);
            triangles.Add(index + 3);
        }
        else
        {
            triangles.Add(index);
            triangles.Add(index + 2);
            triangles.Add(index + 1);
            triangles.Add(index);
            triangles.Add(index + 3);
            triangles.Add(index + 2);
        }
    }
}
