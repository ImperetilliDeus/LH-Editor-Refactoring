using System.Collections.Generic;
using System.Linq;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Rooms made from the areas the walls close off: added like hand-drawn rooms, door openings closed for the outline
// only, and rooms already there left as they are.
public class AutoRoomEditSessionTests
{
    private const float Tolerance = 0.01f;

    [Test]
    public void AutoCreateRooms_MakesARoomOnEachSideOfAPartitionWithADoorGap()
    {
        EditSession session = TwoRoomPlan();

        AutoRoomOutcome outcome = session.AutoCreateRooms();

        Assert.That(outcome.CreatedCount, Is.EqualTo(2));
        Assert.That(session.Document.rooms.Count, Is.EqualTo(2));
        Assert.That(session.Document.rooms.All(room => room.isManualRoom), Is.True, "saved like hand-drawn rooms");
        Assert.That(session.Document.rooms.Select(room => room.name).Distinct().Count(), Is.EqualTo(2));
        foreach (LhWorkRoomDto room in session.Document.rooms)
        {
            Assert.That(Mathf.Abs(PolygonXZ.SignedArea(room.boundaryVertices.Select(vertex => vertex.ToVector3()).ToList())), Is.EqualTo(1200f).Within(Tolerance));
        }

        Assert.That(session.Document.walls.Count, Is.EqualTo(5), "the door gap is closed for the outline only");
        Assert.That(session.SelectedRoom, Is.EqualTo(-1));
    }

    [Test]
    public void AutoCreateRooms_LeavesAreasThatAlreadyHaveARoom()
    {
        EditSession session = TwoRoomPlan();
        session.AddRoom(new List<Vector3> { new Vector3(2f, 0f, 2f), new Vector3(20f, 0f, 2f), new Vector3(20f, 0f, 20f), new Vector3(2f, 0f, 20f) });

        AutoRoomOutcome first = session.AutoCreateRooms();
        AutoRoomOutcome second = session.AutoCreateRooms();

        Assert.That(first.CreatedCount, Is.EqualTo(1));
        Assert.That(first.KeptCount, Is.EqualTo(1));
        Assert.That(second.CreatedCount, Is.EqualTo(0));
        Assert.That(second.KeptCount, Is.EqualTo(2));
        Assert.That(session.Document.rooms.Count, Is.EqualTo(2));
    }

    [Test]
    public void AutoCreateRooms_SurviveSavingAndOpening()
    {
        EditSession session = TwoRoomPlan();
        session.AutoCreateRooms();

        string? saved = session.Save(out string error);
        EditSession reopened = NewSession();
        reopened.Open(saved!);

        Assert.That(error, Is.Empty);
        Assert.That(reopened.Document.rooms.Count, Is.EqualTo(2));
    }

    [Test]
    public void AutoCreateRooms_MakesNothingFromOpenWalls()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(60f, 0f, 0f));
        session.AddWall(new Vector3(60f, 0f, 0f), new Vector3(60f, 0f, 40f));

        AutoRoomOutcome outcome = session.AutoCreateRooms();

        Assert.That(outcome.CreatedCount, Is.EqualTo(0));
        Assert.That(session.Document.rooms, Is.Empty);
    }

    [Test]
    public void RasterApply_CanAddTheRoomsTheRecognisedWallsCloseOff()
    {
        EditSession session = NewSession();
        var request = new PlanRasterRequest { PixelWidth = 200, PixelHeight = 150, Bx = 100.0, RealDistanceMm = 1000.0 };
        session.RasterRecognize(Room(), 200, 150, request);

        RasterApplyOutcome outcome = session.RasterApply(createRooms: true);

        Assert.That(outcome.Ok, Is.True, outcome.Error);
        Assert.That(outcome.WallCount, Is.EqualTo(4));
        Assert.That(outcome.RoomCount, Is.EqualTo(1));
        Assert.That(session.Document.rooms.Count, Is.EqualTo(1));
    }

    // A 6 x 4 m outline split by a partition standing on the bottom wall with a 1 m door gap at the top.
    private static EditSession TwoRoomPlan()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(60f, 0f, 0f));
        session.AddWall(new Vector3(60f, 0f, 0f), new Vector3(60f, 0f, 40f));
        session.AddWall(new Vector3(60f, 0f, 40f), new Vector3(0f, 0f, 40f));
        session.AddWall(new Vector3(0f, 0f, 40f), new Vector3(0f, 0f, 0f));
        session.AddWall(new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 30f));
        return session;
    }

    // A 200 x 150 picture of a room with 10 px walls whose outer edges are at (20, 20) and (180, 130).
    private static byte[] Room()
    {
        byte[] image = Enumerable.Repeat((byte)255, 200 * 150).ToArray();
        foreach ((int x0, int y0, int x1, int y1) in new[] { (20, 20, 180, 30), (20, 120, 180, 130), (20, 20, 30, 130), (170, 20, 180, 130) })
        {
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    image[y * 200 + x] = 0;
                }
            }
        }

        return image;
    }

    private static EditSession NewSession()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        return session;
    }
}
