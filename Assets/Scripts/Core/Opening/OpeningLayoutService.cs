using System.Collections.Generic;
using UnityEngine;

// Keeps openings on a wall line apart and inside the wall. Openings are given as data; excludeIndex marks the
// opening being edited (or -1) so it does not push against itself.
public static class OpeningLayoutService
{
    public static float ClampCenterDistance(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> openings,
        int excludeIndex,
        float targetWidth,
        float desiredDistance,
        float minimumSideWall)
    {
        float halfWidth = targetWidth * 0.5f;
        float minDistance = minimumSideWall + halfWidth;
        float maxDistance = container.WallLength - minimumSideWall - halfWidth;

        ApplyCenterDistanceNeighborLimits(
            openings,
            excludeIndex,
            desiredDistance,
            minimumSideWall,
            halfWidth,
            ref minDistance,
            ref maxDistance);

        if (maxDistance < minDistance)
        {
            float midpoint = (minDistance + maxDistance) * 0.5f;
            minDistance = midpoint;
            maxDistance = midpoint;
        }

        return Mathf.Clamp(desiredDistance, minDistance, maxDistance);
    }

    private static void ApplyCenterDistanceNeighborLimits(
        IReadOnlyList<OpeningData> openings,
        int excludeIndex,
        float desiredDistance,
        float minimumSideWall,
        float halfWidth,
        ref float minDistance,
        ref float maxDistance)
    {
        if (openings != null)
        {
            for (int i = 0; i < openings.Count; i++)
            {
                if (i == excludeIndex)
                {
                    continue;
                }

                OpeningData opening = openings[i];
                float clearance = minimumSideWall + halfWidth + opening.width * 0.5f;
                if (opening.centerDistance <= desiredDistance)
                {
                    minDistance = Mathf.Max(minDistance, opening.centerDistance + clearance);
                }
                else
                {
                    maxDistance = Mathf.Min(maxDistance, opening.centerDistance - clearance);
                }
            }
        }
    }

    public static float ClampWidth(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> openings,
        int excludeIndex,
        float targetCenterDistance,
        float desiredWidth,
        float minimumSideWall,
        float minimumWallSegmentLength,
        OpeningSizeLimits? limits)
    {
        float leftLimit = minimumSideWall;
        float rightLimit = container.WallLength - minimumSideWall;

        ApplyWidthNeighborLimits(
            openings,
            excludeIndex,
            targetCenterDistance,
            minimumSideWall,
            ref leftLimit,
            ref rightLimit);

        float maxWidth = Mathf.Max(minimumWallSegmentLength, Mathf.Min(
            (targetCenterDistance - leftLimit) * 2f,
            (rightLimit - targetCenterDistance) * 2f));
        float clampedWidth = Mathf.Clamp(desiredWidth, minimumWallSegmentLength, maxWidth);
        if (!limits.HasValue)
        {
            return clampedWidth;
        }

        clampedWidth = limits.Value.ClampWidth(clampedWidth);
        return Mathf.Clamp(clampedWidth, minimumWallSegmentLength, maxWidth);
    }

    private static void ApplyWidthNeighborLimits(
        IReadOnlyList<OpeningData> openings,
        int excludeIndex,
        float targetCenterDistance,
        float minimumSideWall,
        ref float leftLimit,
        ref float rightLimit)
    {
        if (openings != null)
        {
            for (int i = 0; i < openings.Count; i++)
            {
                if (i == excludeIndex)
                {
                    continue;
                }

                OpeningData opening = openings[i];
                float neighborHalfWidth = opening.width * 0.5f;
                if (opening.centerDistance < targetCenterDistance)
                {
                    leftLimit = Mathf.Max(leftLimit, opening.centerDistance + neighborHalfWidth + minimumSideWall);
                }
                else
                {
                    rightLimit = Mathf.Min(rightLimit, opening.centerDistance - neighborHalfWidth - minimumSideWall);
                }
            }
        }
    }

    public static float ClampHeight(
        OpeningContainerData container,
        float desiredHeight,
        float bottomY,
        float minimumWallSegmentLength,
        OpeningSizeLimits? limits)
    {
        float maxHeight = Mathf.Max(
            minimumWallSegmentLength,
            container.WallTopY - bottomY);
        float clampedHeight = Mathf.Clamp(desiredHeight, minimumWallSegmentLength, maxHeight);
        if (!limits.HasValue)
        {
            return clampedHeight;
        }

        clampedHeight = limits.Value.ClampHeight(clampedHeight);
        return Mathf.Clamp(clampedHeight, minimumWallSegmentLength, maxHeight);
    }

    public static float ClampBottomY(OpeningContainerData container, float targetHeight, float desiredBottomY)
    {
        float minBottomY = container.WallBottomY;
        float maxBottomY = container.WallTopY - targetHeight;
        if (maxBottomY < minBottomY)
        {
            maxBottomY = minBottomY;
        }

        return Mathf.Clamp(desiredBottomY, minBottomY, maxBottomY);
    }

    // Picks the free gap closest to the wall's middle. sortedOpenings must be ordered by centerDistance.
    public static bool TryResolveNewOpeningSpan(
        OpeningContainerData container,
        IReadOnlyList<OpeningData> sortedOpenings,
        float desiredWidth,
        float minimumSideWall,
        float minimumWallSegmentLength,
        out float centerDistance,
        out float resolvedWidth)
    {
        centerDistance = 0f;
        resolvedWidth = 0f;
        float wallLength = container.WallLength;
        if (wallLength <= minimumSideWall * 2f + minimumWallSegmentLength)
        {
            return false;
        }

        float preferredCenter = wallLength * 0.5f;
        float bestLeftLimit = 0f;
        float bestRightLimit = 0f;
        float bestScore = float.MaxValue;
        bool foundGap = false;
        float leftLimit = minimumSideWall;
        int openingCount = sortedOpenings != null ? sortedOpenings.Count : 0;

        for (int i = 0; i <= openingCount; i++)
        {
            float rightLimit = i < openingCount
                ? sortedOpenings[i].centerDistance - sortedOpenings[i].width * 0.5f - minimumSideWall
                : wallLength - minimumSideWall;

            float availableWidth = rightLimit - leftLimit;
            if (availableWidth >= minimumWallSegmentLength)
            {
                TryUpdateBestOpeningGap(
                    leftLimit,
                    rightLimit,
                    preferredCenter,
                    ref bestScore,
                    ref bestLeftLimit,
                    ref bestRightLimit,
                    ref foundGap);
            }

            if (i < openingCount)
            {
                leftLimit = sortedOpenings[i].centerDistance + sortedOpenings[i].width * 0.5f + minimumSideWall;
            }
        }

        if (!foundGap)
        {
            return false;
        }

        float maxWidth = bestRightLimit - bestLeftLimit;
        resolvedWidth = Mathf.Min(Mathf.Max(desiredWidth, minimumWallSegmentLength), maxWidth);
        centerDistance = (bestLeftLimit + bestRightLimit) * 0.5f;
        return resolvedWidth >= minimumWallSegmentLength;
    }

    private static void TryUpdateBestOpeningGap(
        float leftLimit,
        float rightLimit,
        float preferredCenter,
        ref float bestScore,
        ref float bestLeftLimit,
        ref float bestRightLimit,
        ref bool foundGap)
    {
        float gapCenter = (leftLimit + rightLimit) * 0.5f;
        float score = Mathf.Abs(gapCenter - preferredCenter);
        if (score >= bestScore)
        {
            return;
        }

        bestScore = score;
        bestLeftLimit = leftLimit;
        bestRightLimit = rightLimit;
        foundGap = true;
    }
}
