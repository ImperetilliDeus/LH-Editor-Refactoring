using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    // Floor and ceiling meshes for the viewer export, and a room outline rebuilt from its walls.
    public static class LhSurfaceMesh
    {
        public static LhMeshDto Empty()
        {
            return new LhMeshDto
            {
                vertices = new List<LhVector3Dto>(),
                triangles = new List<int>(),
                normals = new List<LhVector3Dto>(),
                uvs = new List<LhVector2Dto>(),
            };
        }

        // One mesh holding every region, vertices relative to center. UVs are world XZ, or 0..1 over the bounds
        // of all regions when normalizeUvs is set (the legacy format).
        public static LhMeshDto FromRegions(IReadOnlyList<List<Vector3>> surfaceRegions, Vector3 center, Vector3 normal, bool normalizeUvs)
        {
            LhMeshDto dto = Empty();
            if (surfaceRegions == null || surfaceRegions.Count == 0)
            {
                return dto;
            }

            Vector3 min = Vector3.zero;
            Vector3 max = Vector3.zero;
            bool hasBounds = false;
            var localRegions = new List<List<Vector3>>(surfaceRegions.Count);
            for (int i = 0; i < surfaceRegions.Count; i++)
            {
                List<Vector3> region = surfaceRegions[i];
                if (region == null || region.Count < 3)
                {
                    continue;
                }

                var localRegion = new List<Vector3>(region.Count);
                for (int j = 0; j < region.Count; j++)
                {
                    Vector3 localVertex = region[j] - center;
                    localRegion.Add(localVertex);
                    if (!hasBounds)
                    {
                        min = localVertex;
                        max = localVertex;
                        hasBounds = true;
                    }
                    else
                    {
                        min = Vector3.Min(min, localVertex);
                        max = Vector3.Max(max, localVertex);
                    }
                }

                localRegions.Add(localRegion);
            }

            if (!hasBounds)
            {
                return dto;
            }

            float sizeX = Mathf.Max(max.x - min.x, 0.0001f);
            float sizeZ = Mathf.Max(max.z - min.z, 0.0001f);
            for (int i = 0; i < localRegions.Count; i++)
            {
                List<Vector3> localRegion = localRegions[i];
                int vertexOffset = dto.vertices.Count;
                for (int j = 0; j < localRegion.Count; j++)
                {
                    Vector3 localVertex = localRegion[j];
                    dto.vertices.Add(LhVector3Dto.FromVector3(localVertex));
                    dto.normals.Add(LhVector3Dto.FromVector3(normal));
                    Vector2 uv = normalizeUvs
                        ? new Vector2((localVertex.x - min.x) / sizeX, (localVertex.z - min.z) / sizeZ)
                        : new Vector2(localVertex.x, localVertex.z);
                    dto.uvs.Add(LhVector2Dto.FromVector2(uv));
                }

                var triangles = new List<int>();
                var polygonIndices = new List<int>();
                if (!PolygonUtility.TryTriangulatePolygon(localRegion, triangles, polygonIndices))
                {
                    for (int j = 1; j < localRegion.Count - 1; j++)
                    {
                        triangles.Add(0);
                        triangles.Add(j);
                        triangles.Add(j + 1);
                    }
                }

                if (ShouldFlipTriangleWinding(localRegion, triangles, normal))
                {
                    for (int j = 0; j + 2 < triangles.Count; j += 3)
                    {
                        int temp = triangles[j + 1];
                        triangles[j + 1] = triangles[j + 2];
                        triangles[j + 2] = temp;
                    }
                }

                for (int j = 0; j < triangles.Count; j++)
                {
                    dto.triangles.Add(vertexOffset + triangles[j]);
                }
            }

            return dto;
        }

        // Walks the wall graph from the first wall's start back to it. Returns null unless the walls form one
        // closed loop. Points are matched on the XZ plane to the millimetre.
        public static List<Vector3> PolygonFromWalls(IEnumerable<WallData> walls)
        {
            if (walls == null)
            {
                return null;
            }

            var positionsByKey = new Dictionary<string, Vector3>();
            var neighborsByKey = new Dictionary<string, HashSet<string>>();
            string firstKey = null;

            foreach (WallData wall in walls)
            {
                if (wall == null)
                {
                    continue;
                }

                Vector3 start = FlattenWallPoint(wall.startPoint);
                Vector3 end = FlattenWallPoint(wall.endPoint);
                string startKey = BuildVertexKey(start);
                string endKey = BuildVertexKey(end);
                if (startKey == endKey)
                {
                    continue;
                }

                if (firstKey == null)
                {
                    firstKey = startKey;
                }

                positionsByKey[startKey] = start;
                positionsByKey[endKey] = end;
                AddNeighbor(neighborsByKey, startKey, endKey);
                AddNeighbor(neighborsByKey, endKey, startKey);
            }

            if (firstKey == null || !neighborsByKey.TryGetValue(firstKey, out HashSet<string> firstNeighbors) || firstNeighbors.Count == 0)
            {
                return null;
            }

            var orderedVertices = new List<Vector3>();
            var visitedEdges = new HashSet<string>();
            string previousKey = null;
            string currentKey = firstKey;

            for (int i = 0; i < neighborsByKey.Count + 2; i++)
            {
                orderedVertices.Add(positionsByKey[currentKey]);

                if (!neighborsByKey.TryGetValue(currentKey, out HashSet<string> neighbors) || neighbors.Count == 0)
                {
                    return null;
                }

                string nextKey = null;
                foreach (string candidate in neighbors)
                {
                    if (candidate != previousKey)
                    {
                        nextKey = candidate;
                        break;
                    }
                }

                if (nextKey == null)
                {
                    nextKey = previousKey;
                }

                if (nextKey == null)
                {
                    return null;
                }

                string edgeKey = BuildEdgeKey(currentKey, nextKey);
                if (!visitedEdges.Add(edgeKey))
                {
                    if (nextKey == firstKey)
                    {
                        break;
                    }

                    return null;
                }

                previousKey = currentKey;
                currentKey = nextKey;
                if (currentKey == firstKey)
                {
                    break;
                }
            }

            List<Vector3> sanitized = PolygonUtility.CreateSanitizedPolygonCopy(orderedVertices);
            return sanitized.Count >= 3 ? sanitized : null;
        }

        private static bool ShouldFlipTriangleWinding(IReadOnlyList<Vector3> vertices, IReadOnlyList<int> triangles, Vector3 expectedNormal)
        {
            if (vertices == null || triangles == null || triangles.Count < 3)
            {
                return expectedNormal.y < 0f;
            }

            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                int aIndex = triangles[i];
                int bIndex = triangles[i + 1];
                int cIndex = triangles[i + 2];
                if (aIndex < 0 || bIndex < 0 || cIndex < 0 ||
                    aIndex >= vertices.Count || bIndex >= vertices.Count || cIndex >= vertices.Count)
                {
                    continue;
                }

                Vector3 normal = Vector3.Cross(vertices[bIndex] - vertices[aIndex], vertices[cIndex] - vertices[aIndex]);
                return Vector3.Dot(normal, expectedNormal) < 0f;
            }

            return expectedNormal.y < 0f;
        }

        private static Vector3 FlattenWallPoint(Vector3 point)
        {
            return new Vector3(point.x, 0f, point.z);
        }

        private static string BuildVertexKey(Vector3 point)
        {
            return $"{Mathf.RoundToInt(point.x * 1000f)}:{Mathf.RoundToInt(point.z * 1000f)}";
        }

        private static string BuildEdgeKey(string first, string second)
        {
            return string.CompareOrdinal(first, second) <= 0
                ? $"{first}|{second}"
                : $"{second}|{first}";
        }

        private static void AddNeighbor(Dictionary<string, HashSet<string>> neighborsByKey, string key, string neighbor)
        {
            if (!neighborsByKey.TryGetValue(key, out HashSet<string> neighbors))
            {
                neighbors = new HashSet<string>();
                neighborsByKey[key] = neighbors;
            }

            neighbors.Add(neighbor);
        }
    }
}
