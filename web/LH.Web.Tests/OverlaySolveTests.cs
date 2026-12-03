using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// The web page keeps the drawing overlay itself and asks the core to solve its calibration with the editor's
// DrawingOverlayCalibrationService; the overlay never enters the document.
public class OverlaySolveTests
{
    [Test]
    public void SolveOverlay_MatchesTheCoreCalibration()
    {
        using JsonDocument result = JsonDocument.Parse(EditApi.SolveOverlay(1000, 500, 100, 250, 600, 260, 3000, 2));

        var document = new DrawingOverlayDocument();
        document.source.pixelWidth = 1000;
        document.source.pixelHeight = 500;
        document.calibration.anchorPixelA = new Vector2(100f, 250f);
        document.calibration.anchorPixelB = new Vector2(600f, 260f);
        document.calibration.hasAnchorA = true;
        document.calibration.hasAnchorB = true;
        document.calibration.realDistanceMm = 3000f;
        document.calibration.manualRotationOffsetDeg = 2f;
        DrawingOverlayCalibrationService.TrySolve(document, out DrawingOverlayTransform solved);

        JsonElement overlay = result.RootElement.GetProperty("overlay");
        Assert.That(result.RootElement.GetProperty("ok").GetBoolean(), Is.True);
        Assert.That(overlay.GetProperty("unitPerPixel").GetSingle(), Is.EqualTo(solved.unitPerPixel).Within(1e-6f));
        Assert.That(overlay.GetProperty("totalRotationDeg").GetSingle(), Is.EqualTo(2f).Within(1e-5f));
        Assert.That(overlay.GetProperty("centerX").GetSingle(), Is.EqualTo(0f).Within(1e-4f), "the image centre is the origin");
        Assert.That(overlay.GetProperty("centerZ").GetSingle(), Is.EqualTo(0f).Within(1e-4f));
    }

    [Test]
    public void SolveOverlay_RefusesTouchingPointsNoDistanceAndEmptyImages()
    {
        Assert.That(Ok(EditApi.SolveOverlay(100, 100, 10, 10, 10.5, 10, 1000, 0)), Is.False);
        Assert.That(Ok(EditApi.SolveOverlay(100, 100, 10, 10, 60, 10, 0, 0)), Is.False);
        Assert.That(Ok(EditApi.SolveOverlay(0, 100, 10, 10, 60, 10, 1000, 0)), Is.False);
    }

    [Test]
    public void OverlayDefaults_ComeFromTheCatalog()
    {
        using JsonDocument result = JsonDocument.Parse(EditApi.OverlayDefaults());
        JsonElement defaults = result.RootElement.GetProperty("overlayDefaults");

        Assert.That(defaults.GetProperty("opacity").GetSingle(), Is.EqualTo(SceneExporter.Catalog.overlayDefaults.opacity));
        Assert.That(defaults.GetProperty("realDistanceMeters").GetSingle(), Is.EqualTo(3f));
        Assert.That(defaults.GetProperty("pdfLongestSidePixels").GetInt32(), Is.EqualTo(2048));
    }

    private static bool Ok(string json)
    {
        using JsonDocument result = JsonDocument.Parse(json);
        return result.RootElement.GetProperty("ok").GetBoolean();
    }
}
