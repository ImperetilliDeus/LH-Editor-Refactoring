using UnityEngine;

internal static class HandleGeometryUtility
{
    public static bool HasValidWallHandleGeometry(Wall wall, float minimumWallLength)
    {
        if (wall == null || wall.Data == null)
        {
            return false;
        }

        Vector3 startPoint = wall.Data.startPoint;
        Vector3 endPoint = wall.Data.endPoint;
        if (!PointXZ.IsFinite(startPoint) || !PointXZ.IsFinite(endPoint))
        {
            return false;
        }

        Vector3 delta = endPoint - startPoint;
        delta.y = 0f;
        return delta.sqrMagnitude >= minimumWallLength * minimumWallLength;
    }

    public static bool HasPointerMovedBeyondThreshold(
        Vector2 currentPosition,
        Vector2 startPosition,
        float thresholdPixels)
    {
        float thresholdSqr = thresholdPixels * thresholdPixels;
        float movedSqr = (currentPosition - startPosition).sqrMagnitude;
        return movedSqr >= thresholdSqr;
    }

    public static bool TryProjectPointerToPlane(
        Camera camera,
        Vector2 pointerScreenPosition,
        Plane plane,
        float planeHeight,
        out Vector3 worldPoint)
    {
        worldPoint = Vector3.zero;
        Ray ray = EditorScreenCoordinateUtility.ScreenPointToRay(camera, pointerScreenPosition);
        if (!plane.Raycast(ray, out float enter))
        {
            return false;
        }

        worldPoint = ray.GetPoint(enter);
        worldPoint.y = planeHeight;
        return true;
    }
}
