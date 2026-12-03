using System.Collections.Generic;
using System.Linq;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Walls recognised from a calibrated drawing picture: recognition only previews them in the picture's pixels, and
// applying lays them where the overlay shows the picture, replacing the walls and rooms while furniture stays.
public class RasterWallImportEditSessionTests
{
    private const int Width = 200;
    private const int Height = 150;
    private const float Tolerance = 0.01f;

    [Test]
    public void Recognize_PreviewsTheWallsInPicturePixelsWithoutTouchingTheDocument()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(500f, 0f, 500f), new Vector3(600f, 0f, 500f));

        RasterRecognizeOutcome outcome = session.RasterRecognize(Room(1), Width, Height, Request());

        Assert.That(outcome.Ok, Is.True, outcome.Error);
        Assert.That(outcome.Walls.Count, Is.EqualTo(4));
        PlanRasterWall top = outcome.Walls.Single(wall => Mathf.Abs(wall.Ay - 25f) < Tolerance && Mathf.Abs(wall.By - 25f) < Tolerance);
        Assert.That(Mathf.Min(top.Ax, top.Bx), Is.EqualTo(25f).Within(Tolerance));
        Assert.That(Mathf.Max(top.Ax, top.Bx), Is.EqualTo(175f).Within(Tolerance));
        Assert.That(top.ThicknessMm, Is.EqualTo(100f).Within(Tolerance), "10 px at 10 mm per pixel");
        Assert.That(session.Document.walls.Count, Is.EqualTo(1));
        Assert.That(session.HasRasterWalls, Is.True);
    }

    [Test]
    public void Apply_LaysTheWallsOnThePictureReplacingWallsAndRoomsAndKeepingFurniture()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(500f, 0f, 500f), new Vector3(600f, 0f, 500f));
        session.AddRoom(new List<Vector3> { new Vector3(500f, 0f, 500f), new Vector3(550f, 0f, 500f), new Vector3(550f, 0f, 550f) });
        session.Document.furniture.Add(new LhWorkFurnitureDto { name = "kept" });
        session.RasterRecognize(Room(1), Width, Height, Request());

        RasterApplyOutcome outcome = session.RasterApply();

        Assert.That(outcome.Ok, Is.True, outcome.Error);
        Assert.That(outcome.WallCount, Is.EqualTo(4));
        Assert.That(session.Document.walls.Count, Is.EqualTo(4));
        Assert.That(session.Document.rooms, Is.Empty);
        Assert.That(session.Document.furniture.Single().name, Is.EqualTo("kept"));
        Assert.That(session.HasRasterWalls, Is.False);

        // The picture centre (100, 75) is the world origin, 0.1 units a pixel, and picture down is world -Z.
        AssertHasWall(session, new Vector2(-7.5f, 5f), new Vector2(7.5f, 5f));
        AssertHasWall(session, new Vector2(-7.5f, -5f), new Vector2(7.5f, -5f));
        AssertHasWall(session, new Vector2(-7.5f, 5f), new Vector2(-7.5f, -5f));
        AssertHasWall(session, new Vector2(7.5f, 5f), new Vector2(7.5f, -5f));
        Assert.That(session.Document.walls.All(wall => Mathf.Abs(wall.thickness - 1f) < Tolerance), Is.True, "100 mm walls");
        Assert.That(session.Document.walls.All(wall => Mathf.Abs(wall.height - EditSession.WallHeight) < Tolerance), Is.True);

        var vertexIds = new HashSet<int>();
        foreach (LhWorkWallDto wall in session.Document.walls)
        {
            vertexIds.Add(wall.startVertexId);
            vertexIds.Add(wall.endVertexId);
        }

        Assert.That(vertexIds.Count, Is.EqualTo(4), "the corners are shared");
    }

    [Test]
    public void Apply_GivesTheSameWallsFromAScaledDownPicture()
    {
        EditSession session = NewSession();

        RasterRecognizeOutcome outcome = session.RasterRecognize(Room(2), Width / 2, Height / 2, Request());
        session.RasterApply();

        Assert.That(outcome.Ok, Is.True, outcome.Error);
        Assert.That(outcome.Walls.Count, Is.EqualTo(4));
        AssertHasWall(session, new Vector2(-7.5f, 5f), new Vector2(7.5f, 5f));
        AssertHasWall(session, new Vector2(7.5f, 5f), new Vector2(7.5f, -5f));
        Assert.That(session.Document.walls.All(wall => Mathf.Abs(wall.thickness - 1f) < Tolerance), Is.True);
    }

    [Test]
    public void Apply_FollowsTheOverlayRotation()
    {
        EditSession session = NewSession();
        PlanRasterRequest request = Request();
        request.RotationDeg = 90.0;

        session.RasterRecognize(Room(1), Width, Height, request);
        session.RasterApply();

        // Turned a quarter counter-clockwise, the top wall (local Z 5) runs along world X -5.
        AssertHasWall(session, new Vector2(-5f, -7.5f), new Vector2(-5f, 7.5f));
    }

    [Test]
    public void Apply_SurvivesSavingAndOpening()
    {
        EditSession session = NewSession();
        session.RasterRecognize(Room(1), Width, Height, Request());
        session.RasterApply();

        string? saved = session.Save(out string error);
        EditSession reopened = NewSession();
        reopened.Open(saved!);

        Assert.That(error, Is.Empty);
        Assert.That(reopened.Document.walls.Count, Is.EqualTo(4));
        Assert.That(reopened.Document.walls.All(wall => Mathf.Abs(wall.thickness - 1f) < Tolerance), Is.True);
    }

    [Test]
    public void Recognize_RefusesAnUncalibratedPictureOrBadSettings()
    {
        EditSession session = NewSession();
        PlanRasterRequest uncalibrated = Request();
        uncalibrated.RealDistanceMm = 0.0;
        PlanRasterRequest inverted = Request();
        inverted.MaxThicknessMm = 10f;

        Assert.That(session.RasterRecognize(Room(1), Width, Height, uncalibrated).Ok, Is.False);
        Assert.That(session.RasterRecognize(Room(1), Width, Height, inverted).Ok, Is.False);
        Assert.That(session.RasterRecognize(new byte[10], Width, Height, Request()).Ok, Is.False);
        Assert.That(session.HasRasterWalls, Is.False);
    }

    [Test]
    public void Apply_RefusesWithoutAResultOrWithNoWalls()
    {
        EditSession session = NewSession();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f));

        Assert.That(session.RasterApply().Ok, Is.False);
        session.RasterRecognize(Blank(1), Width, Height, Request());
        Assert.That(session.RasterApply().Ok, Is.False);
        Assert.That(session.Document.walls.Count, Is.EqualTo(1));
    }

    [Test]
    public void Apply_PutsADoorInTheInsideGapAndAWindowInTheOutsideGap()
    {
        EditSession session = NewSession();
        PlanRasterRequest request = Request();
        request.PixelWidth = 400;
        request.PixelHeight = 300;

        RasterRecognizeOutcome recognized = session.RasterRecognize(TwoRooms(withOpenings: true), 400, 300, request);
        RasterApplyOutcome outcome = session.RasterApply(createRooms: true);

        Assert.That(recognized.Ok, Is.True, recognized.Error);
        Assert.That(recognized.Openings.Select(opening => opening.Kind), Is.EquivalentTo(new[] { "Door", "Window" }));
        Assert.That(outcome.DoorCount, Is.EqualTo(1));
        Assert.That(outcome.WindowCount, Is.EqualTo(1));
        Assert.That(outcome.RoomCount, Is.EqualTo(2));

        // The picture centre (200, 150) is the world origin at 0.1 units a pixel; the partition is x = 0 and the door
        // gap runs from picture y 100 to 180.
        LhWorkOpeningDto door = OpeningOn(session, wall => Mathf.Abs(wall.start.x) < Tolerance && Mathf.Abs(wall.end.x) < Tolerance);
        Assert.That(door.type, Is.EqualTo("Door"));
        Assert.That(door.doorTypeKey, Is.EqualTo("F001"));
        Assert.That(door.width, Is.EqualTo(8f).Within(Tolerance));
        AssertOpeningCentre(session, door, new Vector2(0f, 1f));

        // The top wall (picture y 25) has the 1 m window from x 60 to 160.
        LhWorkOpeningDto window = OpeningOn(session, wall => Mathf.Abs(wall.start.z - 12.5f) < Tolerance && Mathf.Abs(wall.end.z - 12.5f) < Tolerance);
        Assert.That(window.type, Is.EqualTo("Window"));
        Assert.That(window.windowTypeKey, Is.EqualTo("W001"));
        Assert.That(window.width, Is.EqualTo(10f).Within(Tolerance));
        AssertOpeningCentre(session, window, new Vector2(-9f, 12.5f));
    }

    [Test]
    public void Apply_PutsDoorsInTheGapsAtWallEndsAndAnEntranceDoorWhereTheLeafSwingsOut()
    {
        EditSession session = NewSession();
        PlanRasterRequest request = Request();
        request.PixelWidth = 400;
        request.PixelHeight = 300;

        RasterRecognizeOutcome recognized = session.RasterRecognize(EndGapRooms(), 400, 300, request);
        RasterApplyOutcome outcome = session.RasterApply(createRooms: true);

        Assert.That(recognized.Ok, Is.True, recognized.Error);
        Assert.That(recognized.Openings.Select(opening => opening.Kind), Is.EquivalentTo(new[] { "Door", "EntranceDoor" }));
        Assert.That(outcome.DoorCount, Is.EqualTo(2));
        Assert.That(outcome.RoomCount, Is.EqualTo(2), "the carried walls close both rooms");

        // The partition (x = 0) now reaches the bottom wall's centre line (picture y 275, world z -12.5).
        AssertHasWall(session, new Vector2(0f, 2.5f), new Vector2(0f, -12.5f));
        LhWorkOpeningDto door = OpeningOn(session, wall => Mathf.Abs(wall.start.x) < Tolerance && Mathf.Abs(wall.end.x) < Tolerance);
        Assert.That(door.doorTypeKey, Is.EqualTo("F001"));
        Assert.That(door.width, Is.EqualTo(7f).Within(Tolerance));

        // The top wall (picture y 125, world z 2.5) now reaches the right wall, with the entrance door in the gap.
        AssertHasWall(session, new Vector2(-17.5f, 2.5f), new Vector2(17.5f, 2.5f));
        LhWorkOpeningDto entrance = OpeningOn(session, wall => Mathf.Abs(wall.start.z - 2.5f) < Tolerance && Mathf.Abs(wall.end.z - 2.5f) < Tolerance);
        Assert.That(entrance.type, Is.EqualTo("Door"));
        Assert.That(entrance.doorTypeKey, Is.EqualTo("E003"));
        Assert.That(entrance.width, Is.EqualTo(9f).Within(Tolerance));
    }

    [Test]
    public void Apply_PlacesNoOpeningsWhenTurnedOff()
    {
        EditSession session = NewSession();
        PlanRasterRequest request = Request();
        request.PixelWidth = 400;
        request.PixelHeight = 300;
        request.PlaceOpenings = false;

        RasterRecognizeOutcome recognized = session.RasterRecognize(TwoRooms(withOpenings: true), 400, 300, request);
        RasterApplyOutcome outcome = session.RasterApply();

        Assert.That(recognized.Openings, Is.Empty);
        Assert.That(outcome.DoorCount + outcome.WindowCount, Is.EqualTo(0));
        Assert.That(session.Document.walls.All(wall => wall.openings.Count == 0), Is.True);
    }

    [Test]
    public void Apply_OpeningsSurviveSavingAndOpening()
    {
        EditSession session = NewSession();
        PlanRasterRequest request = Request();
        request.PixelWidth = 400;
        request.PixelHeight = 300;
        session.RasterRecognize(TwoRooms(withOpenings: true), 400, 300, request);
        session.RasterApply();

        string? saved = session.Save(out string error);
        EditSession reopened = NewSession();
        reopened.Open(saved!);

        Assert.That(error, Is.Empty);
        Assert.That(reopened.Document.walls.Sum(wall => wall.openings.Count), Is.EqualTo(2));
    }

    [Test]
    public void Defaults_CarryOnlyTheSettingsSoTheyCannotOverwriteTheCalibration()
    {
        string json = EditApi.RasterDefaults();

        Assert.That(json, Does.Contain("\"darkThreshold\":50"));
        Assert.That(json, Does.Not.Contain("pixelWidth"));
        Assert.That(json, Does.Not.Contain("realDistanceMm"));
    }

    // Two picked pixels 100 apart for 1000 mm: 10 mm (0.1 units) a pixel.
    private static PlanRasterRequest Request()
    {
        return new PlanRasterRequest
        {
            PixelWidth = Width,
            PixelHeight = Height,
            Ax = 0.0,
            Ay = 0.0,
            Bx = 100.0,
            By = 0.0,
            RealDistanceMm = 1000.0,
        };
    }

    // A room with 10 px walls whose outer edges are at (20, 20) and (180, 130), drawn 1/shrink the size.
    private static byte[] Room(int shrink)
    {
        byte[] image = Blank(shrink);
        Fill(image, shrink, 20, 20, 180, 30);
        Fill(image, shrink, 20, 120, 180, 130);
        Fill(image, shrink, 20, 20, 30, 130);
        Fill(image, shrink, 170, 20, 180, 130);
        return image;
    }

    // A 400 x 300 picture of two rooms: 10 px walls with outer edges at (20, 20) and (380, 260), split by a partition
    // at x 195-205. withOpenings leaves a door gap in the partition (y 100-180) and a window gap with two grey frame
    // lines in the top wall (x 60-160).
    private static byte[] TwoRooms(bool withOpenings)
    {
        const int width = 400;
        var image = Enumerable.Repeat((byte)255, width * 300).ToArray();
        void Paint(int x0, int y0, int x1, int y1, byte value)
        {
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    image[y * width + x] = value;
                }
            }
        }

        Paint(20, 20, 380, 30, 0);
        Paint(20, 250, 380, 260, 0);
        Paint(20, 20, 30, 260, 0);
        Paint(370, 20, 380, 260, 0);
        Paint(195, 30, 205, 250, 0);
        if (withOpenings)
        {
            Paint(195, 100, 205, 180, 255);
            Paint(60, 20, 160, 30, 255);
            Paint(60, 22, 160, 23, 120);
            Paint(60, 27, 160, 28, 120);
        }

        return image;
    }

    // A 400 x 300 picture of two rooms with 10 px walls, outer edges at (20, 120) and (380, 280). The top wall stops
    // at x 280, leaving a 900 mm gap to the right wall with a door leaf drawn outside it; the partition at x 195-205
    // hangs from the top wall and stops at y 200, 700 mm short of the bottom wall.
    private static byte[] EndGapRooms()
    {
        const int width = 400;
        var image = Enumerable.Repeat((byte)255, width * 300).ToArray();
        void Paint(int x0, int y0, int x1, int y1, byte value)
        {
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    image[y * width + x] = value;
                }
            }
        }

        Paint(20, 120, 280, 130, 0);
        Paint(20, 270, 380, 280, 0);
        Paint(20, 120, 30, 280, 0);
        Paint(370, 120, 380, 280, 0);
        Paint(195, 130, 205, 200, 0);
        for (int step = 0; step < 70; step++)
        {
            Paint(370 - step, 119 - step, 372 - step, 120 - step, 150);
        }

        return image;
    }

    private static LhWorkOpeningDto OpeningOn(EditSession session, System.Func<LhWorkWallDto, bool> wall)
    {
        return session.Document.walls.Where(wall).SelectMany(found => found.openings).Single();
    }

    private static void AssertOpeningCentre(EditSession session, LhWorkOpeningDto opening, Vector2 expected)
    {
        LhWorkWallDto wall = session.Document.walls.Single(candidate => candidate.openings.Contains(opening));
        Vector3 start = wall.start.ToVector3();
        Vector3 direction = (wall.end.ToVector3() - start).normalized;
        Vector3 centre = start + direction * opening.centerDistance;
        Assert.That(centre.x, Is.EqualTo(expected.x).Within(Tolerance));
        Assert.That(centre.z, Is.EqualTo(expected.y).Within(Tolerance));
    }

    private static byte[] Blank(int shrink)
    {
        return Enumerable.Repeat((byte)255, Width / shrink * (Height / shrink)).ToArray();
    }

    private static void Fill(byte[] image, int shrink, int x0, int y0, int x1, int y1)
    {
        int width = Width / shrink;
        for (int y = y0 / shrink; y < y1 / shrink; y++)
        {
            for (int x = x0 / shrink; x < x1 / shrink; x++)
            {
                image[y * width + x] = 0;
            }
        }
    }

    private static void AssertHasWall(EditSession session, Vector2 a, Vector2 b)
    {
        foreach (LhWorkWallDto wall in session.Document.walls)
        {
            var start = new Vector2(wall.start.x, wall.start.z);
            var end = new Vector2(wall.end.x, wall.end.z);
            if ((Near(start, a) && Near(end, b)) || (Near(start, b) && Near(end, a)))
            {
                return;
            }
        }

        Assert.Fail("No wall " + a + " - " + b + " in " + string.Join("; ", session.Document.walls.Select(wall => $"({wall.start.x},{wall.start.z})-({wall.end.x},{wall.end.z})")));
    }

    private static bool Near(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.x - b.x) <= Tolerance && Mathf.Abs(a.y - b.y) <= Tolerance;
    }

    private static EditSession NewSession()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        return session;
    }
}
