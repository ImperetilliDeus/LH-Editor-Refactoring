using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using LH.Web.Plan;
using NUnit.Framework;

// Reads the editor's golden work states, so the web plan follows the same files the editor saves.
public class FloorPlanBuilderTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void SyntheticWorkState_ListsEveryWallRoomAndFurniture()
    {
        FloorPlan plan = LoadGolden("synthetic-current.lhscene");

        Assert.That(plan.Version, Is.EqualTo(1));
        Assert.That(plan.Walls, Has.Count.EqualTo(7));
        Assert.That(plan.Rooms, Has.Count.EqualTo(2));
        Assert.That(plan.Furniture, Has.Count.EqualTo(2));
        Assert.That(plan.Rooms.Select(room => room.Outline.Count), Is.All.EqualTo(4));
        Assert.That(plan.Warnings, Is.Empty);
    }

    [Test]
    public void WallWithOpenings_IsSplitAroundEachOpeningInOrder()
    {
        PlanWall wall = LoadGolden("synthetic-current.lhscene").Walls.Single(candidate => candidate.Id == "w-south-a");

        // Door at 6 (width 9), windows at 20 (12) and 33 (10) on a wall from x 0 to 40.
        Assert.That(wall.Openings.Select(opening => opening.Type), Is.EqualTo(new[] { "Door", "Window", "Window" }));
        Assert.That(wall.Segments, Has.Count.EqualTo(7));
        float[] expectedX = { 0f, 1.5f, 10.5f, 14f, 26f, 28f, 38f, 40f };
        for (int i = 0; i < wall.Segments.Count; i++)
        {
            Assert.That(wall.Segments[i].Start.X, Is.EqualTo(expectedX[i]).Within(Tolerance), $"segment {i} start");
            Assert.That(wall.Segments[i].End.X, Is.EqualTo(expectedX[i + 1]).Within(Tolerance), $"segment {i} end");
            Assert.That(wall.Segments[i].IsOpeningSpan, Is.EqualTo(i % 2 == 1), $"segment {i} kind");
            Assert.That(wall.Segments[i].OpeningIndex, Is.EqualTo(i % 2 == 1 ? i / 2 : -1), $"segment {i} opening");
        }

        Assert.That(wall.Openings[1].Center.X, Is.EqualTo(20f).Within(Tolerance));
        Assert.That(wall.Openings[1].Center.Y, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void PlanCoordinates_AreWorldXAndZ()
    {
        PlanWall wall = LoadGolden("synthetic-current.lhscene").Walls.Single(candidate => candidate.Id == "w-shared");

        // The wall runs from (40, 0, 0) to (40, 0, 30); its door is centred 15 along it.
        Assert.That(wall.Segments.First().Start.X, Is.EqualTo(40f).Within(Tolerance));
        Assert.That(wall.Segments.Last().End.Y, Is.EqualTo(30f).Within(Tolerance));
        Assert.That(wall.Openings[0].Center.Y, Is.EqualTo(15f).Within(Tolerance));
    }

    [Test]
    public void RealWorkState_GivesEveryOpeningWallTwoSegmentsPerOpeningPlusOne()
    {
        FloorPlan plan = LoadGolden("real-0805.lhscene");

        Assert.That(plan.Walls, Has.Count.EqualTo(42));
        Assert.That(plan.Rooms, Has.Count.EqualTo(12));
        Assert.That(plan.Furniture, Has.Count.EqualTo(7));
        foreach (PlanWall wall in plan.Walls)
        {
            int expected = wall.Openings.Count == 0 ? 1 : wall.Openings.Count * 2 + 1;
            Assert.That(wall.Segments, Has.Count.EqualTo(expected), wall.Id);
        }

        Assert.That(plan.Walls.Sum(wall => wall.Openings.Count), Is.EqualTo(16));
        Assert.That(plan.Bounds.IsEmpty, Is.False);
        Assert.That(plan.Bounds.MinX, Is.LessThan(plan.Bounds.MaxX));
    }

    [Test]
    public void Load_ReportsUnreadableAndUnsupportedFiles()
    {
        PlanLoadResult empty = FloorPlanBuilder.Load("  ");
        PlanLoadResult broken = FloorPlanBuilder.Load("{ not json");
        PlanLoadResult future = FloorPlanBuilder.Load("{\"version\":99,\"walls\":[],\"rooms\":[],\"furniture\":[]}");

        Assert.That(empty.Ok, Is.False);
        Assert.That(broken.Ok, Is.False);
        Assert.That(future.Ok, Is.False);
        Assert.That(future.Error, Does.Contain("99"));
        Assert.That(empty.Plan, Is.Null);
    }

    [Test]
    public void Load_AcceptsTheByteOrderMarkTheEditorWrites()
    {
        string text = File.ReadAllText(GoldenPath("synthetic-current.lhscene"));

        PlanLoadResult result = FloorPlanBuilder.Load("﻿" + text);

        Assert.That(result.Ok, Is.True, result.Error);
        Assert.That(result.Plan!.Walls, Has.Count.EqualTo(7));
    }

    [Test]
    public void Json_UsesCamelCaseNames()
    {
        string json = FloorPlanJson.Serialize(FloorPlanBuilder.Load(File.ReadAllText(GoldenPath("synthetic-current.lhscene"))));

        Assert.That(json, Does.StartWith("{\"ok\":true"));
        Assert.That(json, Does.Contain("\"isOpeningSpan\":true"));
        Assert.That(json, Does.Contain("\"openingIndex\":0"));
    }

    private static FloorPlan LoadGolden(string fileName)
    {
        PlanLoadResult result = FloorPlanBuilder.Load(File.ReadAllText(GoldenPath(fileName)));
        Assert.That(result.Ok, Is.True, result.Error);
        return result.Plan!;
    }

    private static string GoldenPath(string fileName, [CallerFilePath] string sourcePath = "")
    {
        string repositoryRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourcePath)!, "..", ".."));
        return Path.Combine(repositoryRoot, "Assets", "Tests", "Editor", "Fixtures", "Golden", fileName);
    }
}
