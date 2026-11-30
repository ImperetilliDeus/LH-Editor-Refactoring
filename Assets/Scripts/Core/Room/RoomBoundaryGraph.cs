using System.Collections.Generic;
using UnityEngine;

// Splits wall and virtual boundary segments where they cross or overlap, then orders them into a room outline
// or a planar graph of faces. The caller turns its scene objects into segments; TWall and TBoundary ride along
// untouched so the results can point back at them.
public static partial class RoomBoundaryGraph<TWall, TBoundary>
    where TWall : class
    where TBoundary : class
{
    private const float BoundarySplitEpsilon = 0.0001f;
    private const float BoundaryVertexSnapThreshold = 0.12f;
    private const float PointKeyPrecisionScale = 1000f;

    // A vertex id of zero or less means "unknown"; one is generated from the position.
    public struct Segment
    {
        public Vector3 start;
        public Vector3 end;
        public int startVertexId;
        public int endVertexId;
        public TWall wall;
        public TBoundary virtualBoundary;
    }

    public static bool TryBuildOrderedVertices(List<Segment> segments, float endpointMatchThreshold, out List<Vector3> vertices)
    {
        List<Segment> boundaryEdges = SplitBoundarySegments(segments);
        vertices = BuildVerticesFromBoundaryVertexIds(boundaryEdges);
        if (vertices != null && vertices.Count >= 3)
        {
            return true;
        }

        vertices = BuildVerticesByBoundaryEndpointDistance(boundaryEdges, endpointMatchThreshold);
        return vertices != null && vertices.Count >= 3;
    }

    // Numbers the polygon corners 1..n so consecutive edges share vertex ids; degenerate edges are skipped.
    public static void AppendPolygonSegments(List<Vector3> outerPolygon, List<Segment> output)
    {
        if (outerPolygon == null || outerPolygon.Count < 3 || output == null)
        {
            return;
        }

        for (int i = 0; i < outerPolygon.Count; i++)
        {
            Vector3 start = outerPolygon[i];
            Vector3 end = outerPolygon[(i + 1) % outerPolygon.Count];
            if ((end - start).sqrMagnitude <= BoundarySplitEpsilon * BoundarySplitEpsilon)
            {
                continue;
            }

            output.Add(new Segment
            {
                start = start,
                end = end,
                startVertexId = i + 1,
                endVertexId = ((i + 1) % outerPolygon.Count) + 1,
            });
        }
    }

    private static List<Segment> SplitBoundarySegments(List<Segment> rawSegments)
    {
        List<Segment> results = new List<Segment>();
        if (rawSegments == null || rawSegments.Count == 0)
        {
            return results;
        }

        List<List<SegmentSplitPoint>> splitPointsBySegment = new List<List<SegmentSplitPoint>>(rawSegments.Count);
        List<GeneratedBoundaryVertex> generatedVertices = new List<GeneratedBoundaryVertex>();
        int nextGeneratedVertexId = 1;

        for (int i = 0; i < rawSegments.Count; i++)
        {
            nextGeneratedVertexId = Mathf.Max(nextGeneratedVertexId, rawSegments[i].startVertexId + 1);
            nextGeneratedVertexId = Mathf.Max(nextGeneratedVertexId, rawSegments[i].endVertexId + 1);
            SeedExplicitBoundaryVertex(rawSegments[i].start, rawSegments[i].startVertexId, generatedVertices);
            SeedExplicitBoundaryVertex(rawSegments[i].end, rawSegments[i].endVertexId, generatedVertices);
        }

        for (int i = 0; i < rawSegments.Count; i++)
        {
            splitPointsBySegment.Add(new List<SegmentSplitPoint>());
            Segment segment = rawSegments[i];

            int startVertexId = segment.startVertexId > 0
                ? segment.startVertexId
                : GetOrCreateGeneratedVertexId(segment.start, generatedVertices, ref nextGeneratedVertexId);
            int endVertexId = segment.endVertexId > 0
                ? segment.endVertexId
                : GetOrCreateGeneratedVertexId(segment.end, generatedVertices, ref nextGeneratedVertexId);

            AddSplitPoint(splitPointsBySegment[i], 0f, segment.start, startVertexId);
            AddSplitPoint(splitPointsBySegment[i], 1f, segment.end, endVertexId);
        }

        for (int i = 0; i < rawSegments.Count; i++)
        {
            for (int j = i + 1; j < rawSegments.Count; j++)
            {
                if (TryGetSegmentIntersectionXZ(rawSegments[i], rawSegments[j], out float tA, out float tB, out Vector3 intersection))
                {
                    int sharedVertexId = GetOrCreateGeneratedVertexId(intersection, generatedVertices, ref nextGeneratedVertexId);
                    AddSplitPoint(splitPointsBySegment[i], tA, intersection, sharedVertexId);
                    AddSplitPoint(splitPointsBySegment[j], tB, intersection, sharedVertexId);
                    continue;
                }

                if (!TryAddCollinearOverlapSplitPoints(
                        rawSegments[i],
                        rawSegments[j],
                        splitPointsBySegment[i],
                        splitPointsBySegment[j],
                        generatedVertices,
                        ref nextGeneratedVertexId))
                {
                    continue;
                }
            }
        }

        Dictionary<string, int> resultIndexByEdgeKey = new Dictionary<string, int>();
        for (int i = 0; i < rawSegments.Count; i++)
        {
            Segment segment = rawSegments[i];
            List<SegmentSplitPoint> splitPoints = splitPointsBySegment[i];
            splitPoints.Sort(static (left, right) => left.t.CompareTo(right.t));

            for (int j = 0; j < splitPoints.Count - 1; j++)
            {
                SegmentSplitPoint start = splitPoints[j];
                SegmentSplitPoint end = splitPoints[j + 1];
                if ((end.point - start.point).sqrMagnitude <= BoundarySplitEpsilon * BoundarySplitEpsilon)
                {
                    continue;
                }

                Segment edge = new Segment
                {
                    start = start.point,
                    end = end.point,
                    startVertexId = start.vertexId,
                    endVertexId = end.vertexId,
                    wall = segment.wall,
                    virtualBoundary = segment.virtualBoundary,
                };

                string edgeKey = BuildUndirectedEdgeKey(edge.start, edge.end);
                if (resultIndexByEdgeKey.TryGetValue(edgeKey, out int existingIndex))
                {
                    Segment existing = results[existingIndex];
                    if (existing.wall == null && edge.wall != null)
                    {
                        existing.wall = edge.wall;
                    }

                    if (existing.virtualBoundary == null && edge.virtualBoundary != null)
                    {
                        existing.virtualBoundary = edge.virtualBoundary;
                    }

                    results[existingIndex] = existing;
                    continue;
                }

                resultIndexByEdgeKey[edgeKey] = results.Count;
                results.Add(edge);
            }
        }

        return results;
    }

    private struct SegmentSplitPoint
    {
        public float t;
        public Vector3 point;
        public int vertexId;
    }

    private struct GeneratedBoundaryVertex
    {
        public Vector3 point;
        public int vertexId;
    }

    private static void AddSplitPoint(List<SegmentSplitPoint> points, float t, Vector3 point, int vertexId)
    {
        if (points == null)
        {
            return;
        }

        for (int i = 0; i < points.Count; i++)
        {
            if (Mathf.Abs(points[i].t - t) > BoundarySplitEpsilon)
            {
                continue;
            }

            if ((points[i].point - point).sqrMagnitude > BoundarySplitEpsilon * BoundarySplitEpsilon)
            {
                continue;
            }

            if (points[i].vertexId <= 0 && vertexId > 0)
            {
                SegmentSplitPoint updated = points[i];
                updated.vertexId = vertexId;
                points[i] = updated;
            }

            return;
        }

        points.Add(new SegmentSplitPoint
        {
            t = Mathf.Clamp01(t),
            point = point,
            vertexId = vertexId,
        });
    }

    private static int GetOrCreateGeneratedVertexId(Vector3 point, List<GeneratedBoundaryVertex> generatedVertices, ref int nextGeneratedVertexId)
    {
        float thresholdSqr = BoundaryVertexSnapThreshold * BoundaryVertexSnapThreshold;
        for (int i = 0; i < generatedVertices.Count; i++)
        {
            if ((generatedVertices[i].point - point).sqrMagnitude <= thresholdSqr)
            {
                return generatedVertices[i].vertexId;
            }
        }

        int created = nextGeneratedVertexId++;
        generatedVertices.Add(new GeneratedBoundaryVertex
        {
            point = point,
            vertexId = created,
        });
        return created;
    }

    private static void SeedExplicitBoundaryVertex(
        Vector3 point,
        int vertexId,
        List<GeneratedBoundaryVertex> generatedVertices)
    {
        if (vertexId <= 0 || generatedVertices == null)
        {
            return;
        }

        float thresholdSqr = BoundaryVertexSnapThreshold * BoundaryVertexSnapThreshold;
        for (int i = 0; i < generatedVertices.Count; i++)
        {
            if ((generatedVertices[i].point - point).sqrMagnitude <= thresholdSqr)
            {
                return;
            }
        }

        generatedVertices.Add(new GeneratedBoundaryVertex
        {
            point = point,
            vertexId = vertexId,
        });
    }

    private static string BuildPointKey(Vector3 point)
    {
        int x = Mathf.RoundToInt(point.x * PointKeyPrecisionScale);
        int y = Mathf.RoundToInt(point.y * PointKeyPrecisionScale);
        int z = Mathf.RoundToInt(point.z * PointKeyPrecisionScale);
        return $"{x}:{y}:{z}";
    }

    private static string BuildUndirectedEdgeKey(Vector3 start, Vector3 end)
    {
        string startKey = BuildPointKey(start);
        string endKey = BuildPointKey(end);
        return string.CompareOrdinal(startKey, endKey) <= 0
            ? $"{startKey}|{endKey}"
            : $"{endKey}|{startKey}";
    }

    private static bool TryAddCollinearOverlapSplitPoints(
        Segment first,
        Segment second,
        List<SegmentSplitPoint> firstSplitPoints,
        List<SegmentSplitPoint> secondSplitPoints,
        List<GeneratedBoundaryVertex> generatedVertices,
        ref int nextGeneratedVertexId)
    {
        Vector2 firstStart = new Vector2(first.start.x, first.start.z);
        Vector2 firstEnd = new Vector2(first.end.x, first.end.z);
        Vector2 secondStart = new Vector2(second.start.x, second.start.z);
        Vector2 secondEnd = new Vector2(second.end.x, second.end.z);

        Vector2 firstDirection = firstEnd - firstStart;
        Vector2 secondDirection = secondEnd - secondStart;
        if (firstDirection.sqrMagnitude <= BoundarySplitEpsilon * BoundarySplitEpsilon ||
            secondDirection.sqrMagnitude <= BoundarySplitEpsilon * BoundarySplitEpsilon)
        {
            return false;
        }

        float crossDirections = Cross(firstDirection, secondDirection);
        if (Mathf.Abs(crossDirections) > BoundarySplitEpsilon)
        {
            return false;
        }

        if (Mathf.Abs(Cross(secondStart - firstStart, firstDirection)) > BoundaryVertexSnapThreshold ||
            Mathf.Abs(Cross(secondEnd - firstStart, firstDirection)) > BoundaryVertexSnapThreshold)
        {
            return false;
        }

        bool addedAny = false;
        addedAny |= TryAddPointOnSegment(first, second.start, firstSplitPoints, generatedVertices, ref nextGeneratedVertexId);
        addedAny |= TryAddPointOnSegment(first, second.end, firstSplitPoints, generatedVertices, ref nextGeneratedVertexId);
        addedAny |= TryAddPointOnSegment(second, first.start, secondSplitPoints, generatedVertices, ref nextGeneratedVertexId);
        addedAny |= TryAddPointOnSegment(second, first.end, secondSplitPoints, generatedVertices, ref nextGeneratedVertexId);
        return addedAny;
    }

    private static bool TryAddPointOnSegment(
        Segment segment,
        Vector3 point,
        List<SegmentSplitPoint> splitPoints,
        List<GeneratedBoundaryVertex> generatedVertices,
        ref int nextGeneratedVertexId)
    {
        if (!TryGetPointParameterOnSegment(segment, point, out float t))
        {
            return false;
        }

        int vertexId = GetOrCreateGeneratedVertexId(point, generatedVertices, ref nextGeneratedVertexId);
        AddSplitPoint(splitPoints, t, point, vertexId);
        return true;
    }

    private static bool TryGetPointParameterOnSegment(Segment segment, Vector3 point, out float t)
    {
        t = 0f;
        Vector2 start = new Vector2(segment.start.x, segment.start.z);
        Vector2 end = new Vector2(segment.end.x, segment.end.z);
        Vector2 candidate = new Vector2(point.x, point.z);
        Vector2 direction = end - start;
        float lengthSqr = direction.sqrMagnitude;
        if (lengthSqr <= BoundarySplitEpsilon * BoundarySplitEpsilon)
        {
            return false;
        }

        Vector2 toPoint = candidate - start;
        if (Mathf.Abs(Cross(toPoint, direction)) > BoundaryVertexSnapThreshold)
        {
            return false;
        }

        t = Vector2.Dot(toPoint, direction) / lengthSqr;
        if (t < -BoundarySplitEpsilon || t > 1f + BoundarySplitEpsilon)
        {
            return false;
        }

        t = Mathf.Clamp01(t);
        return true;
    }

    private static bool TryGetSegmentIntersectionXZ(
        Segment a,
        Segment b,
        out float tA,
        out float tB,
        out Vector3 intersection)
    {
        tA = 0f;
        tB = 0f;
        intersection = Vector3.zero;

        Vector2 p = new Vector2(a.start.x, a.start.z);
        Vector2 r = new Vector2(a.end.x - a.start.x, a.end.z - a.start.z);
        Vector2 q = new Vector2(b.start.x, b.start.z);
        Vector2 s = new Vector2(b.end.x - b.start.x, b.end.z - b.start.z);

        float rxs = Cross(r, s);
        Vector2 qp = q - p;

        if (Mathf.Abs(rxs) <= BoundarySplitEpsilon)
        {
            return false;
        }

        tA = Cross(qp, s) / rxs;
        tB = Cross(qp, r) / rxs;

        if (tA < -BoundarySplitEpsilon || tA > 1f + BoundarySplitEpsilon ||
            tB < -BoundarySplitEpsilon || tB > 1f + BoundarySplitEpsilon)
        {
            return false;
        }

        tA = Mathf.Clamp01(tA);
        tB = Mathf.Clamp01(tB);
        Vector2 intersection2D = p + r * tA;
        intersection = new Vector3(intersection2D.x, a.start.y, intersection2D.y);
        return true;
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    private static List<Vector3> BuildVerticesFromBoundaryVertexIds(List<Segment> edges)
    {
        if (edges == null || edges.Count < 3)
        {
            return null;
        }

        Dictionary<int, List<int>> adjacency = new Dictionary<int, List<int>>();
        Dictionary<int, Vector3> pointByVertexId = new Dictionary<int, Vector3>();

        for (int i = 0; i < edges.Count; i++)
        {
            Segment edge = edges[i];
            if (edge.startVertexId <= 0 || edge.endVertexId <= 0)
            {
                return null;
            }

            AddEdgeToAdjacency(adjacency, edge.startVertexId, i);
            AddEdgeToAdjacency(adjacency, edge.endVertexId, i);
            pointByVertexId[edge.startVertexId] = edge.start;
            pointByVertexId[edge.endVertexId] = edge.end;
        }

        foreach (KeyValuePair<int, List<int>> pair in adjacency)
        {
            if (pair.Value.Count != 2)
            {
                return null;
            }
        }

        Segment firstEdge = edges[0];
        List<Vector3> orderedVertices = new List<Vector3>();
        HashSet<int> visitedEdges = new HashSet<int>();
        int currentVertexId = firstEdge.startVertexId;
        int edgeIndex = 0;

        while (edgeIndex >= 0 && visitedEdges.Count < edges.Count)
        {
            visitedEdges.Add(edgeIndex);
            Segment currentEdge = edges[edgeIndex];
            orderedVertices.Add(pointByVertexId[currentVertexId]);

            int nextVertexId = currentEdge.startVertexId == currentVertexId ? currentEdge.endVertexId : currentEdge.startVertexId;
            if (nextVertexId <= 0)
            {
                return null;
            }

            int nextEdgeIndex = -1;
            List<int> connectedEdges = adjacency[nextVertexId];
            for (int i = 0; i < connectedEdges.Count; i++)
            {
                int candidateIndex = connectedEdges[i];
                if (!visitedEdges.Contains(candidateIndex))
                {
                    nextEdgeIndex = candidateIndex;
                    break;
                }
            }

            currentVertexId = nextVertexId;
            edgeIndex = nextEdgeIndex;
        }

        if (visitedEdges.Count != edges.Count || currentVertexId != firstEdge.startVertexId)
        {
            return null;
        }

        return orderedVertices;
    }

    private static List<Vector3> BuildVerticesByBoundaryEndpointDistance(List<Segment> edges, float endpointMatchThreshold)
    {
        if (edges == null || edges.Count < 3)
        {
            return null;
        }

        float endpointThresholdSqr = endpointMatchThreshold * endpointMatchThreshold;
        List<Vector3> vertices = new List<Vector3>(edges.Count);
        HashSet<int> visitedIndices = new HashSet<int>();
        Segment currentEdge = edges[0];
        vertices.Add(currentEdge.start);
        visitedIndices.Add(0);
        Vector3 currentPoint = currentEdge.end;

        while (visitedIndices.Count < edges.Count)
        {
            int nextIndex = -1;
            bool useStartPoint = true;
            for (int i = 0; i < edges.Count; i++)
            {
                if (visitedIndices.Contains(i))
                {
                    continue;
                }

                if ((currentPoint - edges[i].start).sqrMagnitude < endpointThresholdSqr)
                {
                    nextIndex = i;
                    useStartPoint = true;
                    break;
                }

                if ((currentPoint - edges[i].end).sqrMagnitude < endpointThresholdSqr)
                {
                    nextIndex = i;
                    useStartPoint = false;
                    break;
                }
            }

            if (nextIndex < 0)
            {
                return null;
            }

            visitedIndices.Add(nextIndex);
            Segment nextEdge = edges[nextIndex];
            if (useStartPoint)
            {
                vertices.Add(nextEdge.start);
                currentPoint = nextEdge.end;
            }
            else
            {
                vertices.Add(nextEdge.end);
                currentPoint = nextEdge.start;
            }
        }

        return vertices;
    }

    private static void AddEdgeToAdjacency(Dictionary<int, List<int>> adjacency, int vertexId, int edgeIndex)
    {
        if (!adjacency.TryGetValue(vertexId, out List<int> list))
        {
            list = new List<int>();
            adjacency[vertexId] = list;
        }

        list.Add(edgeIndex);
    }
}
