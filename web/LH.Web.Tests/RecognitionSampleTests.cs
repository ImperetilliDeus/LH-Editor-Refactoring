using System.Collections.Generic;
using System.Linq;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Evaluation samples: after the recognised plan is corrected, the picture, calibration, settings, what recognition
// made and the corrected answer go out together; the bench recognises the picture again and scores it.
public class RecognitionSampleTests
{
    private const int Width = 400;
    private const int Height = 300;

    [Test]
    public void Export_RefusesWithoutAnAppliedRecognition()
    {
        EditSession session = NewSession();

        Assert.That(session.ExportRecognitionSample("plan.png", string.Empty, out string error), Is.Null);
        Assert.That(error, Is.Not.Empty);
    }

    [Test]
    public void Export_CarriesTheInputWhatRecognitionMadeAndTheCorrectedAnswer()
    {
        EditSession session = Applied(out byte[] picture);
        session.Select(0);
        session.DeleteSelected();

        RecognitionSample? exported = session.ExportRecognitionSample("plan.png", "59A", out string error);
        RecognitionSample? sample = RecognitionSample.FromJson(exported!.ToJson());

        Assert.That(error, Is.Empty);
        Assert.That(sample, Is.Not.Null);
        Assert.That(sample!.Name, Is.EqualTo("plan.png"));
        Assert.That(sample.Note, Is.EqualTo("59A"));
        Assert.That(sample.Width, Is.EqualTo(Width));
        Assert.That(sample.Luminance(), Is.EqualTo(picture));
        Assert.That(sample.Request.RealDistanceMm, Is.EqualTo(1000.0));
        Assert.That(sample.CreateRooms, Is.True);
        Assert.That(RecognitionBench.Open(sample.Recognized, out _)!.walls.Count, Is.EqualTo(5));
        Assert.That(RecognitionBench.Open(sample.Answer, out _)!.walls.Count, Is.EqualTo(4));
    }

    [Test]
    public void Rerun_MakesTheExportedPlanAgainAndScoresItPerfect()
    {
        RecognitionSample sample = Applied(out _).ExportRecognitionSample("plan.png", string.Empty, out _)!;
        LhWorkStateDto exported = RecognitionBench.Open(sample.Recognized, out _)!;

        LhWorkStateDto? rerun = RecognitionBench.Rerun(sample, out string error);
        RecognitionScore score = RecognitionScoring.Score(rerun!, exported);

        Assert.That(error, Is.Empty);
        Assert.That(score.WallRecall, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(score.WallPrecision, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(score.MeanThicknessErrorMm, Is.EqualTo(0f).Within(1e-3f));
        Assert.That(score.AnswerOpenings, Is.EqualTo(2));
        Assert.That(score.MatchedOpenings, Is.EqualTo(2));
        Assert.That(score.AnswerRooms, Is.EqualTo(2));
        Assert.That(score.MatchedRooms, Is.EqualTo(2));
        Assert.That(score.MeanRoomOverlap, Is.EqualTo(1f).Within(1e-4f));
    }

    [Test]
    public void Score_CountsWhatRecognitionMissedMadeWrongOrGotTheWrongType()
    {
        RecognitionSample sample = Applied(out _).ExportRecognitionSample("plan.png", string.Empty, out _)!;
        LhWorkStateDto recognized = RecognitionBench.Open(sample.Recognized, out _)!;
        LhWorkStateDto answer = RecognitionBench.Open(sample.Recognized, out _)!;
        // The answer has one more 2 m wall, and its window is a door.
        answer.walls.Add(new LhWorkWallDto
        {
            start = LhWorkVector3Dto.FromVector3(new Vector3(-5f, 0f, -20f)),
            end = LhWorkVector3Dto.FromVector3(new Vector3(15f, 0f, -20f)),
            thickness = 1f,
            openings = new List<LhWorkOpeningDto>(),
        });
        answer.walls.SelectMany(wall => wall.openings).Single(opening => opening.type == "Window").type = "Door";

        RecognitionScore score = RecognitionScoring.Score(recognized, answer);

        Assert.That(score.WallRecall, Is.LessThan(1f));
        Assert.That(score.AnswerWallLength - score.FoundAnswerWallLength, Is.EqualTo(20f).Within(0.01f));
        Assert.That(score.WallPrecision, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(score.MatchedOpenings, Is.EqualTo(1));
        Assert.That(score.WrongTypeOpenings, Is.EqualTo(1));
        Assert.That(score.MissedOpenings, Is.EqualTo(0));
    }

    [Test]
    public void Overlap_IsIntersectionOverUnion()
    {
        List<Vector3> square = Square(0f, 0f, 10f);

        Assert.That(RecognitionScoring.Overlap(square, square), Is.EqualTo(1f).Within(1e-4f));
        Assert.That(RecognitionScoring.Overlap(square, Square(5f, 0f, 10f)), Is.EqualTo(1f / 3f).Within(0.01f));
        Assert.That(RecognitionScoring.Overlap(square, Square(20f, 0f, 10f)), Is.EqualTo(0f));
    }

    [Test]
    public void NewOrOpen_ForgetTheAppliedRecognition()
    {
        EditSession session = Applied(out _);
        string saved = session.Save(out _)!;
        Assert.That(session.HasRecognitionSample, Is.True);

        session.New();
        Assert.That(session.HasRecognitionSample, Is.False);

        session = Applied(out _);
        session.Open(saved);
        Assert.That(session.HasRecognitionSample, Is.False);
    }

    // Two rooms, recognised with a door in the partition and a window in the top wall and applied with rooms.
    private static EditSession Applied(out byte[] picture)
    {
        picture = Enumerable.Repeat((byte)255, Width * Height).ToArray();
        byte[] image = picture;
        void Paint(int x0, int y0, int x1, int y1, byte value)
        {
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    image[y * Width + x] = value;
                }
            }
        }

        Paint(20, 20, 380, 30, 0);
        Paint(20, 250, 380, 260, 0);
        Paint(20, 20, 30, 260, 0);
        Paint(370, 20, 380, 260, 0);
        Paint(195, 30, 205, 250, 0);
        Paint(195, 100, 205, 180, 255);
        Paint(60, 20, 160, 30, 255);
        Paint(60, 22, 160, 23, 120);
        Paint(60, 27, 160, 28, 120);

        EditSession session = NewSession();
        var request = new PlanRasterRequest { PixelWidth = Width, PixelHeight = Height, Bx = 100.0, RealDistanceMm = 1000.0 };
        RasterRecognizeOutcome recognized = session.RasterRecognize((byte[])picture.Clone(), Width, Height, request);
        Assert.That(recognized.Ok, Is.True, recognized.Error);
        Assert.That(session.RasterApply(createRooms: true).Ok, Is.True);
        return session;
    }

    private static List<Vector3> Square(float x, float z, float size)
    {
        return new List<Vector3> { new Vector3(x, 0f, z), new Vector3(x + size, 0f, z), new Vector3(x + size, 0f, z + size), new Vector3(x, 0f, z + size) };
    }

    private static EditSession NewSession()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        return session;
    }
}
