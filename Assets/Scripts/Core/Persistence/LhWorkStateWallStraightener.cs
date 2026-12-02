using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class LhWallStraightenResult
{
    public bool Success;
    public int ChangedWallCount;
    public float MaxMoveMillimeters;
    public string Message = string.Empty;
}

// Turns walls drawn within a degree of an axis exactly onto it, as the mobile viewer would draw them, so the
// editor, the export and the viewer show the same walls and the baseboards and floors exported along them meet
// them. Wall ends that share a vertex (or a spot) move together, and an end standing on the body of another
// near-axis wall (a T joint) keeps its distance from that wall's line, so joins stay joined. Each coordinate
// that becomes shared settles on the average that moves the ends least. Ends the viewer would join into one
// corner (a corner drawn a few millimetres short or long) are joined here first, so it has nothing to move. Doors and windows keep their place in
// the world, room corners lying on a wall end follow it, and walls more than a degree off an axis are not turned.
public static class LhWorkStateWallStraightener
{
    public const float DefaultMaxDegrees = 1f;

    private const float SameVertexMaxDistance = 0.5f;
    private const float SameSpotDistance = 0.001f;
    private const float BodyEndClearance = 0.05f;
    private const float MinimumWallLength = 0.01f;
    private const float MovedDistance = 0.00001f;
    private const float MillimetersPerUnit = 100f;
    private const int OffAxis = 0;
    private const int HorizontalAxis = 1;
    private const int VerticalAxis = 2;

    private struct Endpoint
    {
        public int Wall;
        public bool IsStart;
        public Vector3 Position;
        public int Node;
    }

    // Keeps coordinate(a) - coordinate(root) for every node, so a joined coordinate can carry a fixed offset.
    private sealed class OffsetUnion
    {
        private readonly int[] parent;
        private readonly float[] offset;

        public OffsetUnion(int count)
        {
            parent = new int[count];
            offset = new float[count];
            for (int i = 0; i < count; i++)
            {
                parent[i] = i;
            }
        }

        public int Find(int node, out float toRoot)
        {
            toRoot = 0f;
            int current = node;
            while (parent[current] != current)
            {
                toRoot += offset[current];
                current = parent[current];
            }

            return current;
        }

        // Asks for coordinate(a) - coordinate(b) == difference; a request that contradicts earlier ones is dropped.
        public void Join(int a, int b, float difference)
        {
            int rootA = Find(a, out float offsetA);
            int rootB = Find(b, out float offsetB);
            if (rootA == rootB)
            {
                return;
            }

            parent[rootA] = rootB;
            offset[rootA] = offsetB + difference - offsetA;
        }
    }

    public static LhWallStraightenResult Straighten(LhWorkStateDto state, float maxDegrees = DefaultMaxDegrees)
    {
        var result = new LhWallStraightenResult { Success = true };
        if (state == null || state.walls == null || state.walls.Count == 0)
        {
            return result;
        }

        List<Endpoint> endpoints = CollectEndpoints(state.walls, out List<Vector3> nodePositions);
        JoinCornersTheViewerJoins(state.walls, endpoints, nodePositions);
        int nodeCount = nodePositions.Count;
        var used = new bool[nodeCount];
        for (int i = 0; i < endpoints.Count; i++)
        {
            used[endpoints[i].Node] = true;
        }

        int[] startNode = new int[state.walls.Count];
        int[] endNode = new int[state.walls.Count];
        for (int i = 0; i < endpoints.Count; i++)
        {
            if (endpoints[i].IsStart)
            {
                startNode[endpoints[i].Wall] = endpoints[i].Node;
            }
            else
            {
                endNode[endpoints[i].Wall] = endpoints[i].Node;
            }
        }

        var xUnion = new OffsetUnion(nodeCount);
        var zUnion = new OffsetUnion(nodeCount);
        float maxSine = (float)Math.Sin(Math.Max(0f, maxDegrees) * Math.PI / 180.0);
        int[] axis = new int[state.walls.Count];
        for (int w = 0; w < state.walls.Count; w++)
        {
            axis[w] = NearAxis(nodePositions[startNode[w]], nodePositions[endNode[w]], maxSine);
            if (axis[w] == HorizontalAxis)
            {
                zUnion.Join(startNode[w], endNode[w], 0f);
            }
            else if (axis[w] == VerticalAxis)
            {
                xUnion.Join(startNode[w], endNode[w], 0f);
            }
        }

        JoinEndsStandingOnWallBodies(state.walls, axis, startNode, endNode, nodePositions, used, xUnion, zUnion);

        float[] newX = Settle(xUnion, nodePositions, used, true);
        float[] newZ = Settle(zUnion, nodePositions, used, false);

        for (int w = 0; w < state.walls.Count; w++)
        {
            float before = PlanarLength(nodePositions[startNode[w]], nodePositions[endNode[w]]);
            float after = PlanarLength(
                new Vector3(newX[startNode[w]], 0f, newZ[startNode[w]]),
                new Vector3(newX[endNode[w]], 0f, newZ[endNode[w]]));
            if (before >= MinimumWallLength && after < MinimumWallLength)
            {
                return new LhWallStraightenResult
                {
                    Success = false,
                    Message = $"Straightening would shrink wall '{state.walls[w].name}' to nothing; nothing was changed.",
                };
            }
        }

        Apply(state, endpoints, newX, newZ, result);
        result.Message = $"Straightened {result.ChangedWallCount} wall(s); the largest move was {result.MaxMoveMillimeters:0.#} mm.";
        return result;
    }

    private static int NearAxis(Vector3 start, Vector3 end, float maxSine)
    {
        float dx = end.x - start.x;
        float dz = end.z - start.z;
        float length = (float)Math.Sqrt(dx * dx + dz * dz);
        if (length < MinimumWallLength)
        {
            return OffAxis;
        }

        if (Mathf.Abs(dz) <= length * maxSine)
        {
            return HorizontalAxis;
        }

        return Mathf.Abs(dx) <= length * maxSine ? VerticalAxis : OffAxis;
    }

    // Ends sharing a vertex id within a short distance, or lying on the same spot, are one node at their average.
    private static List<Endpoint> CollectEndpoints(List<LhWorkWallDto> walls, out List<Vector3> nodePositions)
    {
        var endpoints = new List<Endpoint>(walls.Count * 2);
        var nodeVertexIds = new List<int>();
        var nodeSums = new List<Vector3>();
        var nodeCounts = new List<int>();
        var nodeFirst = new List<Vector3>();
        for (int w = 0; w < walls.Count; w++)
        {
            for (int side = 0; side < 2; side++)
            {
                bool isStart = side == 0;
                LhWorkVector3Dto source = isStart ? walls[w].start : walls[w].end;
                var position = new Vector3(source.x, source.y, source.z);
                int vertexId = isStart ? walls[w].startVertexId : walls[w].endVertexId;
                int node = FindNode(position, vertexId, nodeVertexIds, nodeFirst, endpoints);
                if (node < 0)
                {
                    node = nodeSums.Count;
                    nodeVertexIds.Add(vertexId);
                    nodeSums.Add(Vector3.zero);
                    nodeCounts.Add(0);
                    nodeFirst.Add(position);
                }

                nodeSums[node] += position;
                nodeCounts[node]++;
                endpoints.Add(new Endpoint { Wall = w, IsStart = isStart, Position = position, Node = node });
            }
        }

        nodePositions = new List<Vector3>(nodeSums.Count);
        for (int i = 0; i < nodeSums.Count; i++)
        {
            nodePositions.Add(nodeSums[i] / nodeCounts[i]);
        }

        return endpoints;
    }

    // Puts the ends of each viewer corner group (ViewerWallJoinRules) on one node at their average.
    private static void JoinCornersTheViewerJoins(List<LhWorkWallDto> walls, List<Endpoint> endpoints, List<Vector3> nodePositions)
    {
        var ends = new Vector3[endpoints.Count];
        var thicknesses = new float[walls.Count];
        for (int i = 0; i < endpoints.Count; i++)
        {
            ends[i] = endpoints[i].Position;
        }

        for (int w = 0; w < walls.Count; w++)
        {
            thicknesses[w] = walls[w].thickness;
        }

        float tolerance = ViewerWallJoinRules.CornerTolerance(thicknesses);
        bool[] standsOnWallBody = ViewerWallJoinRules.FindEndsStandingOnWallBodies(ends, thicknesses, tolerance);
        List<List<int>> groups = ViewerWallJoinRules.CornerGroups(ends, tolerance, standsOnWallBody);

        var nodeOf = new int[nodePositions.Count];
        for (int n = 0; n < nodeOf.Length; n++)
        {
            nodeOf[n] = n;
        }

        for (int g = 0; g < groups.Count; g++)
        {
            int target = Root(nodeOf, endpoints[groups[g][0]].Node);
            for (int k = 1; k < groups[g].Count; k++)
            {
                int other = Root(nodeOf, endpoints[groups[g][k]].Node);
                if (other != target)
                {
                    nodeOf[other] = target;
                }
            }
        }

        var sums = new Dictionary<int, Vector3>();
        var counts = new Dictionary<int, int>();
        for (int i = 0; i < endpoints.Count; i++)
        {
            int root = Root(nodeOf, endpoints[i].Node);
            sums.TryGetValue(root, out Vector3 sum);
            counts.TryGetValue(root, out int count);
            sums[root] = sum + endpoints[i].Position;
            counts[root] = count + 1;
            Endpoint endpoint = endpoints[i];
            endpoint.Node = root;
            endpoints[i] = endpoint;
        }

        foreach (KeyValuePair<int, Vector3> entry in sums)
        {
            nodePositions[entry.Key] = entry.Value / counts[entry.Key];
        }
    }

    private static int Root(int[] parent, int node)
    {
        while (parent[node] != node)
        {
            node = parent[node];
        }

        return node;
    }

    private static int FindNode(Vector3 position, int vertexId, List<int> nodeVertexIds, List<Vector3> nodeFirst, List<Endpoint> endpoints)
    {
        if (vertexId > 0)
        {
            for (int n = 0; n < nodeVertexIds.Count; n++)
            {
                if (nodeVertexIds[n] == vertexId && PlanarLength(nodeFirst[n], position) <= SameVertexMaxDistance)
                {
                    return n;
                }
            }
        }

        for (int i = 0; i < endpoints.Count; i++)
        {
            if (PlanarLength(endpoints[i].Position, position) <= SameSpotDistance)
            {
                return endpoints[i].Node;
            }
        }

        return -1;
    }

    // A node standing on another near-axis wall's body keeps its signed distance from that wall's line across it,
    // measured where it stands, so it follows the wall when the wall is turned.
    private static void JoinEndsStandingOnWallBodies(
        List<LhWorkWallDto> walls,
        int[] axis,
        int[] startNode,
        int[] endNode,
        List<Vector3> nodePositions,
        bool[] used,
        OffsetUnion xUnion,
        OffsetUnion zUnion)
    {
        for (int node = 0; node < nodePositions.Count; node++)
        {
            if (!used[node])
            {
                continue;
            }

            Vector3 point = nodePositions[node];
            for (int host = 0; host < walls.Count; host++)
            {
                if (axis[host] == OffAxis || startNode[host] == node || endNode[host] == node)
                {
                    continue;
                }

                Vector3 a = nodePositions[startNode[host]];
                Vector3 b = nodePositions[endNode[host]];
                float length = PlanarLength(a, b);
                if (length <= BodyEndClearance * 2f)
                {
                    continue;
                }

                float axisX = (b.x - a.x) / length;
                float axisZ = (b.z - a.z) / length;
                float along = (point.x - a.x) * axisX + (point.z - a.z) * axisZ;
                if (along < BodyEndClearance || along > length - BodyEndClearance)
                {
                    continue;
                }

                Vector3 onLine = new Vector3(a.x + axisX * along, 0f, a.z + axisZ * along);
                if (PlanarLength(onLine, point) > walls[host].thickness * 0.5f + SameSpotDistance)
                {
                    continue;
                }

                // Once the host is straight its start carries the line's coordinate, so the offset is taken from
                // the line where the node stands, not from the start.
                if (axis[host] == HorizontalAxis)
                {
                    zUnion.Join(node, startNode[host], point.z - onLine.z);
                }
                else
                {
                    xUnion.Join(node, startNode[host], point.x - onLine.x);
                }

                break;
            }
        }
    }

    private static float[] Settle(OffsetUnion union, List<Vector3> nodePositions, bool[] used, bool xAxis)
    {
        int count = nodePositions.Count;
        var roots = new int[count];
        var toRoot = new float[count];
        var sums = new Dictionary<int, double>();
        var counts = new Dictionary<int, int>();
        for (int n = 0; n < count; n++)
        {
            roots[n] = union.Find(n, out toRoot[n]);
            if (!used[n])
            {
                continue;
            }

            float original = xAxis ? nodePositions[n].x : nodePositions[n].z;
            sums.TryGetValue(roots[n], out double sum);
            counts.TryGetValue(roots[n], out int members);
            sums[roots[n]] = sum + original - toRoot[n];
            counts[roots[n]] = members + 1;
        }

        var result = new float[count];
        for (int n = 0; n < count; n++)
        {
            float original = xAxis ? nodePositions[n].x : nodePositions[n].z;
            result[n] = !counts.ContainsKey(roots[n]) || counts[roots[n]] <= 1
                ? original
                : (float)(sums[roots[n]] / counts[roots[n]]) + toRoot[n];
        }

        return result;
    }

    private static void Apply(LhWorkStateDto state, List<Endpoint> endpoints, float[] newX, float[] newZ, LhWallStraightenResult result)
    {
        var moves = new List<KeyValuePair<Vector3, Vector3>>(endpoints.Count);
        var changed = new bool[state.walls.Count];
        var newStarts = new Vector3[state.walls.Count];
        var newEnds = new Vector3[state.walls.Count];
        for (int i = 0; i < endpoints.Count; i++)
        {
            Endpoint endpoint = endpoints[i];
            var moved = new Vector3(newX[endpoint.Node], endpoint.Position.y, newZ[endpoint.Node]);
            float distance = PlanarLength(endpoint.Position, moved);
            if (distance > MovedDistance)
            {
                changed[endpoint.Wall] = true;
                result.MaxMoveMillimeters = Mathf.Max(result.MaxMoveMillimeters, distance * MillimetersPerUnit);
            }

            moves.Add(new KeyValuePair<Vector3, Vector3>(endpoint.Position, moved));
            if (endpoint.IsStart)
            {
                newStarts[endpoint.Wall] = moved;
            }
            else
            {
                newEnds[endpoint.Wall] = moved;
            }
        }

        for (int w = 0; w < state.walls.Count; w++)
        {
            if (!changed[w])
            {
                continue;
            }

            LhWorkWallDto wall = state.walls[w];
            var oldStart = new Vector3(wall.start.x, wall.start.y, wall.start.z);
            var oldEnd = new Vector3(wall.end.x, wall.end.y, wall.end.z);
            KeepOpeningsInPlace(wall, oldStart, oldEnd, newStarts[w], newEnds[w]);
            wall.start = LhWorkVector3Dto.FromVector3(newStarts[w]);
            wall.end = LhWorkVector3Dto.FromVector3(newEnds[w]);
            result.ChangedWallCount++;
        }

        MoveRoomCornersOnWallEnds(state.rooms, moves);
    }

    private static void KeepOpeningsInPlace(LhWorkWallDto wall, Vector3 oldStart, Vector3 oldEnd, Vector3 newStart, Vector3 newEnd)
    {
        if (wall.openings == null || wall.openings.Count == 0)
        {
            return;
        }

        float oldLength = PlanarLength(oldStart, oldEnd);
        float newLength = PlanarLength(newStart, newEnd);
        if (oldLength < MinimumWallLength || newLength < MinimumWallLength)
        {
            return;
        }

        float oldDirX = (oldEnd.x - oldStart.x) / oldLength;
        float oldDirZ = (oldEnd.z - oldStart.z) / oldLength;
        float newDirX = (newEnd.x - newStart.x) / newLength;
        float newDirZ = (newEnd.z - newStart.z) / newLength;
        for (int i = 0; i < wall.openings.Count; i++)
        {
            LhWorkOpeningDto opening = wall.openings[i];
            if (opening == null)
            {
                continue;
            }

            float centerX = oldStart.x + oldDirX * opening.centerDistance;
            float centerZ = oldStart.z + oldDirZ * opening.centerDistance;
            float distance = (centerX - newStart.x) * newDirX + (centerZ - newStart.z) * newDirZ;
            float halfWidth = opening.width * 0.5f;
            if (newLength >= opening.width)
            {
                distance = Mathf.Clamp(distance, halfWidth, newLength - halfWidth);
            }

            opening.centerDistance = distance;
        }
    }

    private static void MoveRoomCornersOnWallEnds(List<LhWorkRoomDto> rooms, List<KeyValuePair<Vector3, Vector3>> moves)
    {
        if (rooms == null)
        {
            return;
        }

        for (int r = 0; r < rooms.Count; r++)
        {
            List<LhWorkVector3Dto> corners = rooms[r]?.boundaryVertices;
            if (corners == null)
            {
                continue;
            }

            for (int c = 0; c < corners.Count; c++)
            {
                var corner = new Vector3(corners[c].x, corners[c].y, corners[c].z);
                for (int m = 0; m < moves.Count; m++)
                {
                    if (PlanarLength(moves[m].Key, corner) <= SameSpotDistance)
                    {
                        Vector3 shift = moves[m].Value - moves[m].Key;
                        corners[c] = new LhWorkVector3Dto { x = corner.x + shift.x, y = corner.y, z = corner.z + shift.z };
                        break;
                    }
                }
            }
        }
    }

    private static float PlanarLength(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return (float)Math.Sqrt(dx * dx + dz * dz);
    }
}
