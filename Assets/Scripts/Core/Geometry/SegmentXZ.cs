using UnityEngine;

// Line segment helpers that ignore height (Y).
public static class SegmentXZ
{
    public static float DistancePointToSegmentSqr(Vector3 point, Vector3 startPoint, Vector3 endPoint)
    {
        Vector3 direction = endPoint - startPoint;
        direction.y = 0f;
        float lengthSqr = direction.sqrMagnitude;
        if (lengthSqr <= 0.000001f)
        {
            Vector3 offset = point - startPoint;
            offset.y = 0f;
            return offset.sqrMagnitude;
        }

        Vector3 pointOffset = point - startPoint;
        pointOffset.y = 0f;
        float t = Mathf.Clamp01(Vector3.Dot(pointOffset, direction) / lengthSqr);
        Vector3 closestPoint = startPoint + direction * t;
        Vector3 closestOffset = point - closestPoint;
        closestOffset.y = 0f;
        return closestOffset.sqrMagnitude;
    }

    // Closest point to point on the segment in XZ, clamped to the ends. The result keeps point.y; a segment shorter
    // than about 3e-4 is treated as its start point.
    public static Vector3 ClosestPoint(Vector3 point, Vector3 startPoint, Vector3 endPoint)
    {
        Vector2 p = new Vector2(point.x, point.z);
        Vector2 a = new Vector2(startPoint.x, startPoint.z);
        Vector2 b = new Vector2(endPoint.x, endPoint.z);
        Vector2 ab = b - a;
        float abSqrMagnitude = ab.sqrMagnitude;
        if (abSqrMagnitude <= 0.0000001f)
        {
            return new Vector3(startPoint.x, point.y, startPoint.z);
        }

        float t = Vector2.Dot(p - a, ab) / abSqrMagnitude;
        t = Mathf.Clamp01(t);
        Vector2 projected = a + ab * t;
        return new Vector3(projected.x, point.y, projected.y);
    }

    // Projects point onto the segment and succeeds only when the projection stays more than minimumEndDistance
    // away from both ends. The result keeps startPoint.y.
    public static bool TryProjectInteriorPoint(
        Vector3 startPoint,
        Vector3 endPoint,
        Vector3 point,
        float minimumEndDistance,
        out Vector3 projectedPoint)
    {
        projectedPoint = Vector3.zero;
        Vector3 direction = endPoint - startPoint;
        direction.y = 0f;
        float length = direction.magnitude;
        if (length <= minimumEndDistance * 2f)
        {
            return false;
        }

        direction /= length;
        float distance = Vector3.Dot(point - startPoint, direction);
        if (!LinearSpan.IsInterior(distance, length, minimumEndDistance))
        {
            return false;
        }

        projectedPoint = startPoint + direction * distance;
        projectedPoint.y = startPoint.y;
        return true;
    }

    // When desiredPoint is closer than minimumLength to anchor, pushes it out to exactly minimumLength along the
    // anchor-to-desired direction, falling back to fallbackDirection (then +X) when that direction is degenerate.
    // Returns false and leaves desiredPoint as-is when it is already far enough. The result keeps desiredPoint.y.
    public static bool TryPushFromAnchorToMinimumLength(
        Vector3 desiredPoint,
        Vector3 anchorPoint,
        Vector3 fallbackDirection,
        float minimumLength,
        out Vector3 pushedPoint)
    {
        pushedPoint = desiredPoint;

        Vector3 desiredOffset = desiredPoint - anchorPoint;
        desiredOffset.y = 0f;
        float desiredLength = desiredOffset.magnitude;
        if (desiredLength >= minimumLength - 0.0001f)
        {
            return false;
        }

        fallbackDirection.y = 0f;
        Vector3 direction = desiredLength > 0.0001f
            ? desiredOffset / desiredLength
            : (fallbackDirection.sqrMagnitude > 0.0001f ? fallbackDirection.normalized : Vector3.right);

        pushedPoint = anchorPoint + direction * minimumLength;
        pushedPoint.y = desiredPoint.y;
        return true;
    }

    // Distance of the segment midpoint along direction, measured from origin.
    public static float MidpointDistanceAlong(Vector3 startPoint, Vector3 endPoint, Vector3 origin, Vector3 direction)
    {
        Vector3 midpoint = (startPoint + endPoint) * 0.5f;
        return Vector3.Dot(midpoint - origin, direction);
    }

    // Projects the point onto the segment and keeps it minimumDistanceFromEndpoint away from both ends (at most the
    // midpoint); y is set to planeHeight. A degenerate segment returns its start.
    public static Vector3 ConstrainToInterior(
        Vector3 point,
        Vector3 segmentStart,
        Vector3 segmentEnd,
        float minimumDistanceFromEndpoint,
        float planeHeight)
    {
        Vector3 direction = segmentEnd - segmentStart;
        direction.y = 0f;
        float length = direction.magnitude;
        if (length <= GeometryTolerance.PolygonVertexEpsilon)
        {
            point = segmentStart;
            point.y = planeHeight;
            return point;
        }

        direction /= length;
        float minDistance = Mathf.Min(minimumDistanceFromEndpoint, length * 0.5f);
        float maxDistance = Mathf.Max(minDistance, length - minimumDistanceFromEndpoint);
        float projectedDistance = Vector3.Dot(point - segmentStart, direction);
        float clampedDistance = Mathf.Clamp(projectedDistance, minDistance, maxDistance);
        Vector3 constrainedPoint = segmentStart + direction * clampedDistance;
        constrainedPoint.y = planeHeight;
        return constrainedPoint;
    }
}
