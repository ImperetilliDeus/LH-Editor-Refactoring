using System.Collections.Generic;
using UnityEngine;

internal static class OpeningWallLookup
{
    public static Wall FindMatchingStandaloneWall(
        Transform wallRoot,
        List<Wall> cachedWalls,
        WallStateSnapshot snapshot)
    {
        if (wallRoot == null)
        {
            return null;
        }

        WallHierarchyUtility.CollectWalls(wallRoot, cachedWalls);
        for (int i = 0; i < cachedWalls.Count; i++)
        {
            Wall wall = cachedWalls[i];
            if (wall == null)
            {
                continue;
            }

            if (wall.transform.parent != wallRoot)
            {
                continue;
            }

            if (IsMatchingStandaloneWall(wall, snapshot))
            {
                return wall;
            }
        }

        return null;
    }

    private static bool IsMatchingStandaloneWall(Wall wall, WallStateSnapshot snapshot)
    {
        return wall.name == snapshot.name &&
            snapshot.wallData != null &&
            (wall.Data.startPoint - snapshot.wallData.startPoint).sqrMagnitude <= 0.0001f &&
            (wall.Data.endPoint - snapshot.wallData.endPoint).sqrMagnitude <= 0.0001f;
    }
}
