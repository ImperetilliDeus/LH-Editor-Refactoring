using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Wall recognition from a raster floor plan, on synthetic images: dark filled bands become centre-line walls with
// their thickness, thin marks and light shapes are ignored, corners meet at the centre-line crossing and T stems stop
// on their host's centre line. Bridged gaps come back as openings.
public class RasterWallRecognizerTests
{
    private const int Width = 240;
    private const int Height = 190;
    private const float Tolerance = 0.01f;

    [Test]
    public void Recognize_ARoomGivesFourWallsMeetingAtTheCentreLineCorners()
    {
        byte[] image = Room();

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Segments.Count, Is.EqualTo(4));
        AssertHasWall(result, new Vector2(25f, 25f), new Vector2(215f, 25f), 10f);
        AssertHasWall(result, new Vector2(25f, 165f), new Vector2(215f, 165f), 10f);
        AssertHasWall(result, new Vector2(25f, 25f), new Vector2(25f, 165f), 10f);
        AssertHasWall(result, new Vector2(215f, 25f), new Vector2(215f, 165f), 10f);
        Assert.That(result.UnrecognizedShare, Is.LessThan(0.01f));
    }

    [Test]
    public void Recognize_APartitionStopsOnTheHostCentreLinesAndTheHostsStayWhole()
    {
        byte[] image = Room();
        Fill(image, 100, 30, 108, 160, 0);

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Segments.Count, Is.EqualTo(5));
        AssertHasWall(result, new Vector2(104f, 25f), new Vector2(104f, 165f), 8f);
        AssertHasWall(result, new Vector2(25f, 25f), new Vector2(215f, 25f), 10f);
        AssertHasWall(result, new Vector2(25f, 165f), new Vector2(215f, 165f), 10f);
    }

    [Test]
    public void Recognize_IgnoresThinMarksAndLightShapes()
    {
        byte[] image = Room();
        Fill(image, 40, 60, 200, 62, 0);
        Fill(image, 60, 40, 62, 140, 0);
        Fill(image, 120, 80, 180, 140, 150);

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Segments.Count, Is.EqualTo(4));
    }

    [Test]
    public void Recognize_AStepInThicknessStartsANewWall()
    {
        byte[] image = Blank();
        Fill(image, 20, 50, 120, 60, 0);
        Fill(image, 120, 47, 220, 63, 0);

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Segments.Count, Is.EqualTo(2));
        AssertHasWall(result, new Vector2(20f, 55f), new Vector2(120f, 55f), 10f);
        AssertHasWall(result, new Vector2(120f, 55f), new Vector2(220f, 55f), 16f);
    }

    [Test]
    public void Recognize_AStepWithOneFaceFlushSharesOneCentreLine()
    {
        byte[] image = Blank();
        Fill(image, 20, 50, 120, 60, 0);
        Fill(image, 120, 50, 220, 66, 0);

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Segments.Count, Is.EqualTo(2));
        AssertHasWall(result, new Vector2(20f, 56.5f), new Vector2(120f, 56.5f), 10f);
        AssertHasWall(result, new Vector2(120f, 56.5f), new Vector2(220f, 56.5f), 16f);
    }

    [Test]
    public void Recognize_BridgesAnOpeningOnlyWhenAskedAndNarrowEnough()
    {
        byte[] image = Room();
        Fill(image, 100, 20, 140, 30, 255);

        RasterWallRecognitionSettings bridged = Settings();
        RasterWallRecognitionSettings off = Settings();
        off.bridgeGaps = false;
        RasterWallRecognitionSettings narrow = Settings();
        narrow.maxGapPx = 30f;

        Assert.That(RasterWallRecognizer.Recognize(image, Width, Height, bridged).Segments.Count, Is.EqualTo(4));
        RasterWallRecognitionResult split = RasterWallRecognizer.Recognize(image, Width, Height, off);
        Assert.That(split.Segments.Count, Is.EqualTo(5));
        AssertHasWall(split, new Vector2(25f, 25f), new Vector2(100f, 25f), 10f);
        AssertHasWall(split, new Vector2(140f, 25f), new Vector2(215f, 25f), 10f);
        Assert.That(RasterWallRecognizer.Recognize(image, Width, Height, narrow).Segments.Count, Is.EqualTo(5));
    }

    [Test]
    public void Recognize_ReportsABridgedGapAsAnOpeningOnItsWall()
    {
        byte[] image = Room();
        Fill(image, 100, 20, 140, 30, 255);

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Openings.Count, Is.EqualTo(1));
        RasterWallOpening opening = result.Openings[0];
        RasterWallSegment wall = result.Segments[opening.WallIndex];
        Assert.That(wall.Start.y, Is.EqualTo(25f).Within(Tolerance), "on the top wall");
        Assert.That(Mathf.Min(opening.Start.x, opening.End.x), Is.EqualTo(100f).Within(Tolerance));
        Assert.That(Mathf.Max(opening.Start.x, opening.End.x), Is.EqualTo(140f).Within(Tolerance));
        Assert.That(opening.Start.y, Is.EqualTo(25f).Within(Tolerance));
        Assert.That(opening.WidthPx, Is.EqualTo(40f).Within(Tolerance));
        Assert.That(opening.FrameContrast, Is.LessThan(RasterWallRecognizer.WindowFrameContrast), "plain floor");
    }

    [Test]
    public void Recognize_FrameLinesInTheGapRaiseItsContrast()
    {
        byte[] image = Room();
        Fill(image, 100, 20, 140, 30, 255);
        Fill(image, 100, 22, 140, 23, 120);
        Fill(image, 100, 27, 140, 28, 120);

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.Segments.Count, Is.EqualTo(4), "the light frame lines do not block the bridge");
        Assert.That(result.Openings.Count, Is.EqualTo(1));
        Assert.That(result.Openings[0].FrameContrast, Is.GreaterThanOrEqualTo(RasterWallRecognizer.WindowFrameContrast));
    }

    [Test]
    public void Recognize_ReportsNoOpeningsForTouchingPiecesNarrowGapsOrWithoutBridging()
    {
        byte[] image = Room();
        Fill(image, 100, 20, 140, 30, 255);
        RasterWallRecognitionSettings off = Settings();
        off.bridgeGaps = false;
        RasterWallRecognitionSettings wideOnly = Settings();
        wideOnly.minOpeningPx = 50f;

        Assert.That(RasterWallRecognizer.Recognize(Room(), Width, Height, Settings()).Openings, Is.Empty);
        Assert.That(RasterWallRecognizer.Recognize(image, Width, Height, off).Openings, Is.Empty);
        Assert.That(RasterWallRecognizer.Recognize(image, Width, Height, wideOnly).Openings, Is.Empty);
    }

    [Test]
    public void Recognize_CarriesAFreeEndAcrossADoorGapToTheWallAhead()
    {
        byte[] image = Room();
        Fill(image, 100, 30, 108, 120, 0);
        RasterWallRecognitionSettings settings = Settings();
        settings.maxEndGapPx = 60f;

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, settings);

        AssertHasWall(result, new Vector2(104f, 25f), new Vector2(104f, 165f), 8f);
        Assert.That(result.Openings.Count, Is.EqualTo(1));
        RasterWallOpening door = result.Openings[0];
        Assert.That(door.AtWallEnd, Is.True);
        Assert.That(door.Start.x, Is.EqualTo(104f).Within(Tolerance));
        Assert.That(door.Start.y, Is.EqualTo(120f).Within(Tolerance));
        Assert.That(door.End.y, Is.EqualTo(160f).Within(Tolerance), "up to the face of the wall ahead");
    }

    [Test]
    public void Recognize_LeavesAFreeEndWhenTurnedOffOrTheWallAheadIsTooFar()
    {
        byte[] image = Room();
        Fill(image, 100, 30, 108, 120, 0);
        RasterWallRecognitionSettings tooFar = Settings();
        tooFar.maxEndGapPx = 30f;

        foreach (RasterWallRecognitionSettings settings in new[] { Settings(), tooFar })
        {
            RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, settings);
            AssertHasWall(result, new Vector2(104f, 25f), new Vector2(104f, 120f), 8f);
            Assert.That(result.Openings, Is.Empty);
        }
    }

    [Test]
    public void Recognize_AWallAheadThatStopsShortMeetsTheCarriedEndAtACorner()
    {
        byte[] image = Blank();
        Fill(image, 50, 20, 60, 80, 0);
        Fill(image, 58, 120, 200, 130, 0);
        RasterWallRecognitionSettings settings = Settings();
        settings.maxEndGapPx = 60f;

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, settings);

        AssertHasWall(result, new Vector2(55f, 20f), new Vector2(55f, 125f), 10f);
        AssertHasWall(result, new Vector2(55f, 125f), new Vector2(200f, 125f), 10f);
    }

    [Test]
    public void ClassifyOpening_OutsideIsAWindowInsideADoorOrABalconyWindowOrNothing()
    {
        float framed = RasterWallRecognizer.WindowFrameContrast;
        float wide = RasterWallRecognizer.MaxDoorWidthMm + 1f;

        Assert.That(RasterWallRecognizer.ClassifyOpening(true, false, 0f, 900f, 0f), Is.EqualTo(RasterOpeningKind.Window));
        Assert.That(RasterWallRecognizer.ClassifyOpening(true, false, 0f, 3000f, 0f), Is.EqualTo(RasterOpeningKind.Window));
        Assert.That(RasterWallRecognizer.ClassifyOpening(false, false, 0f, 900f, framed), Is.EqualTo(RasterOpeningKind.Door));
        Assert.That(RasterWallRecognizer.ClassifyOpening(false, true, 0f, RasterWallRecognizer.MaxDoorWidthMm, 0f), Is.EqualTo(RasterOpeningKind.Door));
        Assert.That(RasterWallRecognizer.ClassifyOpening(false, false, 0f, wide, framed), Is.EqualTo(RasterOpeningKind.BalconyWindow));
        Assert.That(RasterWallRecognizer.ClassifyOpening(false, false, 0f, wide, framed - 1f), Is.EqualTo(RasterOpeningKind.None));
    }

    [Test]
    public void ClassifyOpening_AnOutsideWallEndGapWithALeafOutsideIsTheEntranceDoor()
    {
        float leaf = RasterWallRecognizer.EntranceLeafInk;

        Assert.That(RasterWallRecognizer.ClassifyOpening(true, true, leaf, 900f, 0f), Is.EqualTo(RasterOpeningKind.EntranceDoor));
        Assert.That(RasterWallRecognizer.ClassifyOpening(true, true, leaf * 0.5f, 900f, 0f), Is.EqualTo(RasterOpeningKind.Window), "blank outside");
        Assert.That(RasterWallRecognizer.ClassifyOpening(true, false, leaf, 900f, 0f), Is.EqualTo(RasterOpeningKind.Window), "bridged");
        Assert.That(RasterWallRecognizer.ClassifyOpening(true, true, leaf, RasterWallRecognizer.MaxDoorWidthMm + 1f, 0f), Is.EqualTo(RasterOpeningKind.Window), "too wide");
    }

    [Test]
    public void Recognize_ASlantedWallIsReportedAsUnrecognized()
    {
        byte[] image = Blank();
        for (int i = 0; i < 120; i++)
        {
            Fill(image, 40 + i, 30 + i, 50 + i, 40 + i, 0);
        }

        RasterWallRecognitionResult result = RasterWallRecognizer.Recognize(image, Width, Height, Settings());

        Assert.That(result.DarkPixels, Is.GreaterThan(0));
        Assert.That(result.UnrecognizedShare, Is.GreaterThan(0.5f));
    }

    [Test]
    public void Recognize_RefusesMissingOrShortInput()
    {
        Assert.That(RasterWallRecognizer.Recognize(null, Width, Height, Settings()).Segments, Is.Empty);
        Assert.That(RasterWallRecognizer.Recognize(new byte[10], Width, Height, Settings()).Segments, Is.Empty);
        Assert.That(RasterWallRecognizer.Recognize(Room(), 0, Height, Settings()).Segments, Is.Empty);
        Assert.That(RasterWallRecognizer.Recognize(Room(), Width, Height, null).Segments, Is.Empty);
    }

    private static RasterWallRecognitionSettings Settings()
    {
        return new RasterWallRecognitionSettings
        {
            darkThreshold = 80,
            minThicknessPx = 4,
            maxThicknessPx = 30,
            minLengthPx = 10f,
            bridgeGaps = true,
            maxGapPx = 60f,
        };
    }

    // A room whose 10 px walls have their outer edges at (20, 20) and (220, 170).
    private static byte[] Room()
    {
        byte[] image = Blank();
        Fill(image, 20, 20, 220, 30, 0);
        Fill(image, 20, 160, 220, 170, 0);
        Fill(image, 20, 20, 30, 170, 0);
        Fill(image, 210, 20, 220, 170, 0);
        return image;
    }

    private static byte[] Blank()
    {
        var image = new byte[Width * Height];
        for (int i = 0; i < image.Length; i++)
        {
            image[i] = 255;
        }

        return image;
    }

    // Fills [x0, x1) x [y0, y1).
    private static void Fill(byte[] image, int x0, int y0, int x1, int y1, byte value)
    {
        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                image[y * Width + x] = value;
            }
        }
    }

    private static void AssertHasWall(RasterWallRecognitionResult result, Vector2 a, Vector2 b, float thickness)
    {
        foreach (RasterWallSegment segment in result.Segments)
        {
            bool forward = Near(segment.Start, a) && Near(segment.End, b);
            bool backward = Near(segment.Start, b) && Near(segment.End, a);
            if ((forward || backward) && Mathf.Abs(segment.ThicknessPx - thickness) <= Tolerance)
            {
                return;
            }
        }

        Assert.Fail("No wall " + a + " - " + b + " thick " + thickness + " in " + Describe(result.Segments));
    }

    private static bool Near(Vector2 a, Vector2 b)
    {
        return Mathf.Abs(a.x - b.x) <= Tolerance && Mathf.Abs(a.y - b.y) <= Tolerance;
    }

    private static string Describe(List<RasterWallSegment> segments)
    {
        var parts = new List<string>();
        foreach (RasterWallSegment segment in segments)
        {
            parts.Add(segment.Start + "-" + segment.End + " t" + segment.ThicknessPx);
        }

        return string.Join("; ", parts);
    }
}
