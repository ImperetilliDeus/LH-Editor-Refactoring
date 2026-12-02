using System.Collections.Generic;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Straightening walls in the web editing session runs the editor's LhWorkStateWallStraightener on the document:
// walls within a degree of an axis end up on it, joined ends stay joined, doors keep their place in the world and
// room corners on wall ends follow them.
public class WallStraightenEditSessionTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void LeaningSquare_EndsOnTheAxesWithItsDoorAndRoomCornerFollowing()
    {
        EditSession session = LeaningSquare();
        session.Select(0);
        Assert.That(session.AddOpening(OpeningPlacementType.Door, "unknown"), Is.Empty);
        float doorX = DoorWorldX(session.Document.walls[0]);
        Assert.That(session.AddRoom(new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(30f, 0f, 0.3f),
            new Vector3(30.3f, 0f, 30f),
            new Vector3(0f, 0f, 30f),
        }), Is.Empty);

        LhWallStraightenResult result = session.StraightenWalls();

        Assert.That(result.Success, Is.True);
        Assert.That(result.ChangedWallCount, Is.GreaterThan(0));
        List<LhWorkWallDto> walls = session.Document.walls;
        for (int i = 0; i < walls.Count; i++)
        {
            Vector3 start = walls[i].start.ToVector3();
            Vector3 end = walls[i].end.ToVector3();
            Assert.That(Mathf.Abs(start.x - end.x) < Tolerance || Mathf.Abs(start.z - end.z) < Tolerance, Is.True, $"wall {i} lies on an axis");
            Vector3 nextStart = walls[(i + 1) % walls.Count].start.ToVector3();
            Assert.That(Vector3.Distance(end, nextStart), Is.LessThan(Tolerance), $"wall {i} still meets the next one");
        }

        Assert.That(DoorWorldX(walls[0]), Is.EqualTo(doorX).Within(1e-3f), "the door keeps its place");
        Vector3 corner = session.Document.rooms[0].boundaryVertices.ConvertAll(vertex => vertex.ToVector3()).Find(point => point.x > 15f && point.z < 15f);
        Assert.That(Vector3.Distance(corner, walls[0].end.ToVector3()), Is.LessThan(Tolerance), "the room corner follows the wall end");

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        var reopened = new EditSession(SceneExporter.Catalog);
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.StraightenWalls().ChangedWallCount, Is.EqualTo(0), "the saved walls are already straight");
    }

    [Test]
    public void StraightWalls_StayAsTheyAre()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(30f, 0f, 0f));
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 20f));
        string? before = session.Save(out _);

        LhWallStraightenResult result = session.StraightenWalls();

        Assert.That(result.Success, Is.True);
        Assert.That(result.ChangedWallCount, Is.EqualTo(0), "a 45 degree wall is not turned");
        Assert.That(session.Save(out _), Is.EqualTo(before));
    }

    [Test]
    public void EditApi_ReportsWhatMoved()
    {
        EditApi.New();
        EditApi.AddWall(0, 0, 30, 0.3);
        using JsonDocument straightened = JsonDocument.Parse(EditApi.StraightenWalls());
        using JsonDocument again = JsonDocument.Parse(EditApi.StraightenWalls());

        Assert.That(straightened.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(straightened.RootElement.GetProperty("message").GetString(), Does.StartWith("벽 1개를 곧게 폈습니다."));
        JsonElement segment = straightened.RootElement.GetProperty("plan").GetProperty("walls")[0].GetProperty("segments")[0];
        Assert.That(segment.GetProperty("start").GetProperty("y").GetSingle(), Is.EqualTo(segment.GetProperty("end").GetProperty("y").GetSingle()).Within(Tolerance));
        Assert.That(again.RootElement.GetProperty("message").GetString(), Does.Contain("바꾼 것이 없습니다"));
    }

    // A 30 x 30 square whose walls lean about half a degree, drawn end to end so their ends share vertices.
    private static EditSession LeaningSquare()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(30f, 0f, 0.3f));
        session.AddWall(new Vector3(30f, 0f, 0.3f), new Vector3(30.3f, 0f, 30f));
        session.AddWall(new Vector3(30.3f, 0f, 30f), new Vector3(0f, 0f, 30f));
        session.AddWall(new Vector3(0f, 0f, 30f), new Vector3(0f, 0f, 0f));
        return session;
    }

    private static float DoorWorldX(LhWorkWallDto wall)
    {
        Vector3 start = wall.start.ToVector3();
        Vector3 end = wall.end.ToVector3();
        float length = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
        return start.x + (end.x - start.x) * (wall.openings[0].centerDistance / length);
    }
}
