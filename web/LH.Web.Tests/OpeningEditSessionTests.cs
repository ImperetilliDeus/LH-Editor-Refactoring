using System.Collections.Generic;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Doors and windows in the web editing session follow the editor's opening panel: a new one goes into the free
// stretch closest to the wall's middle, typed sizes stop at the neighbours, a model change can take the model's
// reference size, a flip stores the explicit mode, and a drag keeps the opening on its wall.
public class OpeningEditSessionTests
{
    private const float Tolerance = 1e-4f;
    // No catalog entry has this key, so a new opening takes the scene's tool defaults unchanged.
    private const string UnknownKey = "NOT_IN_CATALOG";

    [Test]
    public void AddOpening_PutsTheDefaultDoorInTheMiddleAndSurvivesSaveAndReopen()
    {
        EditSession session = OpenWalls(Wall("w", 0f, 20f));
        session.Select(0);

        Assert.That(session.AddOpening(OpeningPlacementType.Door, UnknownKey), Is.Empty);

        LhWorkOpeningDto door = session.Document.walls[0].openings[0];
        Assert.That(session.SelectedOpening, Is.EqualTo(0));
        Assert.That(door.type, Is.EqualTo("Door"));
        Assert.That(door.doorTypeKey, Is.EqualTo(UnknownKey));
        Assert.That(door.prefabKey, Is.EqualTo(UnknownKey));
        Assert.That(door.centerDistance, Is.EqualTo(10f).Within(Tolerance));
        Assert.That(door.width, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(door.height, Is.EqualTo(21f).Within(Tolerance));
        Assert.That(door.depth, Is.EqualTo(0.5f).Within(Tolerance));
        Assert.That(door.bottomY, Is.EqualTo(0.01f).Within(Tolerance), "doors stand on the floor");
        Assert.That(door.facingMode, Is.EqualTo((int)OpeningFacingMode.Auto));

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        EditSession reopened = NewSession();
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.walls[0].id, Is.EqualTo("w"));
        Assert.That(reopened.Document.walls[0].openings[0].centerDistance, Is.EqualTo(10f).Within(Tolerance));
        Assert.That(reopened.Save(out _), Is.EqualTo(saved));
    }

    [Test]
    public void AddOpening_WindowTakesTheSceneWindowDefaults()
    {
        EditSession session = OpenWalls(Wall("w", 0f, 20f));
        session.Select(0);

        Assert.That(session.AddOpening(OpeningPlacementType.Window, UnknownKey), Is.Empty);

        LhWorkOpeningDto window = session.Document.walls[0].openings[0];
        LhWebOpeningDefaults defaults = SceneExporter.Catalog.openingDefaults;
        Assert.That(window.type, Is.EqualTo("Window"));
        Assert.That(window.windowTypeKey, Is.EqualTo(UnknownKey));
        Assert.That(window.doorTypeKey, Is.Empty);
        Assert.That(window.width, Is.EqualTo(defaults.windowWidthMillimeters / 100f).Within(Tolerance));
        Assert.That(window.height, Is.EqualTo(defaults.windowHeightMillimeters / 100f).Within(Tolerance));
        Assert.That(window.bottomY, Is.EqualTo(0.01f + defaults.windowBottomOffsetMillimeters / 100f).Within(Tolerance));
    }

    [Test]
    public void AddOpening_IsRefusedWithoutASelectedWallOrRoomOnIt()
    {
        LhWorkWallDto full = Wall("w", 0f, 10f);
        full.openings.Add(Door(5f, 10f));
        EditSession session = OpenWalls(full);

        Assert.That(session.AddOpening(OpeningPlacementType.Door, UnknownKey), Is.Not.Empty);
        session.Select(0);
        Assert.That(session.AddOpening(OpeningPlacementType.Door, UnknownKey), Is.Not.Empty);
        Assert.That(session.Document.walls[0].openings.Count, Is.EqualTo(1));
    }

    [Test]
    public void AddOpening_KeepsTheOpeningsSortedAndSelectsTheNewOne()
    {
        LhWorkWallDto wall = Wall("w", 0f, 30f);
        wall.openings.Add(Door(25f, 2f));
        EditSession session = OpenWalls(wall);
        session.Select(0);

        Assert.That(session.AddOpening(OpeningPlacementType.Door, UnknownKey), Is.Empty);

        List<LhWorkOpeningDto> openings = session.Document.walls[0].openings;
        Assert.That(openings.Count, Is.EqualTo(2));
        Assert.That(openings[0].centerDistance, Is.LessThan(openings[1].centerDistance));
        Assert.That(openings[session.SelectedOpening].doorTypeKey, Is.EqualTo(UnknownKey));
    }

    [Test]
    public void SetOpeningWidth_StopsAtTheNeighbourAroundTheFixedCenter()
    {
        LhWorkWallDto wall = Wall("w", 0f, 20f);
        wall.openings.Add(Door(5f, 2f));
        wall.openings.Add(Door(10f, 2f));
        EditSession session = OpenWalls(wall);
        session.SelectOpening(0, 1);

        Assert.That(session.SetOpeningWidth(2000f), Is.True);

        Assert.That(session.Document.walls[0].openings[1].width, Is.EqualTo(8f).Within(Tolerance));
        Assert.That(session.Document.walls[0].openings[1].centerDistance, Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void SetOpeningBottomOffsetAndHeight_StayInsideTheWall()
    {
        LhWorkWallDto wall = Wall("w", 0f, 20f);
        wall.openings.Add(Door(10f, 2f));
        EditSession session = OpenWalls(wall);
        session.SelectOpening(0, 0);

        Assert.That(session.SetOpeningBottomOffset(500f), Is.True);
        LhWorkOpeningDto door = session.Document.walls[0].openings[0];
        Assert.That(door.bottomY, Is.EqualTo(2.01f).Within(Tolerance), "a 20 high door fits only 2 above the bottom");
        Assert.That(door.height, Is.EqualTo(20f).Within(Tolerance));

        Assert.That(session.SetOpeningBottomOffset(0f), Is.True);
        Assert.That(session.SetOpeningHeight(5000f), Is.True);
        Assert.That(session.Document.walls[0].openings[0].height, Is.EqualTo(22f).Within(Tolerance));
    }

    [Test]
    public void SetOpeningModel_ToAReferenceSizedModelTakesItsReferenceSize()
    {
        LhWebOpeningType model = FindReferenceSizedModel();
        LhWorkWallDto wall = Wall("w", 0f, 40f);
        wall.thickness = 5f;
        EditSession session = OpenWalls(wall);
        session.Select(0);
        Assert.That(session.AddOpening(model.Type, UnknownKey), Is.Empty);

        Assert.That(session.SetOpeningModel(model.typeKey), Is.True);

        LhWorkOpeningDto opening = session.Document.walls[0].openings[0];
        Assert.That(opening.prefabKey, Is.EqualTo(model.typeKey));
        Assert.That(opening.width, Is.EqualTo(model.referenceSize.x).Within(Tolerance));
        Assert.That(opening.height, Is.EqualTo(Mathf.Min(model.referenceSize.y, 22f)).Within(Tolerance));
    }

    [Test]
    public void FlipOpening_StoresTheModeOppositeToTheFrontShownNow()
    {
        LhWorkWallDto wall = Wall("w", 0f, 20f);
        wall.openings.Add(Door(10f, 2f));
        EditSession session = OpenWalls(wall);
        session.SelectOpening(0, 0);

        PlanOpening before = session.BuildPlan().Walls[0].Openings[0];
        Assert.That(session.FlipOpening(), Is.True);
        PlanOpening flipped = session.BuildPlan().Walls[0].Openings[0];
        Assert.That(session.FlipOpening(), Is.True);

        Assert.That(before.IsFlipped, Is.False);
        Assert.That(before.Front.Y, Is.EqualTo(-1f).Within(Tolerance), "Normal keeps the front on the right of +X, which is -Z");
        Assert.That(flipped.FacingMode, Is.EqualTo(nameof(OpeningFacingMode.Flipped)));
        Assert.That(flipped.Front.Y, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(session.Document.walls[0].openings[0].facingMode, Is.EqualTo((int)OpeningFacingMode.Normal));
    }

    [Test]
    public void DeleteSelectedOpening_KeepsTheWallAndItsId()
    {
        LhWorkWallDto wall = Wall("w", 0f, 20f);
        wall.openings.Add(Door(10f, 2f));
        EditSession session = OpenWalls(wall);
        session.SelectOpening(0, 0);

        Assert.That(session.DeleteSelectedOpening(), Is.True);

        Assert.That(session.Document.walls.Count, Is.EqualTo(1));
        Assert.That(session.Document.walls[0].id, Is.EqualTo("w"));
        Assert.That(session.Document.walls[0].openings, Is.Empty);
        Assert.That(session.SelectedWall, Is.EqualTo(0));
        Assert.That(session.SelectedOpening, Is.EqualTo(-1));
    }

    [Test]
    public void DragOpening_JumpsTheNeighbourAndStopsAtTheWallEnd()
    {
        LhWorkWallDto wall = Wall("w", 0f, 20f);
        wall.openings.Add(Door(5f, 2f));
        wall.openings.Add(Door(15f, 2f));
        EditSession session = OpenWalls(wall);

        Assert.That(session.BeginOpeningDrag(0, 0), Is.True);
        Assert.That(session.DragOpening(new Vector3(8f, 0f, 3f)), Is.True);
        Assert.That(session.Document.walls[0].openings[0].centerDistance, Is.EqualTo(8f).Within(Tolerance), "projected onto the wall");
        session.DragOpening(new Vector3(30f, 0f, 3f));
        session.EndOpeningDrag();

        List<LhWorkOpeningDto> openings = session.Document.walls[0].openings;
        Assert.That(openings[0].centerDistance, Is.EqualTo(15f).Within(Tolerance));
        Assert.That(openings[1].centerDistance, Is.EqualTo(19f).Within(Tolerance));
        Assert.That(session.SelectedOpening, Is.EqualTo(1));
    }

    [Test]
    public void EditApi_ListsTheCatalogModelsAndAddsAnOpening()
    {
        using JsonDocument types = JsonDocument.Parse(EditApi.OpeningTypes());
        EditApi.New();
        EditApi.AddWall(0, 0, 20, 0);
        EditApi.Select(0);
        using JsonDocument added = JsonDocument.Parse(EditApi.AddOpening("Window", UnknownKey));

        JsonElement list = types.RootElement.GetProperty("openingTypes");
        Assert.That(list.GetArrayLength(), Is.GreaterThan(0));
        Assert.That(list[0].GetProperty("key").GetString(), Is.Not.Empty);
        JsonElement plan = added.RootElement.GetProperty("plan");
        Assert.That(plan.GetProperty("selectedOpening").GetInt32(), Is.EqualTo(0));
        Assert.That(plan.GetProperty("walls")[0].GetProperty("openings")[0].GetProperty("type").GetString(), Is.EqualTo("Window"));
    }

    private static LhWebOpeningType FindReferenceSizedModel()
    {
        foreach (LhWebOpeningType entry in SceneExporter.Catalog.openingTypes)
        {
            if (OpeningNewSizeRules.UsesReferenceSize(entry.SizeDefinition, GeometryTolerance.MinimumWallLength))
            {
                return entry;
            }
        }

        Assert.Fail("the catalog has no reference-sized model");
        return null!;
    }

    private static EditSession NewSession()
    {
        return new EditSession(SceneExporter.Catalog);
    }

    private static EditSession OpenWalls(params LhWorkWallDto[] walls)
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.AddRange(walls);
        EditSession session = NewSession();
        Assert.That(session.Open(LhWorkStateJson.ToJson(state, false)), Is.Empty);
        return session;
    }

    // A 1.5 thick, 22 high wall along X from x1 to x2, standing 0.01 above the ground as the editor draws it.
    private static LhWorkWallDto Wall(string id, float x1, float x2)
    {
        return new LhWorkWallDto
        {
            id = id,
            start = LhWorkVector3Dto.FromVector3(new Vector3(x1, 0f, 0f)),
            end = LhWorkVector3Dto.FromVector3(new Vector3(x2, 0f, 0f)),
            thickness = 1.5f,
            height = 22f,
            centerY = 11.01f,
            startVertexId = 1,
            endVertexId = 2,
            openings = new List<LhWorkOpeningDto>(),
        };
    }

    private static LhWorkOpeningDto Door(float centerDistance, float width)
    {
        return new LhWorkOpeningDto
        {
            type = "Door",
            doorTypeKey = UnknownKey,
            centerDistance = centerDistance,
            width = width,
            height = 20f,
            depth = 0.5f,
            bottomY = 0.01f,
        };
    }
}
