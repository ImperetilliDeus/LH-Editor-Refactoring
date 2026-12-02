using System.Collections.Generic;
using UnityEngine;

// The mesh of a room's baseboards: a box per run with its back against the wall and its bottom on the floor.
// Only the front, top and end faces are emitted because the back and bottom are never visible. Entrance
// threshold stones use the same boxes lying flat, with their back face too since no wall hides it.
// The editor view and the viewer export both build from here, so they show the same boards.
public static class BaseboardMeshGeometry
{
    private const float MetersPerUnit = 0.1f;

    // Appends the boards with vertices relative to origin. Boards start at minimumBottomY when the wall
    // starts lower, so they sit on the floor surface rather than under it.
    public static void AppendRuns(
        IReadOnlyList<BaseboardRun> runs,
        float height,
        float thickness,
        float minimumBottomY,
        Vector3 origin,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> triangles,
        bool includeBackFace = false)
    {
        if (runs == null || height <= 0f || thickness <= 0f)
        {
            return;
        }

        for (int i = 0; i < runs.Count; i++)
        {
            AppendRun(runs[i], height, thickness, minimumBottomY, origin, vertices, normals, uvs, triangles, includeBackFace);
        }
    }

    private static void AppendRun(
        BaseboardRun run,
        float height,
        float thickness,
        float minimumBottomY,
        Vector3 origin,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> triangles,
        bool includeBackFace)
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

        AppendQuad(frontStart + down, frontEnd + down, frontEnd + up, frontStart + up, inward, u, v, vertices, normals, uvs, triangles);
        AppendQuad(backStart + up, backEnd + up, frontEnd + up, frontStart + up, Vector3.up, u, w, vertices, normals, uvs, triangles);
        AppendQuad(backStart + down, frontStart + down, frontStart + up, backStart + up, -direction, w, v, vertices, normals, uvs, triangles);
        AppendQuad(frontEnd + down, backEnd + down, backEnd + up, frontEnd + up, direction, w, v, vertices, normals, uvs, triangles);
        if (includeBackFace)
        {
            AppendQuad(backEnd + down, backStart + down, backStart + up, backEnd + up, -inward, u, v, vertices, normals, uvs, triangles);
        }
    }

    // Corners go around the quad; the winding is flipped when needed so the face is visible from the normal side.
    private static void AppendQuad(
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
