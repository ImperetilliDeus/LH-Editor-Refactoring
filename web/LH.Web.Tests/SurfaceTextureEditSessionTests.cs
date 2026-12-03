using System.Linq;
using System.Text.Json;
using LH.Web.Plan;
using NUnit.Framework;
using UnityEngine;

// Wall, floor and ceiling materials in the web editing session follow the editor's material panel: the catalog
// lists the scene's materials with small pictures, the selected wall takes a listed code (a wall with doors as a
// whole) and walls drawn afterwards start with it.
public class SurfaceTextureEditSessionTests
{
    [Test]
    public void Catalog_ListsEveryCategoryWithPicturesAndFurnitureThumbnails()
    {
        LhWebCatalogData catalog = SceneExporter.Catalog;

        foreach (string category in new[] { LhWebSurfaceTexture.Wall, LhWebSurfaceTexture.Floor, LhWebSurfaceTexture.Ceiling })
        {
            Assert.That(catalog.surfaceTextures.Any(texture => texture.category == category && texture.image.Length > 0), Is.True, category);
        }

        Assert.That(catalog.surfaceTextures.Any(texture => texture.code == catalog.defaultWallTextureCode), Is.True, "the default wall is offered");
        Assert.That(catalog.furniture.All(item => item.thumbnail.Length > 0), Is.True, "every catalog piece has a picture");
    }

    [Test]
    public void SetWallTexture_PaintsTheWholeWallSurvivesSaveAndStartsNewWalls()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(40f, 0f, 0f));
        session.Select(0);
        Assert.That(session.AddOpening(OpeningPlacementType.Door, "unknown"), Is.Empty);
        session.Select(0);
        string code = WallCodes().Last();

        Assert.That(session.SetWallTexture(code), Is.True);
        Assert.That(session.Document.walls[0].textureCode, Is.EqualTo(code));
        Assert.That(session.BuildPlan().Walls[0].TextureCode, Is.EqualTo(code));
        session.AddWall(new Vector3(40f, 0f, 0f), new Vector3(40f, 0f, 30f));
        Assert.That(session.Document.walls[1].textureCode, Is.EqualTo(code), "walls drawn afterwards start with it");

        string? saved = session.Save(out string error);
        Assert.That(saved, Is.Not.Null, error);
        var reopened = new EditSession(SceneExporter.Catalog);
        Assert.That(reopened.Open(saved!), Is.Empty);
        Assert.That(reopened.Document.walls[0].textureCode, Is.EqualTo(code));
    }

    [Test]
    public void SetWallTexture_RefusesUnlistedCodesAndNoSelection()
    {
        var session = new EditSession(SceneExporter.Catalog);
        session.New();
        session.AddWall(new Vector3(0f, 0f, 0f), new Vector3(40f, 0f, 0f));

        Assert.That(session.SetWallTexture(WallCodes().First()), Is.False, "no wall is selected");
        session.Select(0);
        Assert.That(session.SetWallTexture("W999"), Is.False);
        Assert.That(session.SetWallTexture(FloorCode()), Is.False, "a floor material is not a wall material");
        Assert.That(session.Document.walls[0].textureCode, Is.Empty);
    }

    [Test]
    public void EditApi_ListsTexturesAndThumbnails()
    {
        using JsonDocument textures = JsonDocument.Parse(EditApi.SurfaceTextures());
        using JsonDocument items = JsonDocument.Parse(EditApi.FurnitureItems());

        JsonElement first = textures.RootElement.GetProperty("surfaceTextures")[0];
        Assert.That(first.GetProperty("category").GetString(), Is.EqualTo(LhWebSurfaceTexture.Wall));
        Assert.That(first.GetProperty("image").GetString(), Does.StartWith("catalog/textures/wall/"));
        Assert.That(items.RootElement.GetProperty("furnitureItems")[0].GetProperty("thumbnail").GetString(), Does.StartWith("catalog/furniture/"));
    }

    [Test]
    public void EditApi_GivesThe3DViewTexturesTilingAndOneDefaultPerCategory()
    {
        using JsonDocument textures = JsonDocument.Parse(EditApi.SurfaceTextures());
        JsonElement[] list = textures.RootElement.GetProperty("surfaceTextures").EnumerateArray().ToArray();

        foreach (string category in new[] { LhWebSurfaceTexture.Wall, LhWebSurfaceTexture.Floor })
        {
            JsonElement[] defaults = list.Where(texture => texture.GetProperty("category").GetString() == category && texture.GetProperty("isDefault").GetBoolean()).ToArray();
            Assert.That(defaults.Length, Is.EqualTo(1), category);
        }

        foreach (JsonElement texture in list)
        {
            Assert.That(texture.GetProperty("texture").GetString(), Does.StartWith("catalog/textures3d/"));
            Assert.That(texture.GetProperty("tilingX").GetSingle(), Is.GreaterThan(0f));
        }
    }

    private static string[] WallCodes()
    {
        return SceneExporter.Catalog.surfaceTextures.Where(texture => texture.category == LhWebSurfaceTexture.Wall).Select(texture => texture.code).ToArray();
    }

    private static string FloorCode()
    {
        return SceneExporter.Catalog.surfaceTextures.First(texture => texture.category == LhWebSurfaceTexture.Floor).code;
    }
}
