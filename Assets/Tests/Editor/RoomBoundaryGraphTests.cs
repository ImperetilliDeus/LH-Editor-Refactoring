using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Exercises the engine-independent room graph directly; the same file also runs in core/LH.Core.Tests.
public class RoomBoundaryGraphTests
{
    private const float Tolerance = 0.0001f;

    private sealed class TestWall
    {
        public TestWall(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    private sealed class TestBoundary
    {
    }

    [Test]
    public void TryBuildOrderedVertices_WalksARectangleByVertexIds()
    {
        List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment> segments = Rectangle(1);

        bool built = RoomBoundaryGraph<TestWall, TestBoundary>.TryBuildOrderedVertices(segments, 0.1f, out List<Vector3> vertices);

        Assert.That(built, Is.True);
        Assert.That(vertices, Has.Count.EqualTo(4));
        Assert.That(vertices[0], Is.EqualTo(new Vector3(0f, 0f, 0f)));
        Assert.That(vertices[2], Is.EqualTo(new Vector3(3f, 0f, 2f)));
    }

    [Test]
    public void TryBuildOrderedVertices_MatchesUnknownVertexIdsByPosition()
    {
        List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment> segments = Rectangle(0);

        bool built = RoomBoundaryGraph<TestWall, TestBoundary>.TryBuildOrderedVertices(segments, 0.1f, out List<Vector3> vertices);

        Assert.That(built, Is.True);
        Assert.That(vertices, Has.Count.EqualTo(4));
    }

    [Test]
    public void BuildPlanarGraph_ClosedRectangleMakesOneFaceWithAllWalls()
    {
        List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment> segments = Rectangle(1);

        RoomPlanarGraph<TestWall, TestBoundary> graph = RoomBoundaryGraph<TestWall, TestBoundary>.BuildPlanarGraph(segments);

        Assert.That(graph.Faces, Has.Count.EqualTo(1));
        Assert.That(graph.Faces[0].Walls, Has.Count.EqualTo(4));
        Assert.That(graph.Faces[0].SignedArea, Is.EqualTo(6f).Within(Tolerance));
    }

    [Test]
    public void BuildPlanarGraph_SharedWallBelongsToBothRooms()
    {
        TestWall shared = new TestWall("shared");
        var segments = new List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment>
        {
            Segment(new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), 1, 2, new TestWall("bottom-left")),
            Segment(new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f), 2, 3, new TestWall("bottom-right")),
            Segment(new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 2f), 3, 4, new TestWall("right")),
            Segment(new Vector3(4f, 0f, 2f), new Vector3(2f, 0f, 2f), 4, 5, new TestWall("top-right")),
            Segment(new Vector3(2f, 0f, 2f), new Vector3(0f, 0f, 2f), 5, 6, new TestWall("top-left")),
            Segment(new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, 0f), 6, 1, new TestWall("left")),
            Segment(new Vector3(2f, 0f, 0f), new Vector3(2f, 0f, 2f), 2, 5, shared),
        };

        RoomPlanarGraph<TestWall, TestBoundary> graph = RoomBoundaryGraph<TestWall, TestBoundary>.BuildPlanarGraph(segments);

        var rooms = new List<RoomPlanarGraph<TestWall, TestBoundary>.Face>();
        foreach (RoomPlanarGraph<TestWall, TestBoundary>.Face face in graph.Faces)
        {
            if (Mathf.Abs(face.SignedArea - 4f) <= Tolerance)
            {
                rooms.Add(face);
            }
        }

        Assert.That(rooms, Has.Count.EqualTo(2));
        Assert.That(rooms[0].Walls, Does.Contain(shared));
        Assert.That(rooms[1].Walls, Does.Contain(shared));
    }

    [Test]
    public void BuildPlanarGraph_VirtualBoundarySplitsAPolygonIntoTwoFaces()
    {
        var polygon = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            new Vector3(4f, 0f, 2f),
            new Vector3(0f, 0f, 2f),
        };
        TestBoundary boundary = new TestBoundary();
        var segments = new List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment>();
        RoomBoundaryGraph<TestWall, TestBoundary>.AppendPolygonSegments(polygon, segments);
        segments.Add(new RoomBoundaryGraph<TestWall, TestBoundary>.Segment
        {
            start = new Vector3(2f, 0f, 0f),
            end = new Vector3(2f, 0f, 2f),
            virtualBoundary = boundary,
        });

        RoomPlanarGraph<TestWall, TestBoundary> graph = RoomBoundaryGraph<TestWall, TestBoundary>.BuildPlanarGraph(segments);

        Assert.That(graph.Faces, Has.Count.EqualTo(2));
        Assert.That(graph.Faces[0].VirtualBoundaries, Does.Contain(boundary));
        Assert.That(graph.Faces[1].VirtualBoundaries, Does.Contain(boundary));
    }

    [Test]
    public void AppendPolygonSegments_SkipsZeroLengthEdgesAndKeepsCornerNumbers()
    {
        var polygon = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, 0f),
            new Vector3(2f, 0f, 0f),
            new Vector3(0f, 0f, 2f),
        };
        var segments = new List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment>();

        RoomBoundaryGraph<TestWall, TestBoundary>.AppendPolygonSegments(polygon, segments);

        Assert.That(segments, Has.Count.EqualTo(3));
        Assert.That(segments[0].startVertexId, Is.EqualTo(2));
        Assert.That(segments[2].endVertexId, Is.EqualTo(1));
    }

    private static List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment> Rectangle(int firstVertexId)
    {
        int Id(int offset) => firstVertexId > 0 ? firstVertexId + offset : 0;
        int wrap = firstVertexId > 0 ? firstVertexId : 0;
        return new List<RoomBoundaryGraph<TestWall, TestBoundary>.Segment>
        {
            Segment(new Vector3(0f, 0f, 0f), new Vector3(3f, 0f, 0f), Id(0), Id(1), new TestWall("south")),
            Segment(new Vector3(3f, 0f, 0f), new Vector3(3f, 0f, 2f), Id(1), Id(2), new TestWall("east")),
            Segment(new Vector3(3f, 0f, 2f), new Vector3(0f, 0f, 2f), Id(2), Id(3), new TestWall("north")),
            Segment(new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, 0f), Id(3), wrap, new TestWall("west")),
        };
    }

    private static RoomBoundaryGraph<TestWall, TestBoundary>.Segment Segment(Vector3 start, Vector3 end, int startVertexId, int endVertexId, TestWall wall)
    {
        return new RoomBoundaryGraph<TestWall, TestBoundary>.Segment
        {
            start = start,
            end = end,
            startVertexId = startVertexId,
            endVertexId = endVertexId,
            wall = wall,
        };
    }
}
