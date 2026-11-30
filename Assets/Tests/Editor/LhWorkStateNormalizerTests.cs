using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins what loading does to a work state before anything is built from it; the same file also runs in
// core/LH.Core.Tests.
public class LhWorkStateNormalizerTests
{
    private const float Tolerance = 1e-4f;

    [Test]
    public void Normalize_MergesAShorterOpeningWallLyingInsideALongerOne()
    {
        LhWorkStateDto state = State(
            Wall("long", 0f, 10f, Opening("Door", 2f)),
            Wall("short", 6f, 10f, Opening("Window", 1f)));
        state.rooms.Add(new LhWorkRoomDto { wallIds = new List<string> { "short", "long" } });

        Dictionary<string, string> merged = LhWorkStateNormalizer.Normalize(state);

        Assert.That(state.walls, Has.Count.EqualTo(1));
        Assert.That(merged["short"], Is.EqualTo("long"));
        // The window 1 along the short wall (from x 6) sits 7 along the long one; openings stay sorted.
        Assert.That(state.walls[0].openings[0].centerDistance, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(state.walls[0].openings[1].centerDistance, Is.EqualTo(7f).Within(Tolerance));
        Assert.That(state.walls[0].openings[1].type, Is.EqualTo("Window"));
        CollectionAssert.AreEqual(new[] { "long" }, state.rooms[0].wallIds);
    }

    [Test]
    public void Normalize_ReversesTheFacingOfOpeningsFromAWallRunningTheOtherWay()
    {
        LhWorkOpeningDto flipped = Opening("Door", 1f);
        flipped.facingMode = (int)OpeningFacingMode.Flipped;
        LhWorkStateDto state = State(
            Wall("long", 0f, 10f, Opening("Door", 2f)),
            Wall("short", 10f, 6f, flipped));

        LhWorkStateNormalizer.Normalize(state);

        LhWorkOpeningDto moved = state.walls[0].openings[1];
        Assert.That(moved.centerDistance, Is.EqualTo(9f).Within(Tolerance));
        Assert.That(moved.facingMode, Is.EqualTo((int)OpeningFacingMode.Normal));
    }

    [Test]
    public void Normalize_KeepsWallsThatDoNotShareAnEndpointOrHaveNoOpenings()
    {
        LhWorkStateDto state = State(
            Wall("long", 0f, 10f, Opening("Door", 2f)),
            Wall("inner", 4f, 6f, Opening("Window", 1f)),
            Wall("plain", 0f, 5f));

        LhWorkStateNormalizer.Normalize(state);

        Assert.That(state.walls, Has.Count.EqualTo(3));
    }

    [Test]
    public void Normalize_GivesWallsMeetingAtOnePointTheFirstVertexIdSeenThere()
    {
        LhWorkWallDto first = Wall("a", 0f, 5f);
        first.startVertexId = 1;
        first.endVertexId = 2;
        LhWorkWallDto second = Wall("b", 5f, 9f);
        second.startVertexId = 7;
        second.endVertexId = 0;

        LhWorkStateNormalizer.Normalize(State(first, second));

        Assert.That(second.startVertexId, Is.EqualTo(2));
        Assert.That(second.endVertexId, Is.EqualTo(0));
    }

    [Test]
    public void ResolveType_TreatsAnythingButWindowAsADoor()
    {
        Assert.That(LhWorkStateOpenings.ResolveType("Window"), Is.EqualTo(OpeningPlacementType.Window));
        Assert.That(LhWorkStateOpenings.ResolveType("Door"), Is.EqualTo(OpeningPlacementType.Door));
        Assert.That(LhWorkStateOpenings.ResolveType("window"), Is.EqualTo(OpeningPlacementType.Door));
        Assert.That(LhWorkStateOpenings.ResolveType(null), Is.EqualTo(OpeningPlacementType.Door));
    }

    [Test]
    public void ResolveTypeKey_PrefersThePrefabKeyForTheOpeningsOwnType()
    {
        var dto = new LhWorkOpeningDto { doorTypeKey = "F002", windowTypeKey = "S003", prefabKey = "E003" };

        Assert.That(LhWorkStateOpenings.ResolveTypeKey(OpeningPlacementType.Door, dto, true), Is.EqualTo("E003"));
        Assert.That(LhWorkStateOpenings.ResolveTypeKey(OpeningPlacementType.Door, dto, false), Is.Empty);
        dto.prefabKey = " ";
        Assert.That(LhWorkStateOpenings.ResolveTypeKey(OpeningPlacementType.Window, dto, false), Is.EqualTo("S003"));
    }

    [Test]
    public void WallNames_NumberRootsWithAtLeastTwoDigits()
    {
        Assert.That(WallNames.RootName(0, 7), Is.EqualTo("wall01"));
        Assert.That(WallNames.RootName(41, 42), Is.EqualTo("wall42"));
        Assert.That(WallNames.RootName(4, 120), Is.EqualTo("wall005"));
        Assert.That(WallNames.RoomObjectName(3), Is.EqualTo("Room_3"));
    }

    private static LhWorkStateDto State(params LhWorkWallDto[] walls)
    {
        LhWorkStateDto state = LhWorkStateDto.CreateEmpty();
        state.walls.AddRange(walls);
        return state;
    }

    private static LhWorkWallDto Wall(string id, float startX, float endX, params LhWorkOpeningDto[] openings)
    {
        return new LhWorkWallDto
        {
            id = id,
            start = LhWorkVector3Dto.FromVector3(new Vector3(startX, 0f, 0f)),
            end = LhWorkVector3Dto.FromVector3(new Vector3(endX, 0f, 0f)),
            thickness = 0.2f,
            height = 3f,
            centerY = 1.5f,
            openings = new List<LhWorkOpeningDto>(openings),
        };
    }

    private static LhWorkOpeningDto Opening(string type, float centerDistance)
    {
        return new LhWorkOpeningDto { type = type, centerDistance = centerDistance, width = 1f, height = 2f };
    }
}
