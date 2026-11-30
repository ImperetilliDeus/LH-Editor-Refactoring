using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the furniture placement rules shared by the editor's placement tool and the web version, and the catalog
// geometry the web uses in place of the prefab. The same file also runs in core/LH.Core.Tests.
public class FurniturePlacementRulesTests
{
    private const float Tolerance = 1e-4f;

    private sealed class Room
    {
    }

    [Test]
    public void LocationOptions_AreWallCeilingFloorAndTheFirstIsTheFallback()
    {
        LhDefectLocationCodeOption[] options = FurniturePlacementRules.LocationOptions();

        Assert.That(options, Has.Length.EqualTo(3));
        Assert.That(options[0].code, Is.EqualTo("2"));
        Assert.That(options[1].code, Is.EqualTo("1"));
        Assert.That(options[2].code, Is.EqualTo("3"));
        Assert.That(FurniturePlacementRules.InitialLocation("3"), Is.EqualTo("3"));
        Assert.That(FurniturePlacementRules.InitialLocation(""), Is.EqualTo("2"));
        Assert.That(FurniturePlacementRules.InitialLocation("9"), Is.EqualTo("2"));
    }

    [Test]
    public void ScaleForNewPiece_MultipliesThePrefabScaleUnlessTheMultiplierIsAboutOne()
    {
        Vector3 root = new Vector3(10f, 22f, 35f);

        Vector3 scaled = FurniturePlacementRules.ScaleForNewPiece(root, 0.6f);
        Vector3 kept = FurniturePlacementRules.ScaleForNewPiece(root, 1f);

        Assert.That(scaled.x, Is.EqualTo(6f).Within(Tolerance));
        Assert.That(scaled.z, Is.EqualTo(21f).Within(Tolerance));
        Assert.That(kept, Is.EqualTo(root));
    }

    [Test]
    public void PlacementPositionAndSurface_AddTheCatalogOffset()
    {
        Vector3 offset = new Vector3(1f, 10.8f, 0f);

        Vector3 position = FurniturePlacementRules.PlacementPosition(new Vector3(4f, 0.01f, 3f), offset, false, 10f);
        Vector3 snapped = FurniturePlacementRules.PlacementPosition(new Vector3(4f, 0.01f, 3f), Vector3.zero, true, 10f);

        Assert.That(position.x, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(position.z, Is.EqualTo(3f).Within(Tolerance));
        Assert.That(snapped.x, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(FurniturePlacementRules.SurfaceY(0.01f, 0f, offset), Is.EqualTo(10.81f).Within(Tolerance));
    }

    [Test]
    public void Rooms_PointerRoomFirstWhilePlacingAndPreviewRoomAsTheCommitFallback()
    {
        var pointer = new Room();
        var bounds = new Room();

        Assert.That(FurniturePlacementRules.PlacementRoom(pointer, bounds), Is.SameAs(pointer));
        Assert.That(FurniturePlacementRules.PlacementRoom(null, bounds), Is.SameAs(bounds));
        Assert.That(FurniturePlacementRules.CommitRoom(bounds, pointer), Is.SameAs(bounds));
        Assert.That(FurniturePlacementRules.CommitRoom<Room>(null, pointer), Is.SameAs(pointer));
    }

    [Test]
    public void IsValidPlacement_NeedsSurfaceRoomAndNoOverlap()
    {
        Assert.That(FurniturePlacementRules.IsValidPlacement(true, true, false), Is.True);
        Assert.That(FurniturePlacementRules.IsValidPlacement(false, true, false), Is.False);
        Assert.That(FurniturePlacementRules.IsValidPlacement(true, false, false), Is.False);
        Assert.That(FurniturePlacementRules.IsValidPlacement(true, true, true), Is.False);
    }

    [Test]
    public void DefectsForRoom_FillsTheRoomCodeOnlyWhenThereIsOne()
    {
        var defects = new List<FurnitureDefectCatalogEntry> { FurnitureDefects.Create("901", "2", "105") };

        List<FurnitureDefectCatalogEntry> coded = FurniturePlacementRules.DefectsForRoom(defects, "12");

        Assert.That(coded[0].mntnCd, Is.EqualTo("12"));
        Assert.That(coded[0].mtrlCd, Is.EqualTo("105"));
        Assert.That(FurniturePlacementRules.DefectsForRoom(defects, " "), Is.Null);
    }

    [Test]
    public void Geometry_TurnsTheRendererBoxesWithThePiece()
    {
        var item = new LhWebFurnitureItem();
        var box = new LhWebRendererBox();
        foreach (Vector3 corner in new[] { new Vector3(-1f, 0f, -2f), new Vector3(1f, 0f, -2f), new Vector3(1f, 3f, 2f), new Vector3(-1f, 3f, 2f) })
        {
            box.corners.Add(LhWorkVector3Dto.FromVector3(corner));
        }

        item.rendererBoxes.Add(box);
        Vector3 position = new Vector3(10f, 0.01f, 5f);

        Bounds straight = LhWebFurnitureGeometry.WorldBounds(item, position, Vector3.zero, Vector3.one);
        Bounds turned = LhWebFurnitureGeometry.WorldBounds(item, position, new Vector3(0f, 90f, 0f), Vector3.one);
        List<Vector3> footprint = LhWebFurnitureGeometry.Footprint(item, position, new Vector3(0f, 90f, 0f), Vector3.one);

        Assert.That(straight.size.x, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(straight.size.z, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(turned.size.x, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(turned.size.z, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(footprint, Has.Count.EqualTo(4));
        Assert.That(footprint[0].y, Is.EqualTo(0.01f).Within(Tolerance));
        Assert.That(Mathf.Abs(footprint[0].x - 10f), Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void Overlaps_UsesTheShrunkenBoxAgainstOtherPieces()
    {
        var bounds = new Bounds(Vector3.zero, new Vector3(2f, 2f, 2f));
        var touching = new Bounds(new Vector3(2f, 0f, 0f), new Vector3(2f, 2f, 2f));
        var inside = new Bounds(new Vector3(1.5f, 0f, 0f), new Vector3(2f, 2f, 2f));

        Assert.That(LhWebFurnitureGeometry.Overlaps(bounds, new[] { touching }, 0.05f), Is.False, "touching is not in the way");
        Assert.That(LhWebFurnitureGeometry.Overlaps(bounds, new[] { inside }, 0.05f), Is.True);
        Assert.That(LhWebFurnitureGeometry.Overlaps(bounds, new Bounds[0], 0.05f), Is.False);
    }
}
