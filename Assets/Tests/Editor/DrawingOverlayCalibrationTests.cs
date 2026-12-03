using NUnit.Framework;
using UnityEngine;

// The drawing overlay calibration the editor's calibration panel and the web page share: two picked pixels and the
// real distance between them give the scale, a rotation guide and the fine slider give the turn, and the image
// centre lands on the world origin unless an origin pixel is picked.
public class DrawingOverlayCalibrationTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void TrySolve_ScaleComesFromTwoPointsAndTheRealDistance()
    {
        DrawingOverlayDocument document = Document(1000, 500, new Vector2(100f, 250f), new Vector2(600f, 250f), 3000f);

        Assert.That(DrawingOverlayCalibrationService.TrySolve(document, out DrawingOverlayTransform solved), Is.True);
        Assert.That(solved.mmPerPixel, Is.EqualTo(6f).Within(Tolerance), "3000 mm over 500 px");
        Assert.That(solved.unitPerPixel, Is.EqualTo(0.06f).Within(Tolerance), "100 mm per unit");
        Assert.That(solved.totalRotationDeg, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(solved.worldOffsetXZ.x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(solved.worldOffsetXZ.y, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void TrySolve_RefusesMissingOrCloseAnchorsAndNoDistance()
    {
        DrawingOverlayDocument tooClose = Document(100, 100, new Vector2(10f, 10f), new Vector2(10.5f, 10f), 1000f);
        DrawingOverlayDocument noDistance = Document(100, 100, new Vector2(10f, 10f), new Vector2(60f, 10f), 0f);
        DrawingOverlayDocument noAnchor = Document(100, 100, new Vector2(10f, 10f), new Vector2(60f, 10f), 1000f);
        noAnchor.calibration.hasAnchorB = false;

        Assert.That(DrawingOverlayCalibrationService.TrySolve(tooClose, out _), Is.False);
        Assert.That(DrawingOverlayCalibrationService.TrySolve(noDistance, out _), Is.False);
        Assert.That(DrawingOverlayCalibrationService.TrySolve(noAnchor, out _), Is.False);
        Assert.That(DrawingOverlayCalibrationService.TrySolve(null, out _), Is.False);
    }

    [Test]
    public void TrySolve_RotationIsTheGuideTurnPlusTheFineOffset()
    {
        DrawingOverlayDocument document = Document(200, 200, new Vector2(0f, 0f), new Vector2(100f, 0f), 1000f);
        document.calibration.hasRotationGuide = true;
        document.calibration.hasRotationPointA = true;
        document.calibration.hasRotationPointB = true;
        document.calibration.rotationPixelA = new Vector2(0f, 100f);
        document.calibration.rotationPixelB = new Vector2(100f, 90f);
        document.calibration.manualRotationOffsetDeg = 2f;

        DrawingOverlayCalibrationService.TrySolve(document, out DrawingOverlayTransform solved);

        float guide = Mathf.Atan2(10f, 100f) * Mathf.Rad2Deg;
        Assert.That(solved.totalRotationDeg, Is.EqualTo(-guide + 2f).Within(Tolerance), "the guide, drawn rising, is turned back to level");
    }

    [Test]
    public void PixelAndWorld_AreInversesWithRotationAndFlips()
    {
        DrawingOverlayDocument document = Document(400, 300, new Vector2(50f, 40f), new Vector2(350f, 40f), 6000f);
        document.calibration.manualRotationOffsetDeg = 3.5f;
        document.calibration.flipX = true;
        Assert.That(DrawingOverlayCalibrationService.TrySolve(document, out DrawingOverlayTransform solved), Is.True);
        document.solved = solved;

        Vector2 centre = DrawingOverlayCalibrationService.PixelToWorldXZ(new Vector2(200f, 150f), document);
        Vector2 pixel = new Vector2(37f, 251f);
        Vector2 back = DrawingOverlayCalibrationService.WorldXZToPixel(DrawingOverlayCalibrationService.PixelToWorldXZ(pixel, document), document);

        Assert.That(centre.magnitude, Is.LessThan(Tolerance), "the image centre is the world origin");
        Assert.That(back.x, Is.EqualTo(pixel.x).Within(1e-3f));
        Assert.That(back.y, Is.EqualTo(pixel.y).Within(1e-3f));
    }

    [Test]
    public void PixelToWorld_ImageTopIsWorldPlusZAndRightIsPlusX()
    {
        DrawingOverlayDocument document = Document(200, 100, new Vector2(0f, 50f), new Vector2(200f, 50f), 20000f);
        DrawingOverlayCalibrationService.TrySolve(document, out DrawingOverlayTransform solved);
        document.solved = solved;

        Vector2 topRight = DrawingOverlayCalibrationService.PixelToWorldXZ(new Vector2(200f, 0f), document);

        Assert.That(topRight.x, Is.EqualTo(100f).Within(Tolerance), "20000 mm over 200 px is 1 unit per px");
        Assert.That(topRight.y, Is.EqualTo(50f).Within(Tolerance));
    }

    [Test]
    public void DeltaAngle_MatchesUnity()
    {
        Assert.That(Mathf.DeltaAngle(350f, 10f), Is.EqualTo(20f).Within(Tolerance));
        Assert.That(Mathf.DeltaAngle(10f, 350f), Is.EqualTo(-20f).Within(Tolerance));
        Assert.That(Mathf.DeltaAngle(0f, 180f), Is.EqualTo(180f).Within(Tolerance));
        Assert.That(Mathf.Repeat(-30f, 360f), Is.EqualTo(330f).Within(Tolerance));
    }

    private static DrawingOverlayDocument Document(int width, int height, Vector2 a, Vector2 b, float distanceMm)
    {
        var document = new DrawingOverlayDocument();
        document.source.pixelWidth = width;
        document.source.pixelHeight = height;
        document.calibration.anchorPixelA = a;
        document.calibration.anchorPixelB = b;
        document.calibration.hasAnchorA = true;
        document.calibration.hasAnchorB = true;
        document.calibration.realDistanceMm = distanceMm;
        return document;
    }
}
