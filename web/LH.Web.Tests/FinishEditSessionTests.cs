using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using LH.Web.Plan;
using NUnit.Framework;

// The room finishes the 3D view draws come from the export of the document as it is now: a ceiling at the top of
// each room's walls, baseboards in living rooms, a threshold for the entrance and door sills for bathrooms, and the
// bathroom and balcony wall finishes in their wall material.
public class FinishEditSessionTests
{
    [Test]
    public void Finishes_GiveEveryRoomItsCeilingAndTheBaseboardsThresholdsAndWallFinishesItsTypeGets()
    {
        var session = new EditSession(SceneExporter.Catalog);
        Assert.That(session.Open(ReadFixture("real-0805.lhscene")), Is.Empty);

        List<PlanFinish>? finishes = session.Finishes(out string error);

        Assert.That(finishes, Is.Not.Null, error);
        int roomCount = session.BuildPlan().Rooms.Count;
        Assert.That(finishes!.Count(finish => finish.Kind == EditSession.CeilingFinish), Is.EqualTo(roomCount));
        Assert.That(finishes.Count(finish => finish.Kind == EditSession.BaseboardFinish), Is.GreaterThan(0));
        Assert.That(finishes.Count(finish => finish.Kind == EditSession.ThresholdFinish), Is.GreaterThan(0));
        Assert.That(
            finishes.Where(finish => finish.Kind == EditSession.WallFinish).Select(finish => finish.TextureCode).Distinct(),
            Is.EquivalentTo(new[] { "W007", "W003" }));
        foreach (PlanFinish finish in finishes)
        {
            Assert.That(finish.Positions.Count % 3, Is.Zero);
            Assert.That(finish.Uvs.Count, Is.EqualTo(finish.Positions.Count / 3 * 2));
            Assert.That(finish.Triangles.Count % 3, Is.Zero);
            Assert.That(finish.Triangles.All(index => index >= 0 && index < finish.Positions.Count / 3), Is.True);
        }

        // Ceilings sit at a wall top, baseboards stand on the floor the editor shows (0.1).
        float highestWallTop = session.BuildPlan().Walls.Max(wall => wall.BottomY + wall.Height);
        foreach (PlanFinish ceiling in finishes.Where(finish => finish.Kind == EditSession.CeilingFinish))
        {
            Assert.That(Heights(ceiling).Max(), Is.LessThanOrEqualTo(highestWallTop + 1e-3f));
            Assert.That(Heights(ceiling).Min(), Is.GreaterThan(10f));
        }

        Assert.That(finishes.Where(finish => finish.Kind == EditSession.BaseboardFinish).SelectMany(Heights).Min(), Is.EqualTo(0.1f).Within(1e-4f));
    }

    [Test]
    public void Finishes_OfANewDocumentAreEmpty()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();

        Assert.That(session.Finishes(out string error), Is.Empty, error);
    }

    private static IEnumerable<float> Heights(PlanFinish finish)
    {
        for (int i = 1; i < finish.Positions.Count; i += 3)
        {
            yield return finish.Positions[i];
        }
    }

    private static string ReadFixture(string fileName, [CallerFilePath] string sourcePath = "")
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath)!, "..", ".."));
        return File.ReadAllText(Path.Combine(root, "Assets", "Tests", "Editor", "Fixtures", "Golden", fileName));
    }
}
