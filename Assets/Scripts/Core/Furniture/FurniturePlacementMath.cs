using UnityEngine;

// Placement maths for a furniture preview: grid snapping, resting on a surface, rotation, overlap box size and the
// choice between floor hits.
public static class FurniturePlacementMath
{
    // Snaps x and z to the grid when snapping is on and the grid size is positive.
    public static Vector3 SnapToGrid(Vector3 position, bool snapToGrid, float gridSize)
    {
        if (snapToGrid && gridSize > 0f)
        {
            position.x = Mathf.Round(position.x / gridSize) * gridSize;
            position.z = Mathf.Round(position.z / gridSize) * gridSize;
        }

        return position;
    }

    // Y that puts the bottom of the bounds on the surface.
    public static float RestOnSurfaceY(float positionY, float boundsMinY, float surfaceY)
    {
        return positionY + (surfaceY - boundsMinY);
    }

    // Catalog default rotation with the user's yaw.
    public static Vector3 PlacementEuler(Vector3 defaultEulerAngles, float yaw)
    {
        Vector3 euler = defaultEulerAngles;
        euler.y = yaw;
        return euler;
    }

    // Overlap query box, shrunk by the padding on each axis but never below 0.01.
    public static Vector3 OverlapHalfExtents(Vector3 extents, float padding)
    {
        extents.x = Mathf.Max(0.01f, extents.x - padding);
        extents.y = Mathf.Max(0.01f, extents.y - padding);
        extents.z = Mathf.Max(0.01f, extents.z - padding);
        return extents;
    }

    // Lowest floor hit wins; at the same height the nearer hit wins.
    public static bool IsBetterFloorHit(bool hasBest, float candidateY, float candidateDistance, float bestY, float bestDistance)
    {
        return !hasBest ||
               candidateY < bestY ||
               (Mathf.Approximately(candidateY, bestY) && candidateDistance < bestDistance);
    }

    // Held-key rotation repeat: rotate on the press, then after the delay every interval while held. Returns
    // whether to rotate this frame and updates the next repeat time (0 once the key is released).
    public static bool ShouldRepeatRotation(
        bool pressedThisFrame,
        bool held,
        float now,
        float repeatDelay,
        float repeatInterval,
        ref float nextRepeatTime)
    {
        if (pressedThisFrame)
        {
            nextRepeatTime = now + repeatDelay;
            return true;
        }

        if (held && now >= nextRepeatTime)
        {
            nextRepeatTime = now + repeatInterval;
            return true;
        }

        if (!held)
        {
            nextRepeatTime = 0f;
        }

        return false;
    }
}
