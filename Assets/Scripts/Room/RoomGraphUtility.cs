using System.Collections.Generic;
using UnityEngine;
using WallRoomGraph = RoomBoundaryGraph<Wall, VirtualBoundary>;

// Scene side of the room graph: turns active walls and virtual boundaries into segments for the core
// RoomBoundaryGraph. A wall inside an opening container stands for the whole container line.
public static class RoomGraphUtility
{
    public static bool TryBuildOrderedVertices(HashSet<Wall> wallSet, float endpointMatchThreshold, out List<Vector3> vertices)
    {
        return TryBuildOrderedVertices(wallSet, endpointMatchThreshold, null, out vertices);
    }

    public static bool TryBuildOrderedVertices(
        HashSet<Wall> wallSet,
        float endpointMatchThreshold,
        IEnumerable<VirtualBoundary> virtualBoundaries,
        out List<Vector3> vertices)
    {
        return WallRoomGraph.TryBuildOrderedVertices(BuildSegments(wallSet, virtualBoundaries), endpointMatchThreshold, out vertices);
    }

    public static RoomPlanarGraph<Wall, VirtualBoundary> BuildPlanarGraph(HashSet<Wall> wallSet, IEnumerable<VirtualBoundary> virtualBoundaries)
    {
        return WallRoomGraph.BuildPlanarGraph(BuildSegments(wallSet, virtualBoundaries));
    }

    public static RoomPlanarGraph<Wall, VirtualBoundary> BuildPlanarGraph(List<Vector3> outerPolygon, IEnumerable<VirtualBoundary> virtualBoundaries)
    {
        List<WallRoomGraph.Segment> segments = new List<WallRoomGraph.Segment>();
        WallRoomGraph.AppendPolygonSegments(outerPolygon, segments);
        AppendVirtualBoundarySegments(virtualBoundaries, segments);
        return WallRoomGraph.BuildPlanarGraph(segments);
    }

    private static List<WallRoomGraph.Segment> BuildSegments(IEnumerable<Wall> walls, IEnumerable<VirtualBoundary> virtualBoundaries)
    {
        List<WallRoomGraph.Segment> segments = new List<WallRoomGraph.Segment>();
        HashSet<WallOpeningContainer> processedContainers = new HashSet<WallOpeningContainer>();
        HashSet<Wall> processedWalls = new HashSet<Wall>();

        if (walls != null)
        {
            foreach (Wall wall in walls)
            {
                if (wall == null || !wall.gameObject.activeInHierarchy)
                {
                    continue;
                }

                WallOpeningContainer container = wall.GetComponentInParent<WallOpeningContainer>();
                if (container != null)
                {
                    if (!processedContainers.Add(container))
                    {
                        continue;
                    }

                    segments.Add(new WallRoomGraph.Segment
                    {
                        start = container.WallStart,
                        end = container.WallEnd,
                        startVertexId = container.OuterStartVertexId,
                        endVertexId = container.OuterEndVertexId,
                        wall = wall,
                    });
                    continue;
                }

                if (!processedWalls.Add(wall))
                {
                    continue;
                }

                segments.Add(new WallRoomGraph.Segment
                {
                    start = wall.Data.startPoint,
                    end = wall.Data.endPoint,
                    startVertexId = wall.StartVertexId,
                    endVertexId = wall.EndVertexId,
                    wall = wall,
                });
            }
        }

        AppendVirtualBoundarySegments(virtualBoundaries, segments);
        return segments;
    }

    private static void AppendVirtualBoundarySegments(IEnumerable<VirtualBoundary> virtualBoundaries, List<WallRoomGraph.Segment> segments)
    {
        if (virtualBoundaries == null)
        {
            return;
        }

        foreach (VirtualBoundary virtualBoundary in virtualBoundaries)
        {
            if (virtualBoundary == null || !virtualBoundary.isActiveAndEnabled || !virtualBoundary.IncludeInRoomGraph)
            {
                continue;
            }

            if (!virtualBoundary.TryGetResolvedEndpoints(out Vector3 startPoint, out Vector3 endPoint))
            {
                continue;
            }

            segments.Add(new WallRoomGraph.Segment
            {
                start = startPoint,
                end = endPoint,
                startVertexId = virtualBoundary.StartVertexId,
                endVertexId = virtualBoundary.EndVertexId,
                virtualBoundary = virtualBoundary,
            });
        }
    }
}
