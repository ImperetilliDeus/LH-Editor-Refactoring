using System.Collections.Generic;

// Where a wall's openings go when its length changes during a drag: each opening keeps its place relative to
// the end that did not move (LinearSpan.ResolveCenterAfterSpanChange), measured from the drag-start layout, and is
// then kept on the wall with at least sideWall of wall beside it.
public static class OpeningSpanChange
{
    // The edge pieces must stay placeable even where the side wall rule allows none (see GeometryTolerance).
    public static float SideWall(float minimumSideWall)
    {
        return System.Math.Max(minimumSideWall, GeometryTolerance.MinimumWallLength + GeometryTolerance.WallPieceLayoutMargin);
    }

    // openings: the wall's openings in their stored order, updated in place; they are visited by position along the
    // wall and paired with baselineSorted, the drag-start openings sorted the same way. Each clamp sees the openings
    // already moved before it.
    public static void Reposition(
        OpeningContainerData container,
        List<OpeningData> openings,
        IReadOnlyList<OpeningData> baselineSorted,
        float oldLength,
        float newLength,
        bool movedStart,
        bool movedEnd,
        bool translated,
        float sideWall)
    {
        var order = new List<int>(openings.Count);
        for (int i = 0; i < openings.Count; i++)
        {
            order.Add(i);
        }

        order.Sort((left, right) => openings[left].centerDistance.CompareTo(openings[right].centerDistance));
        int count = System.Math.Min(baselineSorted != null ? baselineSorted.Count : 0, order.Count);
        for (int i = 0; i < count; i++)
        {
            int index = order[i];
            float desired = LinearSpan.ResolveCenterAfterSpanChange(
                baselineSorted[i].centerDistance,
                oldLength,
                newLength,
                movedStart,
                movedEnd,
                translated);
            OpeningData opening = openings[index];
            opening.centerDistance = OpeningLayoutService.ClampCenterDistance(container, openings, index, opening.width, desired, sideWall);
            openings[index] = opening;
        }
    }
}
