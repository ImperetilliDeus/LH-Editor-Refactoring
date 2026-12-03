using System.Collections.Generic;
using UnityEngine;

// Turns the scene's walls and openings into the plain inputs BaseboardLayoutXZ works on.
public static class BaseboardInputCollector
{
    // One input per logical wall: an opening container counts once, a standalone wall counts as itself.
    // logicalIdsById maps every id a room may hold (container id, segment ids, standalone id) to the input's WallId.
    public static void CollectWalls(
        Transform wallRoot,
        float baseboardHeight,
        float doorCutMargin,
        List<BaseboardWallInput> results,
        Dictionary<string, string> logicalIdsById)
    {
        results?.Clear();
        logicalIdsById?.Clear();
        if (wallRoot == null || results == null)
        {
            return;
        }

        List<Wall> walls = new List<Wall>();
        WallHierarchyUtility.CollectWalls(wallRoot, walls);
        HashSet<WallOpeningContainer> containers = new HashSet<WallOpeningContainer>();
        for (int i = 0; i < walls.Count; i++)
        {
            Wall wall = walls[i];
            if (wall == null || wall.Data == null)
            {
                continue;
            }

            WallOpeningContainer container = wall.GetComponentInParent<WallOpeningContainer>();
            if (container != null)
            {
                if (containers.Add(container))
                {
                    AddContainer(container, baseboardHeight, doorCutMargin, results, logicalIdsById);
                }

                AddAlias(logicalIdsById, wall.Data.id, ResolveContainerId(container));
                continue;
            }

            string wallId = wall.Data.id;
            results.Add(new BaseboardWallInput(
                wallId,
                wall.Data.startPoint,
                wall.Data.endPoint,
                wall.Thickness,
                wall.CenterY - wall.Height * 0.5f,
                null,
                null,
                wall.CenterY + wall.Height * 0.5f));
            AddAlias(logicalIdsById, wallId, wallId);
        }
    }

    // Maps a room's stored exclusions, which may name segments, onto the logical ids used by the inputs.
    public static void ResolveExcludedIds(
        IReadOnlyList<string> storedIds,
        Dictionary<string, string> logicalIdsById,
        HashSet<string> results)
    {
        results.Clear();
        if (storedIds == null)
        {
            return;
        }

        for (int i = 0; i < storedIds.Count; i++)
        {
            string id = storedIds[i];
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            results.Add(logicalIdsById != null && logicalIdsById.TryGetValue(id, out string logicalId) ? logicalId : id);
        }
    }

    // A window counts as reaching the floor when its sill is below the baseboard top.
    public static bool ShouldCutOpening(WallOpening opening, float wallBottomY, float baseboardHeight)
    {
        return opening != null
            && BaseboardRules.ShouldCutOpening(OpeningPlacementType.Door == opening.Type, opening.BottomY, wallBottomY, baseboardHeight);
    }

    private static void AddContainer(
        WallOpeningContainer container,
        float baseboardHeight,
        float doorCutMargin,
        List<BaseboardWallInput> results,
        Dictionary<string, string> logicalIdsById)
    {
        string containerId = ResolveContainerId(container);
        List<Vector2> cutSpans = new List<Vector2>();
        List<WallOpeningSpan> openingSpans = new List<WallOpeningSpan>();
        WallOpening[] openings = container.GetComponentsInChildren<WallOpening>(true);
        for (int i = 0; i < openings.Length; i++)
        {
            WallOpening opening = openings[i];
            if (opening != null)
            {
                openingSpans.Add(WallOpeningSpan.FromCenter(
                    opening.CenterDistance,
                    opening.Width,
                    opening.BottomY,
                    opening.Height,
                    OpeningPlacementType.Door == opening.Type));
            }

            if (!ShouldCutOpening(opening, container.WallBottomY, baseboardHeight))
            {
                continue;
            }

            cutSpans.Add(BaseboardRules.CutSpan(opening.CenterDistance, opening.Width, doorCutMargin));
        }

        results.Add(new BaseboardWallInput(
            containerId,
            container.WallStart,
            container.WallEnd,
            container.WallThickness,
            container.WallBottomY,
            cutSpans,
            openingSpans,
            container.WallTopY));
        AddAlias(logicalIdsById, containerId, containerId);
    }

    private static string ResolveContainerId(WallOpeningContainer container)
    {
        string id = container.PersistentWallId;
        return string.IsNullOrEmpty(id) ? container.GetInstanceID().ToString() : id;
    }

    private static void AddAlias(Dictionary<string, string> logicalIdsById, string id, string logicalId)
    {
        if (logicalIdsById != null && !string.IsNullOrWhiteSpace(id))
        {
            logicalIdsById[id] = logicalId;
        }
    }
}
