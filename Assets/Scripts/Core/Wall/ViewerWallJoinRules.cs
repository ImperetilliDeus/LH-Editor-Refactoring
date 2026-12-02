using System;
using System.Collections.Generic;
using UnityEngine;

// How the mobile viewer (WallApplicator in LHM_260212) decides which wall ends meet at a corner, for the export
// warning and for straightening walls so the viewer has nothing left to move. Ends come in start/end pairs per
// wall: ends[2 * w] and ends[2 * w + 1] are wall w's centre line ends; only x and z are used.
public static class ViewerWallJoinRules
{
    public const float MinimumCornerTolerance = 0.05f;
    public const float CornerToleranceDepthRatio = 0.55f;

    // sin(1 degree): walls this close to one direction carry straight on through a split point.
    private const float StraightOnSine = 0.0175f;

    // The viewer joins ends within 55% of the thinnest wall of each other, but never closer than 0.05.
    public static float CornerTolerance(IReadOnlyList<float> thicknesses)
    {
        float thinnest = 0f;
        for (int i = 0; i < thicknesses.Count; i++)
        {
            float thickness = Mathf.Abs(thicknesses[i]);
            if (thickness > 0.0001f)
            {
                thinnest = thinnest <= 0f ? thickness : Mathf.Min(thinnest, thickness);
            }
        }

        return Mathf.Max(MinimumCornerTolerance, thinnest * CornerToleranceDepthRatio);
    }

    // An end standing on another wall's body (a T joint) is left where it is: within that wall's thickness and
    // clear of both of its ends. Within corner tolerance of an end it is a T joint only when another wall carries
    // straight on from that end (a split point); otherwise it is a corner drawn a little short or long.
    public static bool[] FindEndsStandingOnWallBodies(IReadOnlyList<Vector3> ends, IReadOnlyList<float> thicknesses, float tolerance)
    {
        var result = new bool[ends.Count];
        int wallCount = ends.Count / 2;
        for (int i = 0; i < ends.Count; i++)
        {
            for (int w = 0; w < wallCount; w++)
            {
                if (w != i / 2 && StandsOnWallBody(ends, ends[i], w, Mathf.Abs(thicknesses[w]) * 0.5f, tolerance))
                {
                    result[i] = true;
                    break;
                }
            }
        }

        return result;
    }

    // Groups of ends the viewer moves to one point: reachable from each other in steps within tolerance, never
    // between a wall's own two ends and never through an end standing on a wall body. Each end is in one group.
    public static List<List<int>> CornerGroups(IReadOnlyList<Vector3> ends, float tolerance, bool[] standsOnWallBody)
    {
        var groups = new List<List<int>>();
        var visited = new bool[ends.Count];
        var queue = new Queue<int>();
        for (int i = 0; i < ends.Count; i++)
        {
            if (visited[i])
            {
                continue;
            }

            var group = new List<int>();
            visited[i] = true;
            if (standsOnWallBody[i])
            {
                group.Add(i);
                groups.Add(group);
                continue;
            }

            queue.Enqueue(i);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                group.Add(current);
                for (int j = 0; j < ends.Count; j++)
                {
                    if (!visited[j] && !standsOnWallBody[j] && j / 2 != current / 2 && PlanarDistance(ends[current], ends[j]) <= tolerance)
                    {
                        visited[j] = true;
                        queue.Enqueue(j);
                    }
                }
            }

            groups.Add(group);
        }

        return groups;
    }

    private static bool StandsOnWallBody(IReadOnlyList<Vector3> ends, Vector3 point, int wall, float halfDepth, float tolerance)
    {
        Vector3 a = ends[wall * 2];
        Vector3 b = ends[wall * 2 + 1];
        float length = PlanarDistance(a, b);
        if (length <= MinimumCornerTolerance * 2f)
        {
            return false;
        }

        float axisX = (b.x - a.x) / length;
        float axisZ = (b.z - a.z) / length;
        float offsetX = point.x - a.x;
        float offsetZ = point.z - a.z;
        float along = offsetX * axisX + offsetZ * axisZ;
        float across = Mathf.Abs(axisX * offsetZ - axisZ * offsetX);
        if (across > halfDepth || along < MinimumCornerTolerance || along > length - MinimumCornerTolerance)
        {
            return false;
        }

        if (along < tolerance)
        {
            return ContinuesStraight(ends, wall * 2, -axisX, -axisZ, tolerance);
        }

        return length - along >= tolerance || ContinuesStraight(ends, wall * 2 + 1, axisX, axisZ, tolerance);
    }

    // Whether another wall leaves the given end in the outward direction, within a degree of it.
    private static bool ContinuesStraight(IReadOnlyList<Vector3> ends, int wallEnd, float outwardX, float outwardZ, float tolerance)
    {
        for (int j = 0; j < ends.Count; j++)
        {
            if (j / 2 == wallEnd / 2 || PlanarDistance(ends[j], ends[wallEnd]) > tolerance)
            {
                continue;
            }

            Vector3 other = ends[j ^ 1];
            float length = PlanarDistance(other, ends[j]);
            if (length <= 0.0001f)
            {
                continue;
            }

            float directionX = (other.x - ends[j].x) / length;
            float directionZ = (other.z - ends[j].z) / length;
            if (Mathf.Abs(outwardX * directionZ - outwardZ * directionX) <= StraightOnSine &&
                outwardX * directionX + outwardZ * directionZ > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }
}
