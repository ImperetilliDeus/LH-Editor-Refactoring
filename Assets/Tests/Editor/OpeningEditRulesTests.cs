using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the door and window editing rules shared by the editor's opening panel and the web version: adding one,
// typed sizes, a model change and the front flip. The same file also runs in core/LH.Core.Tests.
public class OpeningEditRulesTests
{
    private const float Tolerance = 1e-4f;
    private const float MinSegment = 0.01f;

    private static readonly OpeningEditDefaults Defaults = new OpeningEditDefaults
    {
        DoorWidth = 9f,
        DoorHeight = 21f,
        DoorDepth = 0.5f,
        DoorBottomOffset = 0.5f,
        WindowWidth = 9f,
        WindowHeight = 8f,
        WindowDepth = 0.5f,
        WindowBottomOffset = 8f,
        MinimumSideWall = 0f,
        MinimumSegmentLength = MinSegment,
    };

    // A 1.5 thick, 22 high wall along X standing on the ground.
    private static OpeningContainerData MakeContainer(float length)
    {
        OpeningContainerData container = default;
        container.Initialize(Vector3.zero, new Vector3(length, 0f, 0f), 1.5f, 22f, 11f, 1, 2, false, false, false, false);
        return container;
    }

    private static OpeningData MakeDoor(float centerDistance, float width)
    {
        OpeningData opening = default;
        opening.Initialize(OpeningPlacementType.Door, "DOOR", string.Empty, false, false, centerDistance, width, 21f, 0.5f, 0.5f);
        return opening;
    }

    private static OpeningSizeDefinition ReferenceSized(Vector3 referenceSize, float bottomOffset)
    {
        return new OpeningSizeDefinition
        {
            referenceSize = referenceSize,
            useParametricModel = true,
            parametricProfileKey = ParametricOpeningProfileKeys.ApartmentVentWindow,
            useDefaultBottomOffset = true,
            defaultBottomOffset = bottomOffset,
            sizeLimits = new OpeningSizeLimits(Vector3.zero, Vector3.zero),
        };
    }

    private static OpeningSizeDefinition Limited(Vector3 minSize, Vector3 maxSize)
    {
        return new OpeningSizeDefinition { sizeLimits = new OpeningSizeLimits(minSize, maxSize) };
    }

    [Test]
    public void TryCreate_PutsTheDefaultDoorInTheMiddleOfTheWall()
    {
        bool created = OpeningEditRules.TryCreate(
            MakeContainer(20f), new List<OpeningData>(), OpeningPlacementType.Door, "DOOR_A", null, Defaults, out OpeningData door);

        Assert.That(created, Is.True);
        Assert.That(door.type, Is.EqualTo(OpeningPlacementType.Door));
        Assert.That(door.doorTypeKey, Is.EqualTo("DOOR_A"));
        Assert.That(door.windowTypeKey, Is.Empty);
        Assert.That(door.facingMode, Is.EqualTo(OpeningFacingMode.Auto));
        Assert.That(door.centerDistance, Is.EqualTo(10f).Within(Tolerance));
        Assert.That(door.width, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(door.height, Is.EqualTo(21f).Within(Tolerance));
        Assert.That(door.depth, Is.EqualTo(0.5f).Within(Tolerance));
        Assert.That(door.bottomY, Is.EqualTo(0.5f).Within(Tolerance));
    }

    [Test]
    public void TryCreate_AReferenceSizedModelTakesItsReferenceSizeAndBottomHeight()
    {
        bool created = OpeningEditRules.TryCreate(
            MakeContainer(20f),
            new List<OpeningData>(),
            OpeningPlacementType.Window,
            "VENT",
            ReferenceSized(new Vector3(12f, 8f, 3f), 9f),
            Defaults,
            out OpeningData window);

        Assert.That(created, Is.True);
        Assert.That(window.windowTypeKey, Is.EqualTo("VENT"));
        Assert.That(window.doorTypeKey, Is.Empty);
        Assert.That(window.width, Is.EqualTo(12f).Within(Tolerance));
        Assert.That(window.height, Is.EqualTo(8f).Within(Tolerance));
        Assert.That(window.depth, Is.EqualTo(1.5f).Within(Tolerance), "never thicker than the wall");
        Assert.That(window.bottomY, Is.EqualTo(9f).Within(Tolerance));
    }

    [Test]
    public void TryCreate_FailsWhenTheWallHasNoRoomOrNoHeightLeft()
    {
        var full = new List<OpeningData> { MakeDoor(10f, 20f) };
        OpeningEditDefaults tooHigh = Defaults;
        tooHigh.DoorBottomOffset = 22f;

        Assert.That(OpeningEditRules.TryCreate(MakeContainer(20f), full, OpeningPlacementType.Door, "DOOR", null, Defaults, out _), Is.False);
        Assert.That(OpeningEditRules.TryCreate(MakeContainer(20f), new List<OpeningData>(), OpeningPlacementType.Door, "DOOR", null, tooHigh, out _), Is.False);
    }

    [Test]
    public void TryCreate_ShrinksTheOpeningToTheFreeStretch()
    {
        var openings = new List<OpeningData> { MakeDoor(5f, 10f) };

        bool created = OpeningEditRules.TryCreate(MakeContainer(16f), openings, OpeningPlacementType.Door, "DOOR", null, Defaults, out OpeningData door);

        Assert.That(created, Is.True);
        Assert.That(door.centerDistance - door.width * 0.5f, Is.GreaterThanOrEqualTo(10f - Tolerance));
        Assert.That(door.centerDistance + door.width * 0.5f, Is.LessThanOrEqualTo(16f - MinSegment + Tolerance));
        Assert.That(door.width, Is.LessThan(9f));
    }

    [Test]
    public void TryCreateAt_FillsTheGivenStretchWithTheDefaultHeight()
    {
        bool created = OpeningEditRules.TryCreateAt(
            MakeContainer(20f), new List<OpeningData>(), OpeningPlacementType.Window, "WINDOW", null, Defaults, 6f, 4f, out OpeningData window);

        Assert.That(created, Is.True);
        Assert.That(window.windowTypeKey, Is.EqualTo("WINDOW"));
        Assert.That(window.centerDistance, Is.EqualTo(6f).Within(Tolerance));
        Assert.That(window.width, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(window.height, Is.EqualTo(8f).Within(Tolerance));
        Assert.That(window.bottomY, Is.EqualTo(8f).Within(Tolerance));
    }

    [Test]
    public void TryCreateAt_StaysOnTheWallAndClearOfANeighbour()
    {
        var openings = new List<OpeningData> { MakeDoor(10f, 4f) };

        bool created = OpeningEditRules.TryCreateAt(
            MakeContainer(20f), openings, OpeningPlacementType.Door, "DOOR", null, Defaults, 7f, 4f, out OpeningData door);
        bool pastTheEnd = OpeningEditRules.TryCreateAt(
            MakeContainer(20f), new List<OpeningData>(), OpeningPlacementType.Door, "DOOR", null, Defaults, 19f, 4f, out OpeningData atEnd);

        Assert.That(created, Is.True);
        Assert.That(door.centerDistance + door.width * 0.5f, Is.LessThanOrEqualTo(8f - MinSegment + Tolerance));
        Assert.That(door.width, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(pastTheEnd, Is.True);
        Assert.That(atEnd.centerDistance + atEnd.width * 0.5f, Is.LessThanOrEqualTo(20f - MinSegment + Tolerance));
    }

    [Test]
    public void TryResolveWidth_StopsAtTheNeighbourAroundTheFixedCenter()
    {
        var openings = new List<OpeningData> { MakeDoor(5f, 2f), MakeDoor(10f, 2f) };

        bool ok = OpeningEditRules.TryResolveWidth(MakeContainer(20f), openings, 1, 10f, 20f, 0f, MinSegment, null, out float width);

        Assert.That(ok, Is.True);
        Assert.That(width, Is.EqualTo(8f).Within(Tolerance));
    }

    [Test]
    public void TryResolveWidth_IsRefusedWhenOnlyAWallPieceIsLeft()
    {
        var openings = new List<OpeningData> { MakeDoor(5f, 2f), MakeDoor(6.004f, 2f) };

        bool ok = OpeningEditRules.TryResolveWidth(MakeContainer(20f), openings, 1, 6.004f, 3f, 0f, MinSegment, null, out _);

        Assert.That(ok, Is.False);
    }

    [Test]
    public void TryResolveHeight_KeepsUnderTheWallTopAndRefusesNothing()
    {
        OpeningContainerData container = MakeContainer(20f);

        Assert.That(OpeningEditRules.TryResolveHeight(container, 30f, 0.5f, MinSegment, null, out float height), Is.True);
        Assert.That(height, Is.EqualTo(21.5f).Within(Tolerance));
        Assert.That(OpeningEditRules.TryResolveHeight(container, 3f, 21.995f, MinSegment, null, out _), Is.False);
    }

    [Test]
    public void ResolveDepth_IsNeverThickerThanTheWallAlsoAfterTheCatalogLimits()
    {
        var maxOne = new OpeningSizeLimits(Vector3.zero, new Vector3(0f, 0f, 1f));
        var minTwo = new OpeningSizeLimits(new Vector3(0f, 0f, 2f), Vector3.zero);

        Assert.That(OpeningEditRules.ResolveDepth(1.5f, 3f, null), Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(OpeningEditRules.ResolveDepth(1.5f, 3f, maxOne), Is.EqualTo(1f).Within(Tolerance));
        Assert.That(OpeningEditRules.ResolveDepth(1.5f, 0.5f, minTwo), Is.EqualTo(1.5f).Within(Tolerance));
    }

    [Test]
    public void ResolveBottomOffset_KeepsTheOpeningInsideTheWallThenRefitsItsHeight()
    {
        OpeningContainerData container = MakeContainer(20f);

        OpeningEditRules.ResolveBottomOffset(container, 21f, 5f, MinSegment, null, out float raisedBottom, out float raisedHeight);
        OpeningEditRules.ResolveBottomOffset(container, 30f, 5f, MinSegment, null, out float tallBottom, out float tallHeight);

        Assert.That(raisedBottom, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(raisedHeight, Is.EqualTo(21f).Within(Tolerance));
        Assert.That(tallBottom, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(tallHeight, Is.EqualTo(22f).Within(Tolerance));
    }

    [Test]
    public void ChangeModel_ToAReferenceSizedModelTakesItsSizeWithoutCheckingTheNeighbours()
    {
        var openings = new List<OpeningData> { MakeDoor(3f, 4f), MakeDoor(10f, 9f) };

        OpeningData changed = OpeningEditRules.ChangeModel(
            MakeContainer(20f), openings, 1, openings[1], "PANTRY", ReferenceSized(new Vector3(12f, 8f, 3f), 9f), 0f, MinSegment);

        Assert.That(changed.doorTypeKey, Is.EqualTo("PANTRY"));
        Assert.That(changed.width, Is.EqualTo(12f).Within(Tolerance));
        Assert.That(changed.height, Is.EqualTo(8f).Within(Tolerance));
        Assert.That(changed.depth, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(changed.bottomY, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(changed.centerDistance, Is.EqualTo(10f).Within(Tolerance));
    }

    [Test]
    public void ChangeModel_ToAnotherModelFitsTheSizeToItsLimits()
    {
        var openings = new List<OpeningData> { MakeDoor(10f, 9f) };

        OpeningData limited = OpeningEditRules.ChangeModel(
            MakeContainer(20f), openings, 0, openings[0], "NARROW", Limited(Vector3.zero, new Vector3(6f, 0f, 0.3f)), 0f, MinSegment);
        OpeningData unknown = OpeningEditRules.ChangeModel(MakeContainer(20f), openings, 0, openings[0], "OTHER", null, 0f, MinSegment);

        Assert.That(limited.doorTypeKey, Is.EqualTo("NARROW"));
        Assert.That(limited.width, Is.EqualTo(6f).Within(Tolerance));
        Assert.That(limited.height, Is.EqualTo(21f).Within(Tolerance));
        Assert.That(limited.depth, Is.EqualTo(0.3f).Within(Tolerance));
        Assert.That(unknown.doorTypeKey, Is.EqualTo("OTHER"));
        Assert.That(unknown.width, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(unknown.depth, Is.EqualTo(0.5f).Within(Tolerance), "depth is only refitted with a catalog entry");
    }

    [Test]
    public void ChangeModel_ToAnotherModelWithACatalogBottomHeightMovesThereAndKeepsItsSize()
    {
        var openings = new List<OpeningData> { MakeDoor(10f, 9f) };
        OpeningSizeDefinition onFloor = Limited(Vector3.zero, Vector3.zero);
        onFloor.useDefaultBottomOffset = true;
        onFloor.defaultBottomOffset = 0f;

        OpeningData grounded = OpeningEditRules.ChangeModel(MakeContainer(20f), openings, 0, openings[0], "FLOOR", onFloor, 0f, MinSegment);
        OpeningData kept = OpeningEditRules.ChangeModel(
            MakeContainer(20f), openings, 0, openings[0], "KEEP", Limited(Vector3.zero, Vector3.zero), 0f, MinSegment);

        Assert.That(grounded.bottomY, Is.EqualTo(0f).Within(Tolerance));
        Assert.That(grounded.width, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(grounded.height, Is.EqualTo(21f).Within(Tolerance));
        Assert.That(kept.bottomY, Is.EqualTo(0.5f).Within(Tolerance), "no catalog bottom height keeps the current one");
    }

    [Test]
    public void FlippedMode_IsTheExplicitModeOppositeToTheFrontShownNow()
    {
        Assert.That(OpeningEditRules.FlippedMode(false), Is.EqualTo(OpeningFacingMode.Flipped));
        Assert.That(OpeningEditRules.FlippedMode(true), Is.EqualTo(OpeningFacingMode.Normal));
    }

    [Test]
    public void MatchesCatalogEntry_ByTypeKeyOrDisplayNameOfTheSameType()
    {
        Assert.That(OpeningEditRules.MatchesCatalogEntry(OpeningPlacementType.Door, "D1", "Door one", OpeningPlacementType.Door, "D1"), Is.True);
        Assert.That(OpeningEditRules.MatchesCatalogEntry(OpeningPlacementType.Door, "D1", "Door one", OpeningPlacementType.Door, "Door one"), Is.True);
        Assert.That(OpeningEditRules.MatchesCatalogEntry(OpeningPlacementType.Window, "D1", "Door one", OpeningPlacementType.Door, "D1"), Is.False);
        Assert.That(OpeningEditRules.MatchesCatalogEntry(OpeningPlacementType.Door, "D1", "Door one", OpeningPlacementType.Door, " "), Is.False);
    }

    [Test]
    public void ProjectCenterDistance_MeasuresAlongTheWallIgnoringHeightAndSideOffset()
    {
        OpeningContainerData container = default;
        container.Initialize(Vector3.zero, new Vector3(0f, 0f, 10f), 1.5f, 22f, 11f, 1, 2, false, false, false, false);

        Assert.That(OpeningEditRules.ProjectCenterDistance(container, new Vector3(3f, 5f, 4f)), Is.EqualTo(4f).Within(Tolerance));
    }
}
