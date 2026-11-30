using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins how a scene snapshot becomes the saved work state, and how saved furniture is re-assigned to rooms; the
// same file also runs in core/LH.Core.Tests.
public class LhWorkStateAssemblerTests
{
    private const float LongLength = 2f;
    private const float ShortLength = 0.01f;

    private static WallData Wall(string id, float length, string texture = null)
    {
        var wall = new WallData(new Vector3(0f, 0f, 0f), new Vector3(length, 0f, 0f), 0.2f, 2.4f, 1.2f);
        wall.id = id;
        if (texture != null)
        {
            wall.TextureCode = texture;
        }

        return wall;
    }

    private static LhWorkStateWallSource StandaloneSource(WallData wall, string name = "Wall")
    {
        return new LhWorkStateWallSource { Name = name, Wall = wall };
    }

    private static LhWorkStateWallSource ContainerSource(float length, string persistentId, params WallData[] segments)
    {
        var container = new OpeningContainerData();
        container.Initialize(
            new Vector3(1f, 0f, 1f),
            new Vector3(1f + length, 0f, 1f),
            0.3f,
            2.5f,
            1.25f,
            7,
            8,
            true,
            false,
            false,
            true);
        if (persistentId != null)
        {
            container.SetPersistentWallId(persistentId);
        }

        var source = new LhWorkStateWallSource { Name = "Line", IsContainer = true, Container = container };
        source.SegmentWalls.AddRange(segments);
        return source;
    }

    private static LhWorkStateRoomSource RoomSource(RoomData data, string objectName = "Room (1)")
    {
        return new LhWorkStateRoomSource { Data = data, ObjectName = objectName };
    }

    private static LhWorkStateSceneSnapshot Snapshot(LhWorkStateWallSource[] walls, params LhWorkStateRoomSource[] rooms)
    {
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Walls.AddRange(walls);
        snapshot.Rooms.AddRange(rooms);
        return snapshot;
    }

    private static RoomData RoomWithWalls(IEnumerable<string> wallIds)
    {
        var room = new RoomData();
        room.SetWallIds(wallIds);
        return room;
    }

    private static List<Vector3> Square(float min, float max)
    {
        return new List<Vector3>
        {
            new Vector3(min, 0f, min),
            new Vector3(max, 0f, min),
            new Vector3(max, 0f, max),
            new Vector3(min, 0f, max),
        };
    }

    private static List<LhWorkVector3Dto> SquareDto(float min, float max)
    {
        var results = new List<LhWorkVector3Dto>();
        foreach (Vector3 vertex in Square(min, max))
        {
            results.Add(LhWorkVector3Dto.FromVector3(vertex));
        }

        return results;
    }

    private static LhWorkRoomDto RoomDto(string name, float min, float max, string roomCode = "")
    {
        return new LhWorkRoomDto { name = name, roomCode = roomCode, boundaryVertices = SquareDto(min, max) };
    }

    private static OpeningData Opening(OpeningPlacementType type, float centerDistance, string doorKey, string windowKey)
    {
        return new OpeningData
        {
            type = type,
            doorTypeKey = doorKey,
            windowTypeKey = windowKey,
            centerDistance = centerDistance,
        };
    }

    private static LhWorkFurnitureDto PlacedFurniture(float x, float z, string roomName, params string[] defectCodes)
    {
        var furniture = new LhWorkFurnitureDto
        {
            isPlaced = true,
            position = new LhWorkVector3Dto { x = x, y = 0f, z = z },
            roomName = roomName,
        };
        foreach (string code in defectCodes)
        {
            furniture.defects.Add(new LhWorkFurnitureDefectDto { mntnCd = code, locCd = "L", mtrlCd = "M" });
        }

        return furniture;
    }

    // ---- Build: walls ----

    [Test]
    public void Build_StandaloneWall_CopiesEveryField()
    {
        WallData data = Wall("w1", LongLength, "tex-a");
        data.SetGeometry(new Vector3(1f, 0.5f, 2f), new Vector3(4f, 0.5f, 6f), 0.25f, 2.7f, 1.35f);
        LhWorkStateWallSource source = StandaloneSource(data, "Wall A");
        source.StartVertexId = 3;
        source.EndVertexId = 4;
        source.SuppressStartHandle = true;
        source.EndSplitPoint = true;

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { source }));

        Assert.AreEqual(1, state.walls.Count);
        LhWorkWallDto wall = state.walls[0];
        Assert.AreEqual("w1", wall.id);
        Assert.AreEqual("Wall A", wall.name);
        Assert.AreEqual(new Vector3(1f, 0.5f, 2f), wall.start.ToVector3());
        Assert.AreEqual(new Vector3(4f, 0.5f, 6f), wall.end.ToVector3());
        Assert.AreEqual(0.25f, wall.thickness);
        Assert.AreEqual(2.7f, wall.height);
        Assert.AreEqual(1.35f, wall.centerY);
        Assert.AreEqual("tex-a", wall.textureCode);
        Assert.AreEqual(3, wall.startVertexId);
        Assert.AreEqual(4, wall.endVertexId);
        Assert.IsTrue(wall.suppressStartHandle);
        Assert.IsFalse(wall.suppressEndHandle);
        Assert.IsFalse(wall.startSplitPoint);
        Assert.IsTrue(wall.endSplitPoint);
        Assert.IsNotNull(wall.openings);
        Assert.AreEqual(0, wall.openings.Count);
    }

    [Test]
    public void Build_StandaloneWallWithoutData_SavesEmptyIdAndZeroVectors()
    {
        LhWorkStateWallSource source = StandaloneSource(null, "Orphan");

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { source }));

        LhWorkWallDto wall = state.walls[0];
        Assert.AreEqual(string.Empty, wall.id);
        Assert.AreEqual("Orphan", wall.name);
        Assert.AreEqual(Vector3.zero, wall.start.ToVector3());
        Assert.AreEqual(Vector3.zero, wall.end.ToVector3());
        Assert.AreEqual(0f, wall.thickness);
        Assert.AreEqual(0f, wall.height);
        Assert.AreEqual(0f, wall.centerY);
        Assert.AreEqual(string.Empty, wall.textureCode);
    }

    [Test]
    public void Build_NullEntriesAreSkipped()
    {
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Walls.Add(null);
        snapshot.Walls.Add(StandaloneSource(Wall("w1", LongLength)));
        snapshot.Rooms.Add(null);
        snapshot.Furniture.Add(null);

        LhWorkStateDto state = LhWorkStateAssembler.Build(snapshot);

        Assert.AreEqual(1, state.walls.Count);
        Assert.AreEqual(0, state.rooms.Count);
        Assert.AreEqual(0, state.furniture.Count);
    }

    [Test]
    public void Build_ContainerWall_UsesContainerDataForGeometryAndFlags()
    {
        LhWorkStateWallSource source = ContainerSource(LongLength, "line-1", Wall("s1", 1f, "tex-s"));

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { source }));

        LhWorkWallDto wall = state.walls[0];
        Assert.AreEqual("line-1", wall.id);
        Assert.AreEqual("Line", wall.name);
        Assert.AreEqual(new Vector3(1f, 0f, 1f), wall.start.ToVector3());
        Assert.AreEqual(new Vector3(3f, 0f, 1f), wall.end.ToVector3());
        Assert.AreEqual(0.3f, wall.thickness);
        Assert.AreEqual(2.5f, wall.height);
        Assert.AreEqual(1.25f, wall.centerY);
        Assert.AreEqual("tex-s", wall.textureCode);
        Assert.AreEqual(7, wall.startVertexId);
        Assert.AreEqual(8, wall.endVertexId);
        Assert.IsTrue(wall.suppressStartHandle);
        Assert.IsFalse(wall.suppressEndHandle);
        Assert.IsFalse(wall.startSplitPoint);
        Assert.IsTrue(wall.endSplitPoint);
    }

    [Test]
    public void ContainerWallId_PrefersPersistentId()
    {
        LhWorkStateWallSource source = ContainerSource(LongLength, "persist", Wall("seg", LongLength));

        Assert.AreEqual("persist", LhWorkStateAssembler.ContainerWallId(source));
    }

    [Test]
    public void ContainerWallId_BlankPersistentIdFallsBackToFirstNonEmptySegmentId()
    {
        LhWorkStateWallSource source = ContainerSource(
            LongLength,
            "   ",
            null,
            Wall(string.Empty, LongLength),
            Wall("segA", LongLength),
            Wall("segB", LongLength));

        Assert.AreEqual("segA", LhWorkStateAssembler.ContainerWallId(source));
    }

    [Test]
    public void ContainerWallId_FallsBackToNameWhenNoSegmentHasAnId()
    {
        LhWorkStateWallSource source = ContainerSource(LongLength, null, null, Wall(null, LongLength));
        source.Name = "Line (2)";

        Assert.AreEqual("Line (2)", LhWorkStateAssembler.ContainerWallId(source));

        source.Name = null;
        Assert.AreEqual(string.Empty, LhWorkStateAssembler.ContainerWallId(source));
    }

    [Test]
    public void ContainerTextureCode_TakesFirstNonBlankSegmentTexture()
    {
        LhWorkStateWallSource source = ContainerSource(
            LongLength,
            "p",
            null,
            Wall("a", LongLength, "  "),
            Wall("b", LongLength, "tex-b"),
            Wall("c", LongLength, "tex-c"));

        Assert.AreEqual("tex-b", LhWorkStateAssembler.ContainerTextureCode(source));
    }

    [Test]
    public void ContainerTextureCode_PrefersTheWallLinesOwnCode()
    {
        LhWorkStateWallSource source = ContainerSource(LongLength, "p", Wall("a", LongLength, "tex-segment"));
        source.Container.SetTextureCode("tex-line");

        Assert.AreEqual("tex-line", LhWorkStateAssembler.ContainerTextureCode(source));
    }

    [Test]
    public void ContainerTextureCode_EmptyWhenNoSegmentHasOne()
    {
        LhWorkStateWallSource source = ContainerSource(LongLength, "p", Wall("a", LongLength));

        Assert.AreEqual(string.Empty, LhWorkStateAssembler.ContainerTextureCode(source));
    }

    [Test]
    public void Build_ContainerOpenings_AreSortedByCenterDistanceAndMapped()
    {
        LhWorkStateWallSource source = ContainerSource(LongLength, "p", Wall("a", LongLength));
        OpeningData window = Opening(OpeningPlacementType.Window, 3f, "ignoredDoor", "W1");
        window.facingMode = OpeningFacingMode.Flipped;
        window.width = 1.2f;
        window.height = 1.1f;
        window.depth = 0.3f;
        window.bottomY = 0.9f;
        OpeningData door = Opening(OpeningPlacementType.Door, 1f, "D1", "ignoredWindow");
        door.doorOpensRight = true;
        door.doorVerticalFlip = true;
        door.facingMode = OpeningFacingMode.Normal;
        OpeningData autoDoor = Opening(OpeningPlacementType.Door, 2f, null, null);
        source.Openings.Add(window);
        source.Openings.Add(door);
        source.Openings.Add(autoDoor);

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { source }));

        List<LhWorkOpeningDto> openings = state.walls[0].openings;
        Assert.AreEqual(3, openings.Count);
        Assert.AreEqual(1f, openings[0].centerDistance);
        Assert.AreEqual("Door", openings[0].type);
        Assert.AreEqual("D1", openings[0].doorTypeKey);
        Assert.AreEqual("ignoredWindow", openings[0].windowTypeKey);
        Assert.AreEqual("D1", openings[0].prefabKey);
        Assert.IsTrue(openings[0].doorOpensRight);
        Assert.IsTrue(openings[0].doorVerticalFlip);
        Assert.AreEqual(1, openings[0].facingMode);

        Assert.AreEqual(2f, openings[1].centerDistance);
        Assert.AreEqual(string.Empty, openings[1].doorTypeKey);
        Assert.AreEqual(string.Empty, openings[1].windowTypeKey);
        Assert.AreEqual(string.Empty, openings[1].prefabKey);
        Assert.AreEqual(0, openings[1].facingMode);

        Assert.AreEqual(3f, openings[2].centerDistance);
        Assert.AreEqual("Window", openings[2].type);
        Assert.AreEqual("ignoredDoor", openings[2].doorTypeKey);
        Assert.AreEqual("W1", openings[2].windowTypeKey);
        Assert.AreEqual("W1", openings[2].prefabKey);
        Assert.AreEqual(2, openings[2].facingMode);
        Assert.AreEqual(1.2f, openings[2].width);
        Assert.AreEqual(1.1f, openings[2].height);
        Assert.AreEqual(0.3f, openings[2].depth);
        Assert.AreEqual(0.9f, openings[2].bottomY);
    }

    [Test]
    public void OpeningPrefabKey_DoorUsesDoorKeyWindowUsesWindowKey()
    {
        Assert.AreEqual("D", LhWorkStateAssembler.OpeningPrefabKey(Opening(OpeningPlacementType.Door, 0f, "D", "W")));
        Assert.AreEqual("W", LhWorkStateAssembler.OpeningPrefabKey(Opening(OpeningPlacementType.Window, 0f, "D", "W")));
        Assert.AreEqual(string.Empty, LhWorkStateAssembler.OpeningPrefabKey(Opening(OpeningPlacementType.Window, 0f, "D", null)));
    }

    // ---- Build: room wall references ----

    [Test]
    public void Build_RoomWallIds_AreRewrittenThroughSegmentAndPersistentIds()
    {
        LhWorkStateWallSource line = ContainerSource(LongLength, "line-1", Wall("seg1", 1f), Wall("seg2", 1f));
        LhWorkStateWallSource plain = StandaloneSource(Wall("plain", LongLength));
        RoomData room = RoomWithWalls(new[] { "plain", "seg1", "seg2", "line-1" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { line, plain }, RoomSource(room)));

        CollectionAssert.AreEqual(new[] { "plain", "line-1" }, state.rooms[0].wallIds);
    }

    [Test]
    public void Build_RoomWallIds_DropUnknownIdsAndKeepFirstOccurrenceOrder()
    {
        LhWorkStateWallSource first = StandaloneSource(Wall("a", LongLength));
        LhWorkStateWallSource second = StandaloneSource(Wall("b", LongLength));
        RoomData room = RoomWithWalls(new[] { "b", "missing", "a", "b" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { first, second }, RoomSource(room)));

        CollectionAssert.AreEqual(new[] { "b", "a" }, state.rooms[0].wallIds);
    }

    [Test]
    public void Build_ManualAndBaseboardExcludedWallIds_UseTheSameIdTable()
    {
        LhWorkStateWallSource line = ContainerSource(LongLength, "line-1", Wall("seg1", 1f));
        LhWorkStateWallSource plain = StandaloneSource(Wall("plain", LongLength));
        var room = new RoomData();
        room.SetManualWallIds(new[] { "seg1", "plain", "ghost" });
        room.SetBaseboardExcludedWallIds(new[] { "plain", "line-1", "ghost" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { line, plain }, RoomSource(room)));

        LhWorkRoomDto saved = state.rooms[0];
        Assert.IsTrue(saved.manualWallSelectionEnabled);
        CollectionAssert.AreEqual(new[] { "line-1", "plain" }, saved.manualWallIds);
        CollectionAssert.AreEqual(new[] { "plain", "line-1" }, saved.baseboardExcludedWallIds);
        Assert.AreEqual(0, saved.wallIds.Count);
    }

    [Test]
    public void Build_ShortStandaloneWall_IsSavedButNotReferenceable()
    {
        LhWorkStateWallSource shortWall = StandaloneSource(Wall("tiny", ShortLength));
        LhWorkStateWallSource longWall = StandaloneSource(Wall("big", LongLength));
        RoomData room = RoomWithWalls(new[] { "tiny", "big" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { shortWall, longWall }, RoomSource(room)));

        Assert.AreEqual(2, state.walls.Count);
        Assert.AreEqual("tiny", state.walls[0].id);
        CollectionAssert.AreEqual(new[] { "big" }, state.rooms[0].wallIds);
    }

    [Test]
    public void Build_ShortSegmentOfContainer_IsNotRegistered()
    {
        LhWorkStateWallSource line = ContainerSource(LongLength, "line-1", Wall("tinySeg", ShortLength), Wall("bigSeg", 1f));
        RoomData room = RoomWithWalls(new[] { "tinySeg", "bigSeg" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { line }, RoomSource(room)));

        CollectionAssert.AreEqual(new[] { "line-1" }, state.rooms[0].wallIds);

        RoomData onlyTiny = RoomWithWalls(new[] { "tinySeg" });
        state = LhWorkStateAssembler.Build(Snapshot(new[] { line }, RoomSource(onlyTiny)));
        Assert.AreEqual(0, state.rooms[0].wallIds.Count);
    }

    [Test]
    public void Build_ShortContainer_PersistentIdIsNotRegistered()
    {
        LhWorkStateWallSource line = ContainerSource(ShortLength, "line-short", Wall("seg", ShortLength));
        RoomData room = RoomWithWalls(new[] { "line-short", "seg" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { line }, RoomSource(room)));

        Assert.AreEqual("line-short", state.walls[0].id);
        Assert.AreEqual(0, state.rooms[0].wallIds.Count);
    }

    [Test]
    public void Build_ShortContainer_LongSegmentIsStillRegistered()
    {
        // Pinned as is: only the segment's own length is checked, so a long segment of a short line stays referenceable.
        LhWorkStateWallSource line = ContainerSource(ShortLength, "line-short", Wall("seg", LongLength));
        RoomData room = RoomWithWalls(new[] { "line-short", "seg" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { line }, RoomSource(room)));

        CollectionAssert.AreEqual(new[] { "line-short" }, state.rooms[0].wallIds);
    }

    [Test]
    public void Build_ContainerWithoutPersistentId_RegistersSegmentsUnderFirstSegmentId()
    {
        LhWorkStateWallSource line = ContainerSource(LongLength, null, Wall("segA", 1f), Wall("segB", 1f));
        RoomData room = RoomWithWalls(new[] { "segB" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new[] { line }, RoomSource(room)));

        Assert.AreEqual("segA", state.walls[0].id);
        CollectionAssert.AreEqual(new[] { "segA" }, state.rooms[0].wallIds);
    }

    [Test]
    public void NormalizeWallIds_HandlesNullInputs()
    {
        var table = new Dictionary<string, string> { { "a", "A" } };

        Assert.AreEqual(0, LhWorkStateAssembler.NormalizeWallIds(null, table).Count);
        Assert.AreEqual(0, LhWorkStateAssembler.NormalizeWallIds(new[] { "a" }, null).Count);
        CollectionAssert.AreEqual(new[] { "A" }, LhWorkStateAssembler.NormalizeWallIds(new string[] { null, "a", "a" }, table));
    }

    // ---- Build: rooms ----

    [Test]
    public void RoomDisplayName_PrefersRoomNameThenObjectName()
    {
        Assert.AreEqual("Kitchen", LhWorkStateAssembler.RoomDisplayName("Kitchen", "Room (1)"));
        Assert.AreEqual("Room (1)", LhWorkStateAssembler.RoomDisplayName(string.Empty, "Room (1)"));
        Assert.AreEqual("Room (1)", LhWorkStateAssembler.RoomDisplayName(null, "Room (1)"));
        Assert.AreEqual(string.Empty, LhWorkStateAssembler.RoomDisplayName(null, null));
    }

    [Test]
    public void Build_Room_CopiesEveryField()
    {
        var data = new RoomData
        {
            RoomName = "Living",
            RoomTypeKey = "type-living",
            RoomCode = "RC1",
            RoomNativeCode = "NC1",
            FloorTextureCode = "floor-1",
            CeilingTextureCode = "ceil-1",
            IsManualRoom = true,
            PlacementOffset = new Vector3(1f, 2f, 3f),
            BaseboardMode = BaseboardMode.ForceOff,
        };
        data.SetBoundaryVertices(Square(0f, 4f));

        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new LhWorkStateWallSource[0], RoomSource(data, "Obj")));

        LhWorkRoomDto room = state.rooms[0];
        Assert.AreEqual("Living", room.name);
        Assert.AreEqual("type-living", room.roomTypeKey);
        Assert.AreEqual("RC1", room.roomCode);
        Assert.AreEqual("NC1", room.roomNativeCode);
        Assert.AreEqual("floor-1", room.floorTextureCode);
        Assert.AreEqual("ceil-1", room.ceilingTextureCode);
        Assert.IsTrue(room.isManualRoom);
        Assert.AreEqual(new Vector3(1f, 2f, 3f), room.placementOffset.ToVector3());
        Assert.AreEqual(2, room.baseboardMode);
        Assert.AreEqual(4, room.boundaryVertices.Count);
        Assert.AreEqual(new Vector3(0f, 0f, 0f), room.boundaryVertices[0].ToVector3());
        Assert.AreEqual(new Vector3(4f, 0f, 0f), room.boundaryVertices[1].ToVector3());
        Assert.IsFalse(room.manualWallSelectionEnabled);
    }

    [Test]
    public void Build_RoomWithoutName_UsesObjectName()
    {
        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new LhWorkStateWallSource[0], RoomSource(new RoomData(), "Room (3)")));

        Assert.AreEqual("Room (3)", state.rooms[0].name);
    }

    [Test]
    public void Build_RoomWithoutData_SavesOnlyObjectNameAndAutoBaseboard()
    {
        LhWorkStateDto state = LhWorkStateAssembler.Build(Snapshot(new LhWorkStateWallSource[0], RoomSource(null, "Room (9)")));

        LhWorkRoomDto room = state.rooms[0];
        Assert.AreEqual("Room (9)", room.name);
        Assert.AreEqual(0, room.baseboardMode);
        Assert.AreEqual(string.Empty, room.roomCode);
        Assert.AreEqual(0, room.boundaryVertices.Count);
        Assert.AreEqual(0, room.wallIds.Count);
    }

    // ---- Build: furniture and order ----

    [Test]
    public void Build_Furniture_CopiesFieldsAndDefects()
    {
        var source = new LhWorkStateFurnitureSource
        {
            CatalogCode = "cat",
            ExportCode = "exp",
            NativeCode = "nat",
            Name = "Sofa",
            FurnishLocationCode = "loc",
            Position = new Vector3(1f, 2f, 3f),
            EulerAngles = new Vector3(0f, 90f, 0f),
            LocalScale = new Vector3(1f, 1.5f, 1f),
            IsPlaced = true,
            RoomName = "Living",
        };
        source.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "own1", locCd = "L1", mtrlCd = "M1" });
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Furniture.Add(source);

        LhWorkStateDto state = LhWorkStateAssembler.Build(snapshot);

        LhWorkFurnitureDto furniture = state.furniture[0];
        Assert.AreEqual("cat", furniture.catalogCode);
        Assert.AreEqual("exp", furniture.exportCode);
        Assert.AreEqual("nat", furniture.nativeCode);
        Assert.AreEqual("Sofa", furniture.name);
        Assert.AreEqual("loc", furniture.furnishLocationCode);
        Assert.AreEqual(new Vector3(1f, 2f, 3f), furniture.position.ToVector3());
        Assert.AreEqual(new Vector3(0f, 90f, 0f), furniture.eulerAngles.ToVector3());
        Assert.AreEqual(new Vector3(1f, 1.5f, 1f), furniture.localScale.ToVector3());
        Assert.IsTrue(furniture.isPlaced);
        Assert.AreEqual("Living", furniture.roomName);
        Assert.AreEqual(1, furniture.defects.Count);
        Assert.AreEqual("own1", furniture.defects[0].mntnCd);
        Assert.AreEqual("L1", furniture.defects[0].locCd);
        Assert.AreEqual("M1", furniture.defects[0].mtrlCd);
    }

    [Test]
    public void Build_FurnitureDefects_UseRoomCodeWhenPresentAndSkipNullEntries()
    {
        var source = new LhWorkStateFurnitureSource { RoomCode = "ROOM" };
        source.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "own1", locCd = null, mtrlCd = null });
        source.Defects.Add(null);
        source.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = null, locCd = "L", mtrlCd = "M" });
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Furniture.Add(source);

        LhWorkStateDto state = LhWorkStateAssembler.Build(snapshot);

        List<LhWorkFurnitureDefectDto> defects = state.furniture[0].defects;
        Assert.AreEqual(2, defects.Count);
        Assert.AreEqual("ROOM", defects[0].mntnCd);
        Assert.AreEqual(string.Empty, defects[0].locCd);
        Assert.AreEqual(string.Empty, defects[0].mtrlCd);
        Assert.AreEqual("ROOM", defects[1].mntnCd);
    }

    [Test]
    public void Build_FurnitureDefects_KeepOwnCodeWhenRoomCodeBlank()
    {
        var source = new LhWorkStateFurnitureSource { RoomCode = "  " };
        source.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = "own1", locCd = "L", mtrlCd = "M" });
        source.Defects.Add(new FurnitureDefectCatalogEntry { mntnCd = null, locCd = "L", mtrlCd = "M" });
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Furniture.Add(source);

        LhWorkStateDto state = LhWorkStateAssembler.Build(snapshot);

        Assert.AreEqual("own1", state.furniture[0].defects[0].mntnCd);
        Assert.AreEqual(string.Empty, state.furniture[0].defects[1].mntnCd);
    }

    [Test]
    public void Build_NullStringsInFurnitureAreSavedAsEmpty()
    {
        var source = new LhWorkStateFurnitureSource
        {
            CatalogCode = null,
            ExportCode = null,
            NativeCode = null,
            Name = null,
            FurnishLocationCode = null,
            RoomName = null,
        };
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Furniture.Add(source);

        LhWorkFurnitureDto furniture = LhWorkStateAssembler.Build(snapshot).furniture[0];

        Assert.AreEqual(string.Empty, furniture.catalogCode);
        Assert.AreEqual(string.Empty, furniture.exportCode);
        Assert.AreEqual(string.Empty, furniture.nativeCode);
        Assert.AreEqual(string.Empty, furniture.name);
        Assert.AreEqual(string.Empty, furniture.furnishLocationCode);
        Assert.AreEqual(string.Empty, furniture.roomName);
    }

    [Test]
    public void Build_KeepsSnapshotOrderForWallsRoomsAndFurniture()
    {
        var snapshot = new LhWorkStateSceneSnapshot();
        snapshot.Walls.Add(StandaloneSource(Wall("w2", LongLength), "second"));
        snapshot.Walls.Add(StandaloneSource(Wall("w1", LongLength), "first"));
        snapshot.Rooms.Add(RoomSource(new RoomData(), "r-b"));
        snapshot.Rooms.Add(RoomSource(new RoomData(), "r-a"));
        snapshot.Furniture.Add(new LhWorkStateFurnitureSource { Name = "f-b" });
        snapshot.Furniture.Add(new LhWorkStateFurnitureSource { Name = "f-a" });

        LhWorkStateDto state = LhWorkStateAssembler.Build(snapshot);

        Assert.AreEqual("w2", state.walls[0].id);
        Assert.AreEqual("w1", state.walls[1].id);
        Assert.AreEqual("r-b", state.rooms[0].name);
        Assert.AreEqual("r-a", state.rooms[1].name);
        Assert.AreEqual("f-b", state.furniture[0].name);
        Assert.AreEqual("f-a", state.furniture[1].name);
        Assert.AreEqual(1, state.version);
    }

    [Test]
    public void Build_NullSnapshot_ReturnsEmptyVersionOneState()
    {
        LhWorkStateDto state = LhWorkStateAssembler.Build(null);

        Assert.AreEqual(1, state.version);
        Assert.AreEqual(0, state.walls.Count);
        Assert.AreEqual(0, state.rooms.Count);
        Assert.AreEqual(0, state.furniture.Count);
    }

    // ---- LhWorkStateFurnitureRooms.ResolveRoom ----

    [Test]
    public void ResolveRoom_SavedRoomNameWinsWhileItContainsThePoint()
    {
        var rooms = new List<LhWorkRoomDto> { RoomDto("A", 0f, 10f), RoomDto("B", 0f, 10f) };

        LhWorkRoomDto resolved = LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(5f, 0f, 5f), "B", rooms);

        Assert.AreSame(rooms[1], resolved);
    }

    [Test]
    public void ResolveRoom_FallsBackToFirstContainingRoomWhenSavedRoomDoesNotContainPoint()
    {
        var rooms = new List<LhWorkRoomDto> { RoomDto("A", 0f, 10f), RoomDto("B", 20f, 30f), RoomDto("C", 0f, 10f) };

        Assert.AreSame(rooms[0], LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(5f, 0f, 5f), "B", rooms));
        Assert.AreSame(rooms[0], LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(5f, 0f, 5f), "Unknown", rooms));
        Assert.AreSame(rooms[0], LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(5f, 0f, 5f), string.Empty, rooms));
        Assert.AreSame(rooms[0], LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(5f, 0f, 5f), null, rooms));
    }

    [Test]
    public void ResolveRoom_ReturnsNullWhenNoRoomContainsThePoint()
    {
        var rooms = new List<LhWorkRoomDto> { RoomDto("A", 0f, 10f), null };

        Assert.IsNull(LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(50f, 0f, 50f), "A", rooms));
        Assert.IsNull(LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(50f, 0f, 50f), null, new List<LhWorkRoomDto>()));
    }

    [Test]
    public void ResolveRoom_RoomWithFewerThanThreeVerticesNeverContains()
    {
        var room = new LhWorkRoomDto
        {
            name = "Line",
            boundaryVertices = new List<LhWorkVector3Dto>
            {
                LhWorkVector3Dto.FromVector3(new Vector3(0f, 0f, 0f)),
                LhWorkVector3Dto.FromVector3(new Vector3(10f, 0f, 10f)),
            },
        };
        var empty = new LhWorkRoomDto { name = "Empty", boundaryVertices = null };
        var rooms = new List<LhWorkRoomDto> { room, empty };

        Assert.IsNull(LhWorkStateFurnitureRooms.ResolveRoom(new Vector3(5f, 0f, 5f), "Line", rooms));
    }

    // ---- LhWorkStateFurnitureRooms.Normalize ----

    [Test]
    public void Normalize_FixesRoomNameAndDefectCodes_AndCountsThem()
    {
        var state = LhWorkStateDto.CreateEmpty();
        state.rooms.Add(RoomDto("A", 0f, 10f, "CODE-A"));
        state.furniture.Add(PlacedFurniture(5f, 5f, "Stale", "x", "CODE-A", "y"));

        LhWorkStateFurnitureRoomFixes fixes = LhWorkStateFurnitureRooms.Normalize(state, room => room.roomCode);

        Assert.AreEqual(1, fixes.RoomNameFixes);
        Assert.AreEqual(2, fixes.DefectCodeFixes);
        Assert.AreEqual(0, fixes.UnresolvedFurniture);
        Assert.AreEqual("A", state.furniture[0].roomName);
        Assert.AreEqual("CODE-A", state.furniture[0].defects[0].mntnCd);
        Assert.AreEqual("CODE-A", state.furniture[0].defects[1].mntnCd);
        Assert.AreEqual("CODE-A", state.furniture[0].defects[2].mntnCd);
    }

    [Test]
    public void Normalize_AlreadyConsistentFurnitureCountsNothing()
    {
        var state = LhWorkStateDto.CreateEmpty();
        state.rooms.Add(RoomDto("A", 0f, 10f, "CODE-A"));
        state.furniture.Add(PlacedFurniture(5f, 5f, "A", "CODE-A"));

        LhWorkStateFurnitureRoomFixes fixes = LhWorkStateFurnitureRooms.Normalize(state, room => room.roomCode);

        Assert.AreEqual(0, fixes.RoomNameFixes);
        Assert.AreEqual(0, fixes.DefectCodeFixes);
        Assert.AreEqual(0, fixes.UnresolvedFurniture);
    }

    [Test]
    public void Normalize_CountsUnresolvedAndSkipsNotPlacedFurniture()
    {
        var state = LhWorkStateDto.CreateEmpty();
        state.rooms.Add(RoomDto("A", 0f, 10f, "CODE-A"));
        LhWorkFurnitureDto outside = PlacedFurniture(50f, 50f, "Keep", "keep");
        LhWorkFurnitureDto notPlaced = PlacedFurniture(5f, 5f, "Stale", "stale");
        notPlaced.isPlaced = false;
        state.furniture.Add(outside);
        state.furniture.Add(null);
        state.furniture.Add(notPlaced);

        LhWorkStateFurnitureRoomFixes fixes = LhWorkStateFurnitureRooms.Normalize(state, room => room.roomCode);

        Assert.AreEqual(1, fixes.UnresolvedFurniture);
        Assert.AreEqual(0, fixes.RoomNameFixes);
        Assert.AreEqual(0, fixes.DefectCodeFixes);
        Assert.AreEqual("Keep", outside.roomName);
        Assert.AreEqual("keep", outside.defects[0].mntnCd);
        Assert.AreEqual("Stale", notPlaced.roomName);
        Assert.AreEqual("stale", notPlaced.defects[0].mntnCd);
    }

    [Test]
    public void Normalize_NullResolverOrBlankCode_FixesNameButNotDefects()
    {
        var state = LhWorkStateDto.CreateEmpty();
        state.rooms.Add(RoomDto("A", 0f, 10f));
        state.furniture.Add(PlacedFurniture(5f, 5f, "Stale", "own"));

        LhWorkStateFurnitureRoomFixes withNull = LhWorkStateFurnitureRooms.Normalize(state, null);

        Assert.AreEqual(1, withNull.RoomNameFixes);
        Assert.AreEqual(0, withNull.DefectCodeFixes);
        Assert.AreEqual("own", state.furniture[0].defects[0].mntnCd);

        LhWorkStateFurnitureRoomFixes withBlank = LhWorkStateFurnitureRooms.Normalize(state, room => "  ");

        Assert.AreEqual(0, withBlank.RoomNameFixes);
        Assert.AreEqual(0, withBlank.DefectCodeFixes);
        Assert.AreEqual("own", state.furniture[0].defects[0].mntnCd);
    }

    [Test]
    public void Normalize_NullStateReturnsZeroFixes()
    {
        LhWorkStateFurnitureRoomFixes fixes = LhWorkStateFurnitureRooms.Normalize(null, room => "x");

        Assert.AreEqual(0, fixes.RoomNameFixes);
        Assert.AreEqual(0, fixes.DefectCodeFixes);
        Assert.AreEqual(0, fixes.UnresolvedFurniture);
    }
}
