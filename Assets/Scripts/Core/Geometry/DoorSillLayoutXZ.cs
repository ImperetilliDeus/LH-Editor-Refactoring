using System.Collections.Generic;
using UnityEngine;

// One door sill: a box lying on the floor under a door, from one wall face (Run) across the wall to the other.
public readonly struct DoorSill
{
    public DoorSill(BaseboardRun run, float depth)
    {
        Run = run;
        Depth = depth;
    }

    // The door's span on one wall face; its inward normal points across the wall to the other face.
    public BaseboardRun Run { get; }

    // The wall thickness the sill spans.
    public float Depth { get; }
}

// Where doors get a sill: apartments now leave most doorways flush and keep a sill only where a room such as a
// bathroom meets the next floor. A door gets one when a sill room lies on either side of it; the sill belongs to
// the first such room, so a door between two of them gets a single sill.
public static class DoorSillLayoutXZ
{
    // A room lies beside a door when it holds the point this far past the wall face, opposite the door center, so
    // outlines drawn on the centerline, on either face or a little short of the wall all count.
    public const float SideProbeReach = 0.5f;

    // roomPolygons and sillRooms are parallel: every room, and whether that room's type takes door sills.
    // Adds the sills owned by the room at roomIndex.
    public static void BuildSills(
        int roomIndex,
        IReadOnlyList<IReadOnlyList<Vector3>> roomPolygons,
        IReadOnlyList<bool> sillRooms,
        IReadOnlyList<BaseboardWallInput> walls,
        List<DoorSill> results)
    {
        if (results == null
            || roomPolygons == null
            || sillRooms == null
            || walls == null
            || roomIndex < 0
            || roomIndex >= roomPolygons.Count
            || roomIndex >= sillRooms.Count
            || !sillRooms[roomIndex])
        {
            return;
        }

        for (int i = 0; i < walls.Count; i++)
        {
            BaseboardWallInput wall = walls[i];
            IReadOnlyList<WallOpeningSpan> openings = wall.Openings;
            if (openings == null || openings.Count == 0 || wall.Thickness <= 0f)
            {
                continue;
            }

            Vector3 start = new Vector3(wall.Start.x, 0f, wall.Start.z);
            Vector3 wallVector = new Vector3(wall.End.x, 0f, wall.End.z) - start;
            float wallLength = wallVector.magnitude;
            if (wallLength < GeometryTolerance.MinimumWallLength)
            {
                continue;
            }

            Vector3 direction = wallVector / wallLength;
            Vector3 right = WallSideXZ.RightNormal(direction);
            float halfThickness = wall.Thickness * 0.5f;
            for (int j = 0; j < openings.Count; j++)
            {
                if (!openings[j].IsDoor)
                {
                    continue;
                }

                float from = Mathf.Clamp(Mathf.Min(openings[j].From, openings[j].To), 0f, wallLength);
                float to = Mathf.Clamp(Mathf.Max(openings[j].From, openings[j].To), 0f, wallLength);
                if (to - from < GeometryTolerance.MinimumWallLength)
                {
                    continue;
                }

                Vector3 center = start + direction * ((from + to) * 0.5f);
                Vector3 probe = right * (halfThickness + SideProbeReach);
                if (FindOwner(center + probe, center - probe, roomPolygons, sillRooms) != roomIndex)
                {
                    continue;
                }

                Vector3 face = -right * halfThickness;
                results.Add(new DoorSill(
                    new BaseboardRun(
                        wall.WallId,
                        WallSide.None,
                        start + direction * from + face,
                        start + direction * to + face,
                        right,
                        wall.BottomY),
                    wall.Thickness));
            }
        }
    }

    // The first sill room holding either side point, or -1.
    private static int FindOwner(
        Vector3 sideA,
        Vector3 sideB,
        IReadOnlyList<IReadOnlyList<Vector3>> roomPolygons,
        IReadOnlyList<bool> sillRooms)
    {
        int count = Mathf.Min(roomPolygons.Count, sillRooms.Count);
        for (int i = 0; i < count; i++)
        {
            IReadOnlyList<Vector3> polygon = roomPolygons[i];
            if (!sillRooms[i] || polygon == null || polygon.Count < 3)
            {
                continue;
            }

            if (PolygonXZ.ContainsPoint(sideA, polygon) || PolygonXZ.ContainsPoint(sideB, polygon))
            {
                return i;
            }
        }

        return -1;
    }
}
