using System.Collections.Generic;
using UnityEngine;

public enum WallSide
{
    None,
    Left,
    Right,
    Both,
}

// Which side of a wall, relative to its drawing direction, lies inside a room polygon.
public static class WallSideXZ
{
    // Right-hand normal of the drawing direction in XZ: (dz, 0, -dx).
    public static Vector3 RightNormal(Vector3 wallDirection)
    {
        Vector3 normal = new Vector3(wallDirection.z, 0f, -wallDirection.x);
        float length = normal.magnitude;
        return length > 0.000001f ? normal / length : Vector3.zero;
    }

    // Probes probeOffset to the left and right of point and reports which probes fall inside any polygon.
    public static WallSide ResolveRoomSide(
        Vector3 point,
        Vector3 wallDirection,
        float probeOffset,
        IReadOnlyList<IReadOnlyList<Vector3>> polygons)
    {
        Vector3 rightNormal = RightNormal(wallDirection);
        if (polygons == null || polygons.Count == 0 || rightNormal == Vector3.zero)
        {
            return WallSide.None;
        }

        Vector3 rightProbe = point + rightNormal * probeOffset;
        Vector3 leftProbe = point - rightNormal * probeOffset;
        bool rightInside = false;
        bool leftInside = false;
        for (int i = 0; i < polygons.Count; i++)
        {
            IReadOnlyList<Vector3> polygon = polygons[i];
            rightInside |= PolygonXZ.ContainsPoint(rightProbe, polygon);
            leftInside |= PolygonXZ.ContainsPoint(leftProbe, polygon);
        }

        if (rightInside && leftInside)
        {
            return WallSide.Both;
        }

        if (rightInside)
        {
            return WallSide.Right;
        }

        return leftInside ? WallSide.Left : WallSide.None;
    }
}
