using System.Collections.Generic;
using UnityEngine;

public static class RoomCreateGeometryService
{
    private const float BoundsHeight = 0.01f;
    private const float Epsilon = 0.0001f;

    public static bool TryBuildRectanglePolygon(
        Vector3 startPoint,
        Vector3 endPoint,
        float minimumRoomWidth,
        float minimumRoomHeight,
        out List<Vector3> polygonVertices,
        out Bounds bounds)
    {
        polygonVertices = new List<Vector3>();
        float minX = Mathf.Min(startPoint.x, endPoint.x);
        float maxX = Mathf.Max(startPoint.x, endPoint.x);
        float minZ = Mathf.Min(startPoint.z, endPoint.z);
        float maxZ = Mathf.Max(startPoint.z, endPoint.z);
        float width = maxX - minX;
        float height = maxZ - minZ;
        float y = startPoint.y;

        bounds = new Bounds(
            new Vector3((minX + maxX) * 0.5f, y, (minZ + maxZ) * 0.5f),
            new Vector3(width, BoundsHeight, height));

        if (width < minimumRoomWidth || height < minimumRoomHeight)
        {
            return false;
        }

        polygonVertices.Add(new Vector3(minX, y, minZ));
        polygonVertices.Add(new Vector3(maxX, y, minZ));
        polygonVertices.Add(new Vector3(maxX, y, maxZ));
        polygonVertices.Add(new Vector3(minX, y, maxZ));
        return true;
    }

    public static bool TryGetAxisAlignedRoomBounds(
        IReadOnlyList<Vector3> vertices,
        float minimumRoomWidth,
        float minimumRoomHeight,
        out Bounds bounds)
    {
        bounds = default;
        if (vertices == null || vertices.Count != 4)
        {
            return false;
        }

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        float y = vertices[0].y;

        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 current = vertices[i];
            Vector3 next = vertices[(i + 1) % vertices.Count];
            bool horizontal = Mathf.Abs(current.z - next.z) <= Epsilon;
            bool vertical = Mathf.Abs(current.x - next.x) <= Epsilon;
            if (!horizontal && !vertical)
            {
                return false;
            }

            minX = Mathf.Min(minX, current.x);
            maxX = Mathf.Max(maxX, current.x);
            minZ = Mathf.Min(minZ, current.z);
            maxZ = Mathf.Max(maxZ, current.z);
        }

        bounds = new Bounds(
            new Vector3((minX + maxX) * 0.5f, y, (minZ + maxZ) * 0.5f),
            new Vector3(maxX - minX, BoundsHeight, maxZ - minZ));
        return bounds.size.x >= minimumRoomWidth && bounds.size.z >= minimumRoomHeight;
    }

    public static bool IsPointInsidePolygonXZ(Vector3 point, IReadOnlyList<Vector3> polygon)
    {
        bool inside = false;
        int count = polygon != null ? polygon.Count : 0;
        if (count < 3)
        {
            return false;
        }

        for (int i = 0, j = count - 1; i < count; j = i++)
        {
            Vector3 pi = polygon[i];
            Vector3 pj = polygon[j];
            bool intersects = ((pi.z > point.z) != (pj.z > point.z)) &&
                              (point.x < (pj.x - pi.x) * (point.z - pi.z) / ((pj.z - pi.z) + 0.000001f) + pi.x);
            if (intersects)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
