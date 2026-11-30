using System.Collections.Generic;
using UnityEngine;

// What typing a wall's length or height does (WallPropertyMutationService): the length moves one end along the
// wall, keeping the other fixed; the height keeps the bottom where it is.
public static class WallPropertyRules
{
    // New ends for a plain wall of targetLength. False for a wall with no direction.
    public static bool TryResolveLength(
        Vector3 start,
        Vector3 end,
        float targetLength,
        bool keepsStartFixed,
        out Vector3 newStart,
        out Vector3 newEnd)
    {
        newStart = start;
        newEnd = end;
        Vector3 direction = end - start;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.000001f)
        {
            return false;
        }

        direction = direction.normalized;
        newStart = keepsStartFixed ? start : end - direction * targetLength;
        newEnd = keepsStartFixed ? start + direction * targetLength : end;
        newStart.y = start.y;
        newEnd.y = start.y;
        return true;
    }

    // New span for a wall line with openings. Moving the start shifts every opening by openingShift so it keeps its
    // place; false when an opening would come closer than minimumSideWall to an end, and nothing changes.
    public static bool TryResolveContainerLength(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> openings,
        float targetLength,
        bool keepsStartFixed,
        float minimumSideWall,
        out Vector3 newStart,
        out Vector3 newEnd,
        out float openingShift)
    {
        Vector3 direction = container.WallDirection;
        Vector3 oldStart = container.WallStart;
        Vector3 oldEnd = container.WallEnd;
        newStart = oldStart;
        newEnd = oldEnd;
        openingShift = 0f;
        if (keepsStartFixed)
        {
            newEnd = oldStart + direction * targetLength;
        }
        else
        {
            newStart = oldEnd - direction * targetLength;
            openingShift = Vector3.Dot(oldStart - newStart, direction);
        }

        if (openings != null)
        {
            for (int i = 0; i < openings.Count; i++)
            {
                float center = openings[i].centerDistance + openingShift;
                float halfWidth = openings[i].width * 0.5f;
                if (center - halfWidth < minimumSideWall || center + halfWidth > targetLength - minimumSideWall)
                {
                    newStart = oldStart;
                    newEnd = oldEnd;
                    openingShift = 0f;
                    return false;
                }
            }
        }

        return true;
    }

    public static float CenterYKeepingBottom(float centerY, float height, float targetHeight)
    {
        float bottomY = centerY - height * 0.5f;
        return bottomY + targetHeight * 0.5f;
    }
}
