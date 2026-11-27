using UnityEngine;

// Point checks on the XZ floor plane.
public static class PointXZ
{
    public static bool IsFinite(Vector3 point)
    {
        return IsFinite(point.x) && IsFinite(point.y) && IsFinite(point.z);
    }

    public static float DistanceSqr(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
