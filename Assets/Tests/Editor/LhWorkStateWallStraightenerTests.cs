using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class LhWorkStateWallStraightenerTests
{
    private const float Tolerance = 0.0001f;

    [Test]
    public void SlightlyTurnedWall_LiesOnTheAxisAndStaysJoinedToItsNeighbours()
    {
        // A 10 x 10 square whose right wall leans 0.2 degrees (3.5 mm over 10 units).
        LhWorkStateDto state = State(
            Wall("bottom", 0f, 0f, 10f, 0f, 1, 2),
            Wall("right", 10f, 0f, 10.035f, 10f, 2, 3),
            Wall("top", 10.035f, 10f, 0f, 10f, 3, 4),
            Wall("left", 0f, 10f, 0f, 0f, 4, 1));

        LhWallStraightenResult result = LhWorkStateWallStraightener.Straighten(state);

        Assert.That(result.Success, Is.True);
        Assert.That(state.walls[1].start.x, Is.EqualTo(state.walls[1].end.x).Within(Tolerance));
        AssertSamePoint(state.walls[0].end, state.walls[1].start);
        AssertSamePoint(state.walls[1].end, state.walls[2].start);
        Assert.That(state.walls[2].start.z, Is.EqualTo(state.walls[2].end.z).Within(Tolerance));
        Assert.That(result.ChangedWallCount, Is.EqualTo(3));
        Assert.That(result.MaxMoveMillimeters, Is.EqualTo(1.75f).Within(0.01f), "each end moves half the lean");
    }

    [Test]
    public void WallTurnedMoreThanADegree_IsLeftAlone()
    {
        LhWorkStateDto state = State(Wall("slanted", 0f, 0f, 10f, 0.35f, 1, 2));

        LhWallStraightenResult result = LhWorkStateWallStraightener.Straighten(state);

        Assert.That(result.ChangedWallCount, Is.EqualTo(0));
        Assert.That(state.walls[0].end.z, Is.EqualTo(0.35f).Within(Tolerance));
    }

    [Test]
    public void EndStandingOnAWall_FollowsItAndKeepsItsOffset()
    {
        // A horizontal wall leaning 0.1 degrees and a cross wall standing on it 0.2 units off its centre line.
        LhWorkStateDto state = State(
            Wall("host", 0f, 0f, 20f, 0.035f, 1, 2),
            Wall("cross", 10f, 0.2175f, 10f, 10f, 3, 4));

        LhWorkStateWallStraightener.Straighten(state);

        float hostZ = state.walls[0].start.z;
        Assert.That(state.walls[0].end.z, Is.EqualTo(hostZ).Within(Tolerance));
        Assert.That(state.walls[1].start.z - hostZ, Is.EqualTo(0.2f).Within(Tolerance));
        Assert.That(state.walls[1].start.x, Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void EndsSharingAVertexAFewMillimetresApart_AreJoined()
    {
        LhWorkStateDto state = State(
            Wall("a", -0.1805f, -1.0229f, -0.1203f, -29.8436f, 28, 37),
            Wall("b", -0.1803f, -1.0998f, 26.5343f, -1.0996f, 28, 22));

        LhWorkStateWallStraightener.Straighten(state);

        AssertSamePoint(state.walls[0].start, state.walls[1].start);
        Assert.That(state.walls[0].start.x, Is.EqualTo(state.walls[0].end.x).Within(Tolerance));
        Assert.That(state.walls[1].start.z, Is.EqualTo(state.walls[1].end.z).Within(Tolerance));
    }

    [Test]
    public void CornerDrawnALittleShort_IsJoinedAsTheViewerJoinsIt()
    {
        // The vertical wall stands 7.7 mm inside the horizontal wall's end with its own vertex.
        LhWorkStateDto state = State(
            Wall("horizontal", 0f, 0f, 10f, 0f, 1, 2),
            Wall("vertical", 9.923f, 0f, 9.923f, 10f, 3, 4));

        LhWorkStateWallStraightener.Straighten(state);

        AssertSamePoint(state.walls[0].end, state.walls[1].start);
        Assert.That(state.walls[1].start.x, Is.EqualTo(state.walls[1].end.x).Within(Tolerance));
    }

    [Test]
    public void Door_KeepsItsPlaceInTheWorld()
    {
        LhWorkWallDto wall = Wall("doorWall", 0f, 0f, 20f, 0.2f, 1, 2);
        wall.openings.Add(new LhWorkOpeningDto { type = "Door", centerDistance = 5f, width = 2f, height = 20f, depth = 0.5f });
        LhWorkStateDto state = State(wall);
        Vector3 before = OpeningCenter(wall);

        LhWorkStateWallStraightener.Straighten(state);

        Vector3 after = OpeningCenter(state.walls[0]);
        Assert.That(after.x, Is.EqualTo(before.x).Within(0.001f));
    }

    [Test]
    public void RoomCornerOnAWallEnd_MovesWithIt()
    {
        LhWorkStateDto state = State(
            Wall("bottom", 0f, 0f, 10f, 0f, 1, 2),
            Wall("right", 10f, 0f, 10.035f, 10f, 2, 3));
        state.rooms.Add(new LhWorkRoomDto
        {
            boundaryVertices = new List<LhWorkVector3Dto> { Point(0f, 0f), Point(10f, 0f), Point(10.035f, 10f), Point(5f, 5f) },
        });

        LhWorkStateWallStraightener.Straighten(state);

        List<LhWorkVector3Dto> corners = state.rooms[0].boundaryVertices;
        AssertSamePoint(corners[2], state.walls[1].end);
        Assert.That(corners[3].x, Is.EqualTo(5f).Within(Tolerance), "a corner away from wall ends stays");
    }

    private static Vector3 OpeningCenter(LhWorkWallDto wall)
    {
        var start = new Vector3(wall.start.x, 0f, wall.start.z);
        var end = new Vector3(wall.end.x, 0f, wall.end.z);
        Vector3 direction = (end - start).normalized;
        return start + direction * wall.openings[0].centerDistance;
    }

    private static void AssertSamePoint(LhWorkVector3Dto expected, LhWorkVector3Dto actual)
    {
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance));
        Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance));
    }

    private static LhWorkStateDto State(params LhWorkWallDto[] walls)
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.AddRange(walls);
        return state;
    }

    private static LhWorkWallDto Wall(string name, float startX, float startZ, float endX, float endZ, int startVertexId, int endVertexId)
    {
        return new LhWorkWallDto
        {
            id = name,
            name = name,
            start = Point(startX, startZ),
            end = Point(endX, endZ),
            thickness = 1.5f,
            height = 22f,
            centerY = 11f,
            startVertexId = startVertexId,
            endVertexId = endVertexId,
        };
    }

    private static LhWorkVector3Dto Point(float x, float z)
    {
        return new LhWorkVector3Dto { x = x, y = 0f, z = z };
    }
}
