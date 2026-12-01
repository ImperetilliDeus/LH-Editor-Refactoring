using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

// Pins what the mobile-viewer export builder (LH.Export.LhSceneExportBuilder) produces today: Room.WallSet
// fallbacks, default textures, wall ids, room ids and names, furniture, openings and wall segmentation.
// The code is the spec: oddities are pinned as they are and called out in comments.
public class LhSceneExportBehaviourTests
{
    private const float Tolerance = 1e-4f;
    private const float TransformTolerance = 1e-3f;

    private readonly List<GameObject> createdObjects = new List<GameObject>();
    private bool roomManagerInstanceTouched;
    private object previousRoomManagerInstance;

    private sealed class OpeningSpec
    {
        public string typeName = "Door";
        public string doorKey = string.Empty;
        public string windowKey = string.Empty;
        public float center;
        public float width = 1f;
        public float height = 2f;
        public float depth = 0.1f;
        public float bottomY;
        public Vector3? worldPosition;
    }

    [TearDown]
    public void TearDown()
    {
        if (roomManagerInstanceTouched)
        {
            UnityEngine.Object previous = previousRoomManagerInstance as UnityEngine.Object;
            SetRoomManagerInstance(previous != null ? previousRoomManagerInstance : null);
            roomManagerInstanceTouched = false;
            previousRoomManagerInstance = null;
        }

        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
        }

        createdObjects.Clear();
    }

    // ---------------------------------------------------------------------------------------------
    // 1. Room.WallSet fallbacks
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void Build_RoomWithoutWallIds_ReferencesWallSetWallsMappedThroughExportRoots()
    {
        Component standalone = CreateWall("wall01", "s1", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f));
        Component container = CreateContainer("wall02", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f), 0.2f, 3f, 1.5f, null);
        Component containerChild = CreateWall("Segment", "c1", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f), 3f, 1.5f, 0.2f, container.transform);
        Component standalone2 = CreateWall("wall03", "s2", new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f));
        Component notExported = CreateWall("wall04", "s3", new Vector3(-1f, 0f, 1f), new Vector3(-1f, 0f, -1f));
        Component room = CreateRoom("Room", "Room", "902", Rect(0f, 0f, 1f), WallArray(containerChild, standalone2, notExported));
        SetRoomWallIds(room);

        object scene = InvokeBuild(false, WallArray(standalone, containerChild, standalone2), RoomArray(room));

        // Export ids follow the wall list: standalone 1, container 2, standalone2 3. The wall set wall that is not
        // exported has no export root id and is skipped; the container child maps to its container's id.
        Assert.That(ToIntList(GetFieldValue<IList>(GetRoom(scene, 0), "walls")), Is.EquivalentTo(new[] { 2, 3 }));
    }

    [Test]
    public void Build_RoomWithOnlyUnknownWallIds_FallsBackToWallSetWalls()
    {
        Component a = CreateWall("wall01", "a", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f));
        Component b = CreateWall("wall02", "b", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f));
        Component room = CreateRoom("Room", "Room", "902", Rect(0f, 0f, 1f), WallArray(a, b));
        SetRoomWallIds(room, "stale-1");

        object scene = InvokeBuild(false, WallArray(a, b), RoomArray(room));

        Assert.That(ToIntList(GetFieldValue<IList>(GetRoom(scene, 0), "walls")), Is.EquivalentTo(new[] { 1, 2 }));
    }

    [Test]
    public void Build_RoomWithFewerThanThreeBoundaryVertices_BuildsSurfacesFromPolygonOfWallSetWalls()
    {
        Component w1 = CreateWall("wall01", "w1", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f));
        Component w2 = CreateWall("wall02", "w2", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f));
        Component w3 = CreateWall("wall03", "w3", new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f));
        Component w4 = CreateWall("wall04", "w4", new Vector3(-1f, 0f, 1f), new Vector3(-1f, 0f, -1f));
        Component room = CreateRoom("Room", "Room", "902", new List<Vector3>(), WallArray(w1, w2, w3, w4), Rect(0f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(w1, w2, w3, w4), RoomArray(room));

        object exportedRoom = GetRoom(scene, 0);
        Assert.That(ToIntList(GetFieldValue<IList>(exportedRoom, "walls")), Is.EquivalentTo(new[] { 1, 2, 3, 4 }));
        string[] expectedCorners = { "-1:-1", "1:-1", "1:1", "-1:1" };
        object floor = GetFieldValue<object>(exportedRoom, "floor");
        object ceil = GetFieldValue<object>(exportedRoom, "ceil");
        Assert.That(GetFieldValue<int>(floor, "meshType"), Is.EqualTo(1));
        Assert.That(GetFieldValue<int>(ceil, "meshType"), Is.EqualTo(1));
        Assert.That(GetFieldValue<IList>(GetFieldValue<object>(floor, "mesh"), "vertices"), Has.Count.EqualTo(4));
        Assert.That(GetFieldValue<IList>(GetFieldValue<object>(floor, "mesh"), "triangles"), Has.Count.EqualTo(6));
        Assert.That(CollectCorners(GetFieldValue<object>(floor, "mesh")), Is.EquivalentTo(expectedCorners));
        Assert.That(CollectCorners(GetFieldValue<object>(ceil, "mesh")), Is.EquivalentTo(expectedCorners));
        // A custom mesh always carries unit scale; the scale only matters for meshType 0.
        AssertVector(ReadVector(floor, "scale"), Vector3.one, Tolerance);
        AssertVector(ReadVector(floor, "position"), new Vector3(0f, 0.1f, 0f), Tolerance);
        AssertVector(ReadVector(ceil, "position"), new Vector3(0f, 3f, 0f), Tolerance);
    }

    [Test]
    public void Build_RoomWithTwoBoundaryVerticesAndNoWallSet_UsesBoundsOfThoseVerticesAsFlatScale()
    {
        Component room = CreateRoom(
            "Room",
            "Room",
            "902",
            new List<Vector3> { new Vector3(-1f, 0f, -1f), new Vector3(3f, 0f, 1f) },
            null,
            Rect(0f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        object floor = GetFieldValue<object>(GetRoom(scene, 0), "floor");
        Assert.That(GetFieldValue<int>(floor, "meshType"), Is.EqualTo(0));
        AssertVector(ReadVector(floor, "scale"), new Vector3(4f, 1f, 2f), Tolerance);
        AssertVector(ReadVector(floor, "position"), new Vector3(0f, 0.1f, 0f), Tolerance);
        object mesh = GetFieldValue<object>(floor, "mesh");
        Assert.That(GetFieldValue<IList>(mesh, "vertices"), Is.Empty);
        Assert.That(GetFieldValue<IList>(mesh, "triangles"), Is.Empty);
        Assert.That(GetFieldValue<IList>(mesh, "normals"), Is.Empty);
        Assert.That(GetFieldValue<IList>(mesh, "uvs"), Is.Empty);
    }

    [Test]
    public void Build_RoomWithDegenerateBoundaryExtent_ReplacesZeroExtentWithOne()
    {
        // Both vertices share x, so the x extent is 0 and is exported as 1; z extent is 4.
        Component room = CreateRoom(
            "Room",
            "Room",
            "902",
            new List<Vector3> { new Vector3(2f, 0f, -1f), new Vector3(2f, 0f, 3f) },
            null,
            Rect(0f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        object floor = GetFieldValue<object>(GetRoom(scene, 0), "floor");
        AssertVector(ReadVector(floor, "scale"), new Vector3(1f, 1f, 4f), Tolerance);
    }

    [Test]
    public void Build_RoomWithoutAnyBoundaryVertices_ExportsUnitScaleAndEmptyMesh()
    {
        Component room = CreateRoom("Room", "Room", "902", new List<Vector3>(), null, Rect(0f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        object ceil = GetFieldValue<object>(GetRoom(scene, 0), "ceil");
        Assert.That(GetFieldValue<int>(ceil, "meshType"), Is.EqualTo(0));
        AssertVector(ReadVector(ceil, "scale"), Vector3.one, Tolerance);
        Assert.That(GetFieldValue<IList>(GetFieldValue<object>(ceil, "mesh"), "vertices"), Is.Empty);
    }

    [Test]
    public void Build_CeilingHeight_UsesTallestWallSetWallWhenNoRoomWallIdMatchesExportedWall()
    {
        Component a = CreateWall("wall01", "a", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), 2f, 1f);
        Component b = CreateWall("wall02", "b", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f), 4f, 2f);
        Component room = CreateRoom("Room", "Room", "902", Rect(0f, 0f, 1f), WallArray(a, b));
        SetRoomWallIds(room, "stale-1");

        foreach (bool legacy in new[] { false, true })
        {
            object scene = InvokeBuild(legacy, WallArray(a, b), RoomArray(room));

            object ceil = GetFieldValue<object>(GetRoom(scene, 0), "ceil");
            AssertVector(ReadVector(ceil, "position"), new Vector3(0f, 4f, 0f), Tolerance);
        }
    }

    [Test]
    public void Build_CeilingHeight_IgnoresWallSetWhenAnyRoomWallIdMatchesExportedWall()
    {
        Component a = CreateWall("wall01", "a", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f), 2f, 1f);
        Component tallNotExported = CreateWall("wall02", "d", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f), 10f, 5f);
        Component room = CreateRoom("Room", "Room", "902", Rect(0f, 0f, 1f), WallArray(a, tallNotExported));

        object scene = InvokeBuild(false, WallArray(a), RoomArray(room));

        object exportedRoom = GetRoom(scene, 0);
        Assert.That(ToIntList(GetFieldValue<IList>(exportedRoom, "walls")), Is.EqualTo(new[] { 1 }));
        // Wall "a" matches, so the wall set (which holds the 10 high wall) is not consulted.
        AssertVector(ReadVector(GetFieldValue<object>(exportedRoom, "ceil"), "position"), new Vector3(0f, 2f, 0f), Tolerance);
    }

    [Test]
    public void Build_RoomWithoutWalls_PlacesCeilingAtADefaultWallTopAndAppliesPlacementOffset()
    {
        Component room = CreateRoom("Room", "Living", "902", Rect(0f, 0f, 1f));
        GetAssemblyType("Room").GetMethod("SetPlacementOffset").Invoke(room, new object[] { new Vector3(0f, 0.01f, 0f) });
        GetAssemblyType("Room").GetMethod("SetRoomTypeKey").Invoke(room, new object[] { "Kitchen" });
        GetAssemblyType("Room").GetMethod("SetRoomNativeCode").Invoke(room, new object[] { "N-1" });

        object extended = InvokeBuild(false, WallArray(), RoomArray(room));
        object legacy = InvokeBuild(true, WallArray(), RoomArray(room));

        object extendedRoom = GetRoom(extended, 0);
        Assert.That(GetFieldValue<string>(extendedRoom, "roomTypeKey"), Is.EqualTo("Kitchen"));
        Assert.That(GetFieldValue<string>(extendedRoom, "nativeCode"), Is.EqualTo("N-1"));
        AssertVector(ReadVector(extendedRoom, "position"), new Vector3(0f, 0.01f, 0f), Tolerance);
        AssertAngle(ReadVector(extendedRoom, "angle"), Vector3.zero);
        AssertVector(ReadVector(extendedRoom, "scale"), Vector3.one, Tolerance);
        // Floor world y is 0.1 (extended) or 0.01 (legacy), local to the room position; with no walls the
        // ceiling sits where a default wall ends (world 22.01 with no DrawManager in the scene).
        AssertVector(ReadVector(GetFieldValue<object>(extendedRoom, "floor"), "position"), new Vector3(0f, 0.09f, 0f), Tolerance);
        AssertVector(ReadVector(GetFieldValue<object>(extendedRoom, "ceil"), "position"), new Vector3(0f, 22f, 0f), Tolerance);
        object legacyRoom = GetRoom(legacy, 0);
        AssertVector(ReadVector(GetFieldValue<object>(legacyRoom, "floor"), "position"), new Vector3(0f, 0f, 0f), Tolerance);
        AssertVector(ReadVector(GetFieldValue<object>(legacyRoom, "ceil"), "position"), new Vector3(0f, 22f, 0f), Tolerance);
    }

    [Test]
    public void Build_SurfaceMesh_ExtendedUsesRawUvsAndLegacyNormalizesUvsAndFlipsCeilingNormals()
    {
        Component room = CreateRoom("Room", "Living", "902", Rect(0f, 0f, 1f));

        object extended = InvokeBuild(false, WallArray(), RoomArray(room));
        object legacy = InvokeBuild(true, WallArray(), RoomArray(room));

        object extendedFloorMesh = GetFieldValue<object>(GetFieldValue<object>(GetRoom(extended, 0), "floor"), "mesh");
        object extendedCeilMesh = GetFieldValue<object>(GetFieldValue<object>(GetRoom(extended, 0), "ceil"), "mesh");
        object legacyFloorMesh = GetFieldValue<object>(GetFieldValue<object>(GetRoom(legacy, 0), "floor"), "mesh");
        object legacyCeilMesh = GetFieldValue<object>(GetFieldValue<object>(GetRoom(legacy, 0), "ceil"), "mesh");

        IList extendedUvs = GetFieldValue<IList>(extendedFloorMesh, "uvs");
        Assert.That(extendedUvs, Has.Count.EqualTo(4));
        AssertUv(extendedUvs[0], -1f, -1f);
        AssertUv(extendedUvs[1], 1f, -1f);
        AssertUv(extendedUvs[2], 1f, 1f);
        IList legacyUvs = GetFieldValue<IList>(legacyFloorMesh, "uvs");
        AssertUv(legacyUvs[0], 0f, 0f);
        AssertUv(legacyUvs[1], 1f, 0f);
        AssertUv(legacyUvs[2], 1f, 1f);
        AssertUv(legacyUvs[3], 0f, 1f);
        AssertVector(ReadFirstNormal(extendedFloorMesh), Vector3.up, Tolerance);
        AssertVector(ReadFirstNormal(extendedCeilMesh), Vector3.up, Tolerance);
        AssertVector(ReadFirstNormal(legacyFloorMesh), Vector3.up, Tolerance);
        AssertVector(ReadFirstNormal(legacyCeilMesh), Vector3.down, Tolerance);
        Assert.That(AllTrianglesFace(extendedFloorMesh, Vector3.up), Is.True);
        Assert.That(AllTrianglesFace(extendedCeilMesh, Vector3.up), Is.True);
        Assert.That(AllTrianglesFace(legacyFloorMesh, Vector3.up), Is.True);
        Assert.That(AllTrianglesFace(legacyCeilMesh, Vector3.down), Is.True);
    }

    // ---------------------------------------------------------------------------------------------
    // 2. RoomManager.Instance default textures
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void Build_WithRoomManager_BlankWallTextureUsesTrimmedDefaultAndExplicitTextureIsTrimmed()
    {
        InstallRoomManager(string.Empty, " DW ", string.Empty);
        Component blank = CreateWall("wall01", "w1", new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), 3f, 1.5f, 0.2f, null, string.Empty);
        Component padded = CreateWall("wall02", "w2", new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 1f), 3f, 1.5f, 0.2f, null, " W2 ");
        Component whitespace = CreateWall("wall03", "w3", new Vector3(0f, 0f, 2f), new Vector3(1f, 0f, 2f), 3f, 1.5f, 0.2f, null, "   ");

        object scene = InvokeBuild(false, WallArray(blank, padded, whitespace), RoomArray());

        IList walls = GetFieldValue<IList>(scene, "wallData");
        Assert.That(GetFieldValue<string>(walls[0], "texture"), Is.EqualTo("DW"));
        Assert.That(GetFieldValue<string>(walls[1], "texture"), Is.EqualTo("W2"));
        Assert.That(GetFieldValue<string>(walls[2], "texture"), Is.EqualTo("DW"));
    }

    [Test]
    public void Build_WithRoomManager_BlankFloorAndCeilingTexturesUseTrimmedDefaults()
    {
        InstallRoomManager(" DF ", string.Empty, " DC ");
        Component first = CreateRoom("RoomA", "A", "901", Rect(0f, 0f, 1f));
        first.GetType().GetMethod("SetFloorTextureCode").Invoke(first, new object[] { " F1 " });
        Component second = CreateRoom("RoomB", "B", "902", Rect(10f, 0f, 1f));
        second.GetType().GetMethod("SetCeilingTextureCode").Invoke(second, new object[] { " C2 " });

        foreach (bool legacy in new[] { false, true })
        {
            object scene = InvokeBuild(legacy, WallArray(), RoomArray(first, second));

            Assert.That(GetSurfaceTexture(GetRoom(scene, 0), "floor"), Is.EqualTo("F1"));
            Assert.That(GetSurfaceTexture(GetRoom(scene, 0), "ceil"), Is.EqualTo("DC"));
            Assert.That(GetSurfaceTexture(GetRoom(scene, 1), "floor"), Is.EqualTo("DF"));
            Assert.That(GetSurfaceTexture(GetRoom(scene, 1), "ceil"), Is.EqualTo("C2"));
        }
    }

    [Test]
    public void Build_WithRoomManagerWithoutDefaults_BlankTexturesStayEmptyAndExplicitOnesAreTrimmed()
    {
        InstallRoomManager(string.Empty, string.Empty, string.Empty);
        Component room = CreateRoom("RoomA", "A", "901", Rect(0f, 0f, 1f));
        room.GetType().GetMethod("SetFloorTextureCode").Invoke(room, new object[] { " F1 " });

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        Assert.That(GetSurfaceTexture(GetRoom(scene, 0), "floor"), Is.EqualTo("F1"));
        Assert.That(GetSurfaceTexture(GetRoom(scene, 0), "ceil"), Is.EqualTo(string.Empty));
    }

    [Test]
    public void Build_WithoutRoomManager_TexturesAreExportedRawAndBlankStaysEmpty()
    {
        SetRoomManagerInstance(null);
        Component blank = CreateWall("wall01", "w1", new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), 3f, 1.5f, 0.2f, null, string.Empty);
        Component padded = CreateWall("wall02", "w2", new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, 1f), 3f, 1.5f, 0.2f, null, " W2 ");
        Component whitespace = CreateWall("wall03", "w3", new Vector3(0f, 0f, 2f), new Vector3(1f, 0f, 2f), 3f, 1.5f, 0.2f, null, "   ");
        Component room = CreateRoom("RoomA", "A", "901", Rect(10f, 0f, 1f));
        room.GetType().GetMethod("SetFloorTextureCode").Invoke(room, new object[] { " F1 " });

        foreach (bool legacy in new[] { false, true })
        {
            object scene = InvokeBuild(legacy, WallArray(blank, padded, whitespace), RoomArray(room));

            IList walls = GetFieldValue<IList>(scene, "wallData");
            Assert.That(GetFieldValue<string>(walls[0], "texture"), Is.EqualTo(string.Empty));
            Assert.That(GetFieldValue<string>(walls[1], "texture"), Is.EqualTo(" W2 "));
            Assert.That(GetFieldValue<string>(walls[2], "texture"), Is.EqualTo("   "));
            Assert.That(GetSurfaceTexture(GetRoom(scene, 0), "floor"), Is.EqualTo(" F1 "));
            Assert.That(GetSurfaceTexture(GetRoom(scene, 0), "ceil"), Is.EqualTo(string.Empty));
        }
    }

    [Test]
    public void Build_ContainerWallTexture_UsesFirstChildWallWithNonBlankTexture()
    {
        SetRoomManagerInstance(null);
        Component container = CreateContainer("wall01", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, null);
        Component first = CreateWall("SegmentA", "sa", Vector3.zero, new Vector3(2f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform, string.Empty);
        Component second = CreateWall("SegmentB", "sb", new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform, "T2");

        object scene = InvokeBuild(false, WallArray(first, second), RoomArray());

        IList walls = GetFieldValue<IList>(scene, "wallData");
        Assert.That(walls, Has.Count.EqualTo(1));
        Assert.That(GetFieldValue<string>(walls[0], "texture"), Is.EqualTo("T2"));
    }

    // ---------------------------------------------------------------------------------------------
    // 3. Legacy warnings and wall ids
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void CollectLegacyWarnings_ReportsEachRootWithoutPositiveNumericSuffixOnce()
    {
        Component ok = CreateWall("wall07", "w7", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component plain = CreateWall("Plain", "p", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component zero = CreateWall("Wall_0", "z", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component trailingText = CreateWall("wall7_copy", "t", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component container = CreateContainer("Frame", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, null);
        Component childA = CreateWall("SegmentA", "ca", Vector3.zero, new Vector3(2f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        Component childB = CreateWall("SegmentB", "cb", new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        Array walls = Array.CreateInstance(GetAssemblyType("Wall"), 8);
        walls.SetValue(ok, 0);
        walls.SetValue(plain, 1);
        walls.SetValue(null, 2);
        walls.SetValue(zero, 3);
        walls.SetValue(trailingText, 4);
        walls.SetValue(childA, 5);
        walls.SetValue(childB, 6);
        walls.SetValue(plain, 7);

        List<string> warnings = InvokeCollectLegacyWarnings(walls);

        // "Wall_0" has no usable number, and "wall7_copy" repeats the 7 of "wall07", so it is moved to the next free
        // id. A container is reported once under its own name, not once per child segment.
        Assert.That(
            warnings,
            Is.EqualTo(new[]
            {
                FormatLegacyWarning("Plain"),
                FormatLegacyWarning("Wall_0"),
                "Legacy export warning: wall root 'wall7_copy' repeats wall id 7 of an earlier wall, so it was exported as wall id 3.",
                FormatLegacyWarning("Frame"),
            }));
    }

    [Test]
    public void CollectLegacyWarnings_WithNullWallsReturnsEmptyList()
    {
        MethodInfo method = GetAssemblyType("LH.Export.LhSceneExportBuilder").GetMethod("CollectLegacyWarnings", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);

        List<string> warnings = (List<string>)method.Invoke(null, new object[] { null });

        Assert.That(warnings, Is.Empty);
    }

    [Test]
    public void BuildLegacy_ParsesWallIdFromTheDigitsOfTheRootName()
    {
        Component seven = CreateWall("wall07", "w7", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component three = CreateWall("wall03", "w3", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component container = CreateContainer("wall12", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, null);
        Component child = CreateWall("Segment", "c", Vector3.zero, new Vector3(4f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);

        object scene = InvokeBuild(true, WallArray(seven, three, child), RoomArray());

        IList walls = GetFieldValue<IList>(scene, "wallData");
        Assert.That(walls, Has.Count.EqualTo(3));
        Assert.That(GetFieldValue<int>(walls[0], "id"), Is.EqualTo(7));
        Assert.That(GetFieldValue<int>(walls[1], "id"), Is.EqualTo(3));
        Assert.That(GetFieldValue<int>(walls[2], "id"), Is.EqualTo(12));
        Assert.That(GetFieldValue<string>(walls[2], "name"), Is.EqualTo("wall12"));
    }

    [Test]
    public void BuildLegacy_NamesWithoutUsableDigitsGetSequentialIdsThatSkipParsedOnes()
    {
        Component seven = CreateWall("wall07", "w7", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component plain = CreateWall("Plain", "p", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component trailingText = CreateWall("wall5b", "t", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component other = CreateWall("Other", "o", Vector3.zero, new Vector3(1f, 0f, 0f));

        object scene = InvokeBuild(true, WallArray(seven, plain, trailingText, other), RoomArray());

        // "wall5b" keeps the 5 in its name; the others take the lowest free ids.
        Assert.That(ReadWallIds(scene), Is.EqualTo(new[] { 7, 1, 5, 2 }));
    }

    [Test]
    public void BuildLegacy_UnnumberedWallSkipsAnIdTakenByAName()
    {
        Component numbered = CreateWall("wall01", "n", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component plain = CreateWall("Plain", "p", Vector3.zero, new Vector3(1f, 0f, 0f));

        object scene = InvokeBuild(true, WallArray(numbered, plain), RoomArray());

        Assert.That(ReadWallIds(scene), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void Build_ExtendedMode_UsesSequentialWallIdsRegardlessOfNames()
    {
        Component seven = CreateWall("wall07", "w7", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component three = CreateWall("wall03", "w3", Vector3.zero, new Vector3(1f, 0f, 0f));
        Component plain = CreateWall("Plain", "p", Vector3.zero, new Vector3(1f, 0f, 0f));

        object scene = InvokeBuild(false, WallArray(seven, three, plain), RoomArray());

        Assert.That(ReadWallIds(scene), Is.EqualTo(new[] { 1, 2, 3 }));
        IList walls = GetFieldValue<IList>(scene, "wallData");
        Assert.That(GetFieldValue<string>(walls[0], "name"), Is.EqualTo("wall07"));
        Assert.That(GetFieldValue<string>(walls[2], "name"), Is.EqualTo("Plain"));
        Assert.That(GetFieldValue<int>(scene, "version"), Is.EqualTo(1));
    }

    [Test]
    public void Build_SkipsNullWallsAndExportsEachContainerOnce()
    {
        Component container = CreateContainer("wall01", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, null);
        Component childA = CreateWall("SegmentA", "ca", Vector3.zero, new Vector3(2f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        Component childB = CreateWall("SegmentB", "cb", new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        Array walls = Array.CreateInstance(GetAssemblyType("Wall"), 3);
        walls.SetValue(null, 0);
        walls.SetValue(childA, 1);
        walls.SetValue(childB, 2);

        object scene = InvokeBuild(false, walls, RoomArray());

        Assert.That(ReadWallIds(scene), Is.EqualTo(new[] { 1 }));
    }

    // ---------------------------------------------------------------------------------------------
    // 4. Room id and name fallbacks
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void Build_RoomWithCode_IdIsRoomPrefixedCode()
    {
        Component room = CreateRoom("SomeObject", "Kitchen", "902", Rect(0f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        object exportedRoom = GetRoom(scene, 0);
        Assert.That(GetFieldValue<string>(exportedRoom, "id"), Is.EqualTo("room_902"));
        Assert.That(GetFieldValue<string>(exportedRoom, "code"), Is.EqualTo("902"));
        Assert.That(GetFieldValue<string>(exportedRoom, "name"), Is.EqualTo("Kitchen"));
    }

    [Test]
    public void Build_RoomWithoutCode_IdUsesSanitizedObjectNameAndCodeIsEmpty()
    {
        Component room = CreateRoom("My Room-2", "Living", null, Rect(0f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        object exportedRoom = GetRoom(scene, 0);
        Assert.That(GetFieldValue<string>(exportedRoom, "id"), Is.EqualTo("room_my_room_2"));
        Assert.That(GetFieldValue<string>(exportedRoom, "code"), Is.EqualTo(string.Empty));
        Assert.That(GetFieldValue<string>(exportedRoom, "name"), Is.EqualTo("Living"));
    }

    [Test]
    public void Build_RoomObjectNameWithOnlySymbols_IdIsRoomItemAndSeparatorsAreCollapsedAndTrimmed()
    {
        Component symbols = CreateRoom("---", "A", null, Rect(0f, 0f, 1f));
        Component spaced = CreateRoom("  Ab  c!!", "B", null, Rect(10f, 0f, 1f));

        object scene = InvokeBuild(false, WallArray(), RoomArray(symbols, spaced));

        Assert.That(GetFieldValue<string>(GetRoom(scene, 0), "id"), Is.EqualTo("room_item"));
        Assert.That(GetFieldValue<string>(GetRoom(scene, 1), "id"), Is.EqualTo("room_ab_c"));
    }

    [Test]
    public void Build_RoomWithBlankOrWhitespaceName_FallsBackToGameObjectName()
    {
        Component blank = CreateRoom("Guest Room", string.Empty, "901", Rect(0f, 0f, 1f));
        Component whitespace = CreateRoom("Study", "   ", "902", Rect(10f, 0f, 1f));

        foreach (bool legacy in new[] { false, true })
        {
            object scene = InvokeBuild(legacy, WallArray(), RoomArray(blank, whitespace));

            Assert.That(GetFieldValue<string>(GetRoom(scene, 0), "name"), Is.EqualTo("Guest Room"));
            Assert.That(GetFieldValue<string>(GetRoom(scene, 1), "name"), Is.EqualTo("Study"));
        }
    }

    // ---------------------------------------------------------------------------------------------
    // 5. Extended furniture
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void Build_Furniture_InRotatedScaledRoom_ExportsTransformRelativeToRoomObject()
    {
        Component room = CreateRoom("Kitchen", "Kitchen", "902", Rect(0f, 0f, 2f));
        room.transform.SetPositionAndRotation(new Vector3(10f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
        room.transform.localScale = new Vector3(2f, 2f, 2f);
        CreateFurniture(
            "Sofa A",
            new Vector3(1f, 0.5f, 1f),
            Quaternion.Euler(0f, 120f, 0f),
            new Vector3(1.5f, 2f, 0.5f),
            room,
            "901",
            true,
            null);

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        IList furnish = GetFieldValue<IList>(GetRoom(scene, 0), "furnish");
        Assert.That(furnish, Has.Count.EqualTo(1));
        object furniture = furnish[0];
        Assert.That(GetFieldValue<string>(furniture, "name"), Is.EqualTo("Sofa A"));
        Assert.That(GetFieldValue<string>(furniture, "code"), Is.EqualTo("S001"));
        Assert.That(GetFieldValue<string>(furniture, "nativeCode"), Is.EqualTo("S001_NATIVE"));
        // InverseTransformPoint divides by the room scale: Inverse(rot 90) * ((1,0.5,1) - (10,0,5)) / 2.
        AssertVector(ReadVector(furniture, "position"), new Vector3(2f, 0.25f, -4.5f), TransformTolerance);
        // Relative rotation is Inverse(room.rotation) * furniture.rotation = 30 degrees about y.
        AssertAngle(ReadVector(furniture, "angle"), new Vector3(0f, 30f, 0f));
        // The scale is the furniture's own localScale; it is not divided by the room scale.
        AssertVector(ReadVector(furniture, "scale"), new Vector3(1.5f, 2f, 0.5f), TransformTolerance);
        IList defects = GetFieldValue<IList>(furniture, "defects");
        Assert.That(defects, Has.Count.EqualTo(1));
        Assert.That(GetFieldValue<string>(defects[0], "mntnCd"), Is.EqualTo("902"));
        Assert.That(GetFieldValue<string>(defects[0], "locCd"), Is.EqualTo("2"));
        Assert.That(GetFieldValue<string>(defects[0], "mtrlCd"), Is.EqualTo("080"));
    }

    [Test]
    public void BuildLegacy_Furniture_UsesTheSameRelativeTransformWithoutNameAndNativeCode()
    {
        Component room = CreateRoom("Kitchen", "Kitchen", "902", Rect(0f, 0f, 2f));
        room.transform.SetPositionAndRotation(new Vector3(10f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
        room.transform.localScale = new Vector3(2f, 2f, 2f);
        CreateFurniture("Sofa A", new Vector3(1f, 0.5f, 1f), Quaternion.Euler(0f, 120f, 0f), Vector3.one, room, "901", true, null);

        object scene = InvokeBuild(true, WallArray(), RoomArray(room));

        IList furnish = GetFieldValue<IList>(GetRoom(scene, 0), "furnish");
        Assert.That(furnish, Has.Count.EqualTo(1));
        object furniture = furnish[0];
        Assert.That(furniture.GetType().GetField("name"), Is.Null);
        Assert.That(furniture.GetType().GetField("nativeCode"), Is.Null);
        Assert.That(GetFieldValue<string>(furniture, "code"), Is.EqualTo("S001"));
        AssertVector(ReadVector(furniture, "position"), new Vector3(2f, 0.25f, -4.5f), TransformTolerance);
        AssertAngle(ReadVector(furniture, "angle"), new Vector3(0f, 30f, 0f));
        Assert.That(GetFieldValue<string>(GetFieldValue<IList>(furniture, "defects")[0], "mntnCd"), Is.EqualTo("902"));
    }

    [Test]
    public void Build_Furniture_OutsideEveryRoomIsAbsentEvenWhenItsCurrentRoomIsSet()
    {
        Component room = CreateRoom("Kitchen", "Kitchen", "902", Rect(0f, 0f, 2f));
        CreateFurniture("Outside", new Vector3(10f, 0f, 10f), Quaternion.identity, Vector3.one, room, "901", true, null);

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        Assert.That(GetFieldValue<IList>(GetRoom(scene, 0), "furnish"), Is.Empty);
    }

    [Test]
    public void Build_Furniture_NotPlacedIsAbsentEvenInsideTheRoom()
    {
        Component room = CreateRoom("Kitchen", "Kitchen", "902", Rect(0f, 0f, 2f));
        CreateFurniture("Unplaced", Vector3.zero, Quaternion.identity, Vector3.one, room, "901", false, null);
        CreateFurniture("Placed", new Vector3(0.5f, 0f, 0f), Quaternion.identity, Vector3.one, room, "901", true, null);

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        IList furnish = GetFieldValue<IList>(GetRoom(scene, 0), "furnish");
        Assert.That(furnish, Has.Count.EqualTo(1));
        Assert.That(GetFieldValue<string>(furnish[0], "name"), Is.EqualTo("Placed"));
    }

    [Test]
    public void Build_Furniture_TwoInOneRoomFollowSiblingOrderNotNameOrder()
    {
        Component room = CreateRoom("Kitchen", "Kitchen", "902", Rect(0f, 0f, 2f));
        GameObject furnitureRoot = Track(new GameObject("FurnitureRoot"));
        CreateFurniture("Chair A", Vector3.zero, Quaternion.identity, Vector3.one, room, "901", true, furnitureRoot.transform);
        CreateFurniture("Chair B", new Vector3(0.5f, 0f, 0f), Quaternion.identity, Vector3.one, room, "901", true, furnitureRoot.transform);
        Component last = CreateFurniture("Chair C", new Vector3(-0.5f, 0f, 0f), Quaternion.identity, Vector3.one, room, "901", true, furnitureRoot.transform);
        last.transform.SetSiblingIndex(0);

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        IList furnish = GetFieldValue<IList>(GetRoom(scene, 0), "furnish");
        Assert.That(furnish, Has.Count.EqualTo(3));
        Assert.That(GetFieldValue<string>(furnish[0], "name"), Is.EqualTo("Chair C"));
        Assert.That(GetFieldValue<string>(furnish[1], "name"), Is.EqualTo("Chair A"));
        Assert.That(GetFieldValue<string>(furnish[2], "name"), Is.EqualTo("Chair B"));
    }

    [Test]
    public void Build_Furniture_InRoomWithoutCodeKeepsStoredDefectRoomCode()
    {
        Component room = CreateRoom("Kitchen", "Kitchen", null, Rect(0f, 0f, 2f));
        CreateFurniture("Sofa", Vector3.zero, Quaternion.identity, Vector3.one, room, "901", true, null);

        object scene = InvokeBuild(false, WallArray(), RoomArray(room));

        object furniture = GetFieldValue<IList>(GetRoom(scene, 0), "furnish")[0];
        Assert.That(GetFieldValue<string>(GetFieldValue<IList>(furniture, "defects")[0], "mntnCd"), Is.EqualTo("901"));
    }

    // ---------------------------------------------------------------------------------------------
    // 6. Door and window export fields
    // ---------------------------------------------------------------------------------------------

    // The catalog values below come from Assets/Resources/OpeningTypeCatalog.asset (keys E003, F001, B001, W001).

    [Test]
    public void Build_Door_CatalogHitWithParametricModel_ExportsProfileSizeKindPolicyAndSelectable()
    {
        object scene = BuildContainerScene(false, new OpeningSpec { doorKey = "E003", center = 2f });

        object door = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "door"), "door");
        Assert.That(GetFieldValue<bool>(door, "isExist"), Is.True);
        Assert.That(GetFieldValue<string>(door, "code"), Is.EqualTo("E003"));
        Assert.That(GetFieldValue<string>(door, "parametricProfileKey"), Is.EqualTo("SINGLE_ENTRANCE_DOOR_V1"));
        AssertVector(ReadVector(door, "authoredSize"), new Vector3(9.5f, 21f, 1f), Tolerance);
        Assert.That(GetFieldValue<string>(door, "modelLayoutKind"), Is.EqualTo("DoorLike"));
        Assert.That(GetFieldValue<string>(door, "collisionPolicy"), Is.EqualTo("BlockCharacter"));
        Assert.That(GetFieldValue<bool>(door, "selectable"), Is.True);
    }

    [Test]
    public void Build_Door_CatalogHitWithoutParametricModel_ExportsEmptyProfileAndZeroAuthoredSize()
    {
        object scene = BuildContainerScene(false, new OpeningSpec { doorKey = "F001", center = 2f });

        object door = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "door"), "door");
        Assert.That(GetFieldValue<string>(door, "code"), Is.EqualTo("F001"));
        Assert.That(GetFieldValue<string>(door, "parametricProfileKey"), Is.EqualTo(string.Empty));
        AssertVector(ReadVector(door, "authoredSize"), Vector3.zero, Tolerance);
        Assert.That(GetFieldValue<string>(door, "modelLayoutKind"), Is.EqualTo("DoorLike"));
        Assert.That(GetFieldValue<string>(door, "collisionPolicy"), Is.EqualTo("PassThrough"));
        Assert.That(GetFieldValue<bool>(door, "selectable"), Is.True);
    }

    [Test]
    public void Build_Window_CatalogHitWithParametricModel_ExportsProfileSizeKindAndPolicy()
    {
        object scene = BuildContainerScene(false, new OpeningSpec { typeName = "Window", windowKey = "B001", center = 2f });

        object window = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "window"), "window");
        Assert.That(GetFieldValue<bool>(window, "isExist"), Is.True);
        Assert.That(GetFieldValue<string>(window, "code"), Is.EqualTo("B001"));
        Assert.That(GetFieldValue<string>(window, "parametricProfileKey"), Is.EqualTo("BALCONY_RAILING_WINDOW_V1"));
        AssertVector(ReadVector(window, "authoredSize"), new Vector3(18f, 21f, 1.4f), Tolerance);
        Assert.That(GetFieldValue<string>(window, "modelLayoutKind"), Is.EqualTo("BalconyLike"));
        Assert.That(GetFieldValue<string>(window, "collisionPolicy"), Is.EqualTo("BlockCharacter"));
        Assert.That(GetFieldValue<bool>(window, "selectable"), Is.True);
    }

    [Test]
    public void Build_Window_CatalogHitWithoutParametricModel_ExportsEmptyProfileAndWindowLikeKind()
    {
        object scene = BuildContainerScene(false, new OpeningSpec { typeName = "Window", windowKey = "W001", center = 2f });

        object window = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "window"), "window");
        Assert.That(GetFieldValue<string>(window, "code"), Is.EqualTo("W001"));
        Assert.That(GetFieldValue<string>(window, "parametricProfileKey"), Is.EqualTo(string.Empty));
        AssertVector(ReadVector(window, "authoredSize"), Vector3.zero, Tolerance);
        Assert.That(GetFieldValue<string>(window, "modelLayoutKind"), Is.EqualTo("WindowLike"));
        Assert.That(GetFieldValue<string>(window, "collisionPolicy"), Is.EqualTo("BlockCharacter"));
    }

    [Test]
    public void Build_DoorAndWindow_CatalogMissExportsKeyAndDefaults()
    {
        object scene = BuildContainerScene(
            false,
            new OpeningSpec { doorKey = "UNKNOWN_DOOR", center = 1f },
            new OpeningSpec { typeName = "Window", windowKey = "UNKNOWN_WIN", center = 3f });

        IList segments = GetSegments(scene);
        Assert.That(segments, Has.Count.EqualTo(5));
        object door = GetFieldValue<object>(FindSegmentWith(segments, "door"), "door");
        object window = GetFieldValue<object>(FindSegmentWith(segments, "window"), "window");
        Assert.That(GetFieldValue<string>(door, "code"), Is.EqualTo("UNKNOWN_DOOR"));
        Assert.That(GetFieldValue<string>(window, "code"), Is.EqualTo("UNKNOWN_WIN"));
        foreach (object opening in new[] { door, window })
        {
            Assert.That(GetFieldValue<string>(opening, "parametricProfileKey"), Is.EqualTo(string.Empty));
            AssertVector(ReadVector(opening, "authoredSize"), Vector3.zero, Tolerance);
            Assert.That(GetFieldValue<string>(opening, "modelLayoutKind"), Is.EqualTo("Auto"));
            Assert.That(GetFieldValue<string>(opening, "collisionPolicy"), Is.EqualTo("Auto"));
            Assert.That(GetFieldValue<bool>(opening, "selectable"), Is.True);
        }
    }

    [Test]
    public void Build_Door_KeyThatOnlyExistsAsWindowCatalogEntryIsACatalogMiss()
    {
        // W001 is a window entry; the catalog match also requires the opening type, so a door keyed W001 misses.
        object scene = BuildContainerScene(false, new OpeningSpec { doorKey = "W001", center = 2f });

        object door = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "door"), "door");
        Assert.That(GetFieldValue<string>(door, "code"), Is.EqualTo("W001"));
        Assert.That(GetFieldValue<string>(door, "modelLayoutKind"), Is.EqualTo("Auto"));
        Assert.That(GetFieldValue<string>(door, "collisionPolicy"), Is.EqualTo("Auto"));
    }

    [Test]
    public void Build_DoorWithBlankKey_ExtendedCodeIsDoorAndLegacyCodeIsPass()
    {
        object extended = BuildContainerScene(false, new OpeningSpec { center = 2f });
        object legacy = BuildContainerScene(true, new OpeningSpec { center = 2f });

        object extendedDoor = GetFieldValue<object>(FindSegmentWith(GetSegments(extended), "door"), "door");
        object legacyDoor = GetFieldValue<object>(FindSegmentWith(GetSegments(legacy), "door"), "door");
        Assert.That(GetFieldValue<string>(extendedDoor, "code"), Is.EqualTo("Door"));
        Assert.That(GetFieldValue<string>(legacyDoor, "code"), Is.EqualTo("Pass"));
        foreach (object door in new[] { extendedDoor, legacyDoor })
        {
            Assert.That(GetFieldValue<string>(door, "parametricProfileKey"), Is.EqualTo(string.Empty));
            Assert.That(GetFieldValue<string>(door, "modelLayoutKind"), Is.EqualTo("Auto"));
            Assert.That(GetFieldValue<string>(door, "collisionPolicy"), Is.EqualTo("Auto"));
            Assert.That(GetFieldValue<bool>(door, "selectable"), Is.True);
        }
    }

    [Test]
    public void Build_Window_BlankWindowOrKoreanWindowKeyIsExportedAsPresetCodeW001()
    {
        string koreanWindow = new string(new[] { (char)0xCC3D, (char)0xBB38 });
        string[] keys = { string.Empty, "Window", koreanWindow, "X999" };
        string[] expectedCodes = { "W001", "W001", "W001", "X999" };

        for (int i = 0; i < keys.Length; i++)
        {
            foreach (bool legacy in new[] { false, true })
            {
                object scene = BuildContainerScene(legacy, new OpeningSpec { typeName = "Window", windowKey = keys[i], center = 2f });

                object window = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "window"), "window");
                Assert.That(GetFieldValue<string>(window, "code"), Is.EqualTo(expectedCodes[i]), $"key #{i}, legacy={legacy}");
            }
        }
    }

    [Test]
    public void Build_Door_ExtendedTransformIsRelativeToWallRootAndDividedByWallScale()
    {
        // Wall root: position (2,1.5,0), identity rotation, scale (length 4, height 3, thickness 0.2).
        object scene = BuildContainerScene(
            false,
            new OpeningSpec
            {
                center = 3f,
                width = 1f,
                height = 2.1f,
                depth = 0.1f,
                bottomY = 0.25f,
                worldPosition = new Vector3(3f, 1f, 0.1f),
            });

        object door = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "door"), "door");
        AssertVector(ReadVector(door, "position"), new Vector3(0.25f, -0.5f / 3f, 0.5f), TransformTolerance);
        AssertAngle(ReadVector(door, "angle"), Vector3.zero);
        AssertVector(ReadVector(door, "scale"), new Vector3(0.25f, 1f / 3f, 5f), TransformTolerance);
        Assert.That(GetFieldValue<float>(door, "width"), Is.EqualTo(1f).Within(Tolerance));
        Assert.That(GetFieldValue<float>(door, "height"), Is.EqualTo(2.1f).Within(Tolerance));
        Assert.That(GetFieldValue<float>(door, "depth"), Is.EqualTo(0.1f).Within(Tolerance));
        Assert.That(GetFieldValue<float>(door, "bottomY"), Is.EqualTo(0.25f).Within(Tolerance));
    }

    [Test]
    public void BuildLegacy_Door_UsesIdentityTransformUnderItsSegment()
    {
        object scene = BuildContainerScene(
            true,
            new OpeningSpec { center = 3f, worldPosition = new Vector3(3f, 1f, 0.1f) });

        object door = GetFieldValue<object>(FindSegmentWith(GetSegments(scene), "door"), "door");
        AssertVector(ReadVector(door, "position"), Vector3.zero, Tolerance);
        AssertAngle(ReadVector(door, "angle"), Vector3.zero);
        AssertVector(ReadVector(door, "scale"), Vector3.one, Tolerance);
    }

    // ---------------------------------------------------------------------------------------------
    // 7. Container segmentation
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void Build_ContainerWithoutOpenings_ExportsOneSolidSegmentForExtendedAndLegacy()
    {
        object extended = BuildContainerScene(false);
        object legacy = BuildContainerScene(true);

        IList extendedSegments = GetSegments(extended);
        Assert.That(extendedSegments, Has.Count.EqualTo(1));
        AssertSegment(extendedSegments[0], false, 0f, 1f, 1f);
        Assert.That(GetFieldValue<object>(extendedSegments[0], "door"), Is.Null);
        Assert.That(GetFieldValue<object>(extendedSegments[0], "window"), Is.Null);
        // Legacy ratios are fractions of the wall length, so a solid wall is one whole segment.
        IList legacySegments = GetSegments(legacy);
        Assert.That(legacySegments, Has.Count.EqualTo(1));
        AssertSegment(legacySegments[0], false, 0f, 1f, 1f);
    }

    [Test]
    public void Build_ContainerWallRoot_ExportsCenterRotationAndLengthHeightThicknessScale()
    {
        object scene = BuildContainerScene(false);

        object wall = GetFieldValue<IList>(scene, "wallData")[0];
        Assert.That(GetFieldValue<string>(wall, "name"), Is.EqualTo("wall01"));
        Assert.That(GetFieldValue<int>(wall, "id"), Is.EqualTo(1));
        AssertVector(ReadVector(wall, "position"), new Vector3(2f, 1.5f, 0f), Tolerance);
        AssertAngle(ReadVector(wall, "angle"), Vector3.zero);
        AssertVector(ReadVector(wall, "scale"), new Vector3(4f, 3f, 0.2f), Tolerance);
    }

    [Test]
    public void Build_StandaloneWall_ExportsRootTransformFromWallDataAndOneIdentitySegment()
    {
        Component wall = CreateWall("wall01", "w", new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 4f), 2.4f, 1.2f, 0.3f);

        object scene = InvokeBuild(false, WallArray(wall), RoomArray());

        object exported = GetFieldValue<IList>(scene, "wallData")[0];
        AssertVector(ReadVector(exported, "position"), new Vector3(0f, 1.2f, 2f), Tolerance);
        // FromToRotation(right, forward) is a quarter turn about y that is not a roll: 270 degrees.
        AssertAngle(ReadVector(exported, "angle"), new Vector3(0f, 270f, 0f));
        AssertVector(ReadVector(exported, "scale"), new Vector3(4f, 2.4f, 0.3f), Tolerance);
        IList segments = GetFieldValue<IList>(exported, "segments");
        Assert.That(segments, Has.Count.EqualTo(1));
        AssertVector(ReadVector(segments[0], "position"), Vector3.zero, Tolerance);
        AssertAngle(ReadVector(segments[0], "angle"), Vector3.zero);
        AssertVector(ReadVector(segments[0], "scale"), Vector3.one, Tolerance);
        Assert.That(GetFieldValue<bool>(segments[0], "hasInterior"), Is.False);
    }

    [Test]
    public void Build_OpeningAtWallStart_HasNoZeroLengthLeadingSegmentForExtendedAndLegacy()
    {
        // Opening spans 0..1 exactly, so the leading solid segment has length 0 and is dropped.
        OpeningSpec spec = new OpeningSpec { center = 0.5f, width = 1f, depth = 0.1f };
        object extended = BuildContainerScene(false, spec);
        object legacy = BuildContainerScene(true, spec);

        IList extendedSegments = GetSegments(extended);
        Assert.That(extendedSegments, Has.Count.EqualTo(2));
        AssertSegment(extendedSegments[0], true, (0.5f - 2f) / 4f, 0.25f, 1f);
        AssertSegment(extendedSegments[1], false, (2.5f - 2f) / 4f, 0.75f, 1f);
        IList legacySegments = GetSegments(legacy);
        Assert.That(legacySegments, Has.Count.EqualTo(2));
        // Legacy: position.x = (mid - length / 2) / length, scale.x = segmentLength / length, scale.z = depth / thickness.
        AssertSegment(legacySegments[0], true, -1.5f / 4f, 1f / 4f, 0.5f);
        AssertSegment(legacySegments[1], false, 0.5f / 4f, 3f / 4f, 1f);
    }

    [Test]
    public void Build_OverlappingOpenings_SegmentsAdvanceByMaxDistanceAndOverlapEachOther()
    {
        // Door A spans 0.5..1.5 and window B spans 1.0..2.0. B is created first to show the sort by center.
        OpeningSpec windowB = new OpeningSpec { typeName = "Window", windowKey = "X999", center = 1.5f, width = 1f, depth = 0.1f };
        OpeningSpec doorA = new OpeningSpec { center = 1f, width = 1f, depth = 0.1f };
        object extended = BuildContainerScene(false, windowB, doorA);
        object legacy = BuildContainerScene(true, windowB, doorA);

        // Solid 0..0.5, A 0.5..1.5, B 1.0..2.0, solid 2.0..4.0. The solid piece between max(1.5) and B's start (1.0)
        // has negative length and is dropped; the exported opening segments overlap in 1.0..1.5.
        IList segments = GetSegments(extended);
        Assert.That(segments, Has.Count.EqualTo(4));
        AssertSegment(segments[0], false, (0.25f - 2f) / 4f, 0.125f, 1f);
        AssertSegment(segments[1], true, (1f - 2f) / 4f, 0.25f, 1f);
        AssertSegment(segments[2], true, (1.5f - 2f) / 4f, 0.25f, 1f);
        AssertSegment(segments[3], false, (3f - 2f) / 4f, 0.5f, 1f);
        Assert.That(GetFieldValue<object>(segments[1], "door"), Is.Not.Null);
        Assert.That(GetFieldValue<object>(segments[1], "window"), Is.Null);
        Assert.That(GetFieldValue<object>(segments[2], "window"), Is.Not.Null);
        Assert.That(GetFieldValue<object>(segments[2], "door"), Is.Null);
        IList legacySegments = GetSegments(legacy);
        Assert.That(legacySegments, Has.Count.EqualTo(4));
        AssertSegment(legacySegments[0], false, -1.75f / 4f, 0.5f / 4f, 1f);
        AssertSegment(legacySegments[1], true, -1f / 4f, 1f / 4f, 0.5f);
        AssertSegment(legacySegments[2], true, -0.5f / 4f, 1f / 4f, 0.5f);
        AssertSegment(legacySegments[3], false, 1f / 4f, 2f / 4f, 1f);
    }

    [Test]
    public void Build_OpeningPastWallEnd_IsClampedAndLeavesNoTrailingSegment()
    {
        object scene = BuildContainerScene(false, new OpeningSpec { center = 3.5f, width = 2f });

        // Opening 2.5..5.5 is clamped to 2.5..4, so only solid 0..2.5 and the opening remain.
        IList segments = GetSegments(scene);
        Assert.That(segments, Has.Count.EqualTo(2));
        AssertSegment(segments[0], false, (1.25f - 2f) / 4f, 0.625f, 1f);
        AssertSegment(segments[1], true, (3.25f - 2f) / 4f, 0.375f, 1f);
    }

    // ---------------------------------------------------------------------------------------------
    // 8. Persistent wall ids
    // ---------------------------------------------------------------------------------------------

    [Test]
    public void Build_RoomWallIdMatchingContainerPersistentId_MapsToContainerExportIdAndUsesFirstChildForCeiling()
    {
        Component container = CreateContainer("wall01", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, "persist-1");
        Component segmentA = CreateWall("SegmentA", "seg-a", Vector3.zero, new Vector3(2f, 0f, 0f), 4f, 2f, 0.2f, container.transform);
        Component segmentB = CreateWall("SegmentB", "seg-b", new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        Component other = CreateWall("wall02", "other-id", new Vector3(0f, 0f, 2f), new Vector3(4f, 0f, 2f), 2f, 1f);
        Component roomAll = CreateRoom("RoomAll", "All", "901", Rect(0f, 0f, 1f));
        SetRoomWallIds(roomAll, "other-id", "persist-1", "seg-a", "seg-b");
        Component roomPersistentOnly = CreateRoom("RoomPersistent", "Persistent", "902", Rect(10f, 0f, 1f));
        SetRoomWallIds(roomPersistentOnly, "persist-1");

        object scene = InvokeBuild(false, WallArray(segmentA, segmentB, other), RoomArray(roomAll, roomPersistentOnly));

        // Export ids: container 1, other 2. The container's persistent id and both child ids map to 1 and are
        // de-duplicated; order follows the room's id order.
        Assert.That(ReadWallIds(scene), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(ToIntList(GetFieldValue<IList>(GetRoom(scene, 0), "walls")), Is.EqualTo(new[] { 2, 1 }));
        Assert.That(ToIntList(GetFieldValue<IList>(GetRoom(scene, 1), "walls")), Is.EqualTo(new[] { 1 }));
        // The persistent id carries the first child's WallData (top 4), not the container's own top (3) or
        // the second child's (3).
        AssertVector(ReadVector(GetFieldValue<object>(GetRoom(scene, 1), "ceil"), "position"), new Vector3(0f, 4f, 0f), Tolerance);
    }

    [Test]
    public void Build_RoomWallIdOfContainerWhoseChildrenAreTooShort_IsNotReferenced()
    {
        Component container = CreateContainer("wall01", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, "p-tiny");
        Component tiny = CreateWall("Segment", "tiny-seg", Vector3.zero, new Vector3(0.01f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        Component room = CreateRoom("Room", "Room", "902", Rect(0f, 0f, 1f));
        SetRoomWallIds(room, "p-tiny");

        object scene = InvokeBuild(false, WallArray(tiny), RoomArray(room));

        Assert.That(ReadWallIds(scene), Is.EqualTo(new[] { 1 }));
        object exportedRoom = GetRoom(scene, 0);
        Assert.That(GetFieldValue<IList>(exportedRoom, "walls"), Is.Empty);
        // No wall data was registered for the id, so the ceiling sits where a default wall ends (22.01 above the
        // room's floor, with no DrawManager in the scene).
        AssertVector(ReadVector(GetFieldValue<object>(exportedRoom, "ceil"), "position"), new Vector3(0f, 22.01f, 0f), Tolerance);
    }

    // ---------------------------------------------------------------------------------------------
    // Scene builders
    // ---------------------------------------------------------------------------------------------

    private GameObject Track(GameObject gameObject)
    {
        createdObjects.Add(gameObject);
        return gameObject;
    }

    private Component CreateWall(
        string name,
        string id,
        Vector3 start,
        Vector3 end,
        float height = 3f,
        float centerY = 1.5f,
        float thickness = 0.2f,
        Transform parent = null,
        string textureCode = null)
    {
        Type wallType = GetAssemblyType("Wall");
        Type wallDataType = GetAssemblyType("WallData");
        GameObject wallObject = Track(new GameObject(name));
        if (parent != null)
        {
            wallObject.transform.SetParent(parent, false);
        }

        Component wall = wallObject.AddComponent(wallType);
        object wallData = Activator.CreateInstance(wallDataType, start, end, thickness, height, centerY);
        wallDataType.GetProperty("id", BindingFlags.Public | BindingFlags.Instance).SetValue(wallData, id);
        if (textureCode != null)
        {
            wallDataType.GetProperty("TextureCode", BindingFlags.Public | BindingFlags.Instance).SetValue(wallData, textureCode);
        }

        wallType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance).Invoke(wall, new object[] { wallData });
        return wall;
    }

    private Component CreateContainer(
        string name,
        Vector3 start,
        Vector3 end,
        float thickness,
        float height,
        float centerY,
        string persistentWallId)
    {
        Type containerType = GetAssemblyType("WallOpeningContainer");
        GameObject containerObject = Track(new GameObject(name));
        Component container = containerObject.AddComponent(containerType);
        containerType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance).Invoke(
            container,
            new object[]
            {
                start,
                end,
                thickness,
                height,
                centerY,
                Activator.CreateInstance(GetAssemblyType("WallVisualState")),
                0,
                0,
                false,
                false,
                false,
                false,
            });
        if (persistentWallId != null)
        {
            containerType.GetMethod("SetPersistentWallId", BindingFlags.Public | BindingFlags.Instance)
                .Invoke(container, new object[] { persistentWallId });
        }

        return container;
    }

    private Component CreateOpening(Component container, OpeningSpec spec)
    {
        Type openingType = GetAssemblyType("WallOpening");
        GameObject openingObject = Track(new GameObject("Opening"));
        openingObject.transform.SetParent(container.transform, false);
        if (spec.worldPosition.HasValue)
        {
            openingObject.transform.position = spec.worldPosition.Value;
        }

        Component opening = openingObject.AddComponent(openingType);
        openingType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance).Invoke(
            opening,
            new object[]
            {
                null,
                container,
                Enum.Parse(GetAssemblyType("OpeningPlacementType"), spec.typeName),
                spec.doorKey,
                spec.windowKey,
                false,
                false,
                spec.center,
                spec.width,
                spec.height,
                spec.depth,
                spec.bottomY,
            });
        return opening;
    }

    // One container from (0,0,0) to (4,0,0): thickness 0.2, height 3, centerY 1.5, with one child wall.
    private object BuildContainerScene(bool legacy, params OpeningSpec[] specs)
    {
        Component container = CreateContainer("wall01", Vector3.zero, new Vector3(4f, 0f, 0f), 0.2f, 3f, 1.5f, null);
        Component segment = CreateWall("Segment", "seg", Vector3.zero, new Vector3(4f, 0f, 0f), 3f, 1.5f, 0.2f, container.transform);
        for (int i = 0; i < specs.Length; i++)
        {
            CreateOpening(container, specs[i]);
        }

        return InvokeBuild(legacy, WallArray(segment), RoomArray());
    }

    private Component CreateRoom(string objectName, string roomName, string roomCode, List<Vector3> boundary)
    {
        return CreateRoom(objectName, roomName, roomCode, boundary, null, null);
    }

    private Component CreateRoom(
        string objectName,
        string roomName,
        string roomCode,
        List<Vector3> boundary,
        Array wallSetWalls,
        List<Vector3> geometryVertices)
    {
        Type roomType = GetAssemblyType("Room");
        GameObject roomObject = Track(new GameObject(objectName));
        Component room = roomObject.AddComponent(roomType);
        object wallSet = CreateWallSet(wallSetWalls);
        object geometry = GetAssemblyType("PolygonUtility")
            .GetMethod("CalculateGeometry", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { geometryVertices ?? boundary });
        roomType.GetMethod(
                "Initialize",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { wallSet.GetType(), geometry.GetType(), typeof(IReadOnlyList<Vector3>), typeof(bool) },
                null)
            .Invoke(room, new object[] { wallSet, geometry, boundary, true });
        if (roomName != null)
        {
            roomType.GetMethod("SetRoomName", BindingFlags.Public | BindingFlags.Instance).Invoke(room, new object[] { roomName });
        }

        if (roomCode != null)
        {
            roomType.GetMethod("SetRoomCode", BindingFlags.Public | BindingFlags.Instance).Invoke(room, new object[] { roomCode });
        }

        return room;
    }

    private Component CreateRoom(string objectName, string roomName, string roomCode, List<Vector3> boundary, Array wallSetWalls)
    {
        return CreateRoom(objectName, roomName, roomCode, boundary, wallSetWalls, null);
    }

    private static object CreateWallSet(Array walls)
    {
        Type wallType = GetAssemblyType("Wall");
        Type wallSetType = typeof(HashSet<>).MakeGenericType(wallType);
        object wallSet = Activator.CreateInstance(wallSetType);
        if (walls != null)
        {
            MethodInfo addMethod = wallSetType.GetMethod("Add", BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < walls.Length; i++)
            {
                addMethod.Invoke(wallSet, new[] { walls.GetValue(i) });
            }
        }

        return wallSet;
    }

    private static void SetRoomWallIds(Component room, params string[] ids)
    {
        object roomData = room.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.Instance).GetValue(room);
        roomData.GetType().GetMethod("SetWallIds", BindingFlags.Public | BindingFlags.Instance)
            .Invoke(roomData, new object[] { ids });
    }

    private Component CreateFurniture(
        string name,
        Vector3 position,
        Quaternion rotation,
        Vector3 scale,
        Component currentRoom,
        string mntnCd,
        bool placed,
        Transform parent)
    {
        GameObject furnitureObject = Track(new GameObject(name));
        if (parent != null)
        {
            furnitureObject.transform.SetParent(parent, false);
        }

        furnitureObject.transform.position = position;
        furnitureObject.transform.rotation = rotation;
        furnitureObject.transform.localScale = scale;
        Type instanceType = GetAssemblyType("FurnitureInstance");
        Type itemType = GetAssemblyType("FurnitureCatalogItem");
        Type defectType = GetAssemblyType("FurnitureDefectCatalogEntry");
        Component instance = furnitureObject.AddComponent(instanceType);
        object item = Activator.CreateInstance(itemType);
        SetFieldValue(item, "code", "S001_INTERNAL");
        SetFieldValue(item, "exportCode", "S001");
        SetFieldValue(item, "nativeCode", "S001_NATIVE");
        SetFieldValue(item, "boundsSize", Vector3.one * 0.25f);
        if (mntnCd != null)
        {
            object defect = Activator.CreateInstance(defectType);
            SetFieldValue(defect, "mntnCd", mntnCd);
            SetFieldValue(defect, "locCd", "2");
            SetFieldValue(defect, "mtrlCd", "080");
            GetFieldValue<IList>(item, "defects").Add(defect);
        }

        instanceType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance).Invoke(instance, new[] { item });
        instanceType.GetMethod("SetCurrentRoom", BindingFlags.Public | BindingFlags.Instance).Invoke(instance, new object[] { currentRoom });
        instanceType.GetMethod("SetPlaced", BindingFlags.Public | BindingFlags.Instance).Invoke(instance, new object[] { placed });
        return instance;
    }

    private Component InstallRoomManager(string floorDefault, string wallDefault, string ceilingDefault)
    {
        Type managerType = GetAssemblyType("RoomManager");
        GameObject managerObject = Track(new GameObject("RoomManager"));
        Component manager = managerObject.AddComponent(managerType);
        SetPrivateField(manager, "defaultFloorTextureCode", floorDefault);
        SetPrivateField(manager, "defaultWallTextureCode", wallDefault);
        SetPrivateField(manager, "defaultCeilingTextureCode", ceilingDefault);
        SetRoomManagerInstance(manager);
        return manager;
    }

    // Awake does not run for components added in edit mode, so the singleton is set directly.
    private void SetRoomManagerInstance(object manager)
    {
        PropertyInfo property = GetAssemblyType("RoomManager").GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
        Assert.That(property, Is.Not.Null);
        if (!roomManagerInstanceTouched)
        {
            previousRoomManagerInstance = property.GetValue(null);
            roomManagerInstanceTouched = true;
        }

        property.GetSetMethod(true).Invoke(null, new object[] { manager });
    }

    private static List<Vector3> Rect(float centerX, float centerZ, float halfSize)
    {
        return new List<Vector3>
        {
            new Vector3(centerX - halfSize, 0f, centerZ - halfSize),
            new Vector3(centerX + halfSize, 0f, centerZ - halfSize),
            new Vector3(centerX + halfSize, 0f, centerZ + halfSize),
            new Vector3(centerX - halfSize, 0f, centerZ + halfSize),
        };
    }

    private static Array WallArray(params Component[] walls)
    {
        Array result = Array.CreateInstance(GetAssemblyType("Wall"), walls.Length);
        for (int i = 0; i < walls.Length; i++)
        {
            result.SetValue(walls[i], i);
        }

        return result;
    }

    private static Array RoomArray(params Component[] rooms)
    {
        Array result = Array.CreateInstance(GetAssemblyType("Room"), rooms.Length);
        for (int i = 0; i < rooms.Length; i++)
        {
            result.SetValue(rooms[i], i);
        }

        return result;
    }

    // ---------------------------------------------------------------------------------------------
    // Invocation and reading helpers
    // ---------------------------------------------------------------------------------------------

    private static object InvokeBuild(bool legacy, Array walls, Array rooms)
    {
        Type builderType = GetAssemblyType("LH.Export.LhSceneExportBuilder");
        MethodInfo method = builderType.GetMethod(legacy ? "BuildLegacy" : "Build", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        return method.Invoke(null, new object[] { Vector3.zero, walls, rooms });
    }

    private static List<string> InvokeCollectLegacyWarnings(Array walls)
    {
        Type builderType = GetAssemblyType("LH.Export.LhSceneExportBuilder");
        MethodInfo method = builderType.GetMethod("CollectLegacyWarnings", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        return (List<string>)method.Invoke(null, new object[] { walls });
    }

    private static string FormatLegacyWarning(string rootName)
    {
        return "Legacy export warning: wall root '" + rootName +
               "' does not contain a numeric suffix, so fallback ids may differ from 55A-style data.";
    }

    private static object GetRoom(object scene, int index)
    {
        return GetFieldValue<IList>(scene, "roomData")[index];
    }

    private static IList GetSegments(object scene)
    {
        object wall = GetFieldValue<IList>(scene, "wallData")[0];
        return GetFieldValue<IList>(wall, "segments");
    }

    private static object FindSegmentWith(IList segments, string fieldName)
    {
        for (int i = 0; i < segments.Count; i++)
        {
            if (GetFieldValue<object>(segments[i], fieldName) != null)
            {
                return segments[i];
            }
        }

        Assert.Fail($"No segment with a non-null '{fieldName}'.");
        return null;
    }

    private static List<int> ReadWallIds(object scene)
    {
        List<int> ids = new List<int>();
        IList walls = GetFieldValue<IList>(scene, "wallData");
        for (int i = 0; i < walls.Count; i++)
        {
            ids.Add(GetFieldValue<int>(walls[i], "id"));
        }

        return ids;
    }

    private static List<int> ToIntList(IList list)
    {
        List<int> result = new List<int>();
        for (int i = 0; i < list.Count; i++)
        {
            result.Add((int)list[i]);
        }

        return result;
    }

    private static string GetSurfaceTexture(object room, string surfaceField)
    {
        return GetFieldValue<string>(GetFieldValue<object>(room, surfaceField), "texture");
    }

    private static Vector3 ReadVector(object owner, string fieldName)
    {
        return ToVector(GetFieldValue<object>(owner, fieldName));
    }

    private static Vector3 ToVector(object dto)
    {
        return new Vector3(
            GetFieldValue<float>(dto, "x"),
            GetFieldValue<float>(dto, "y"),
            GetFieldValue<float>(dto, "z"));
    }

    private static Vector3 ReadFirstNormal(object mesh)
    {
        return ToVector(GetFieldValue<IList>(mesh, "normals")[0]);
    }

    private static HashSet<string> CollectCorners(object mesh)
    {
        HashSet<string> corners = new HashSet<string>();
        IList vertices = GetFieldValue<IList>(mesh, "vertices");
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 vertex = ToVector(vertices[i]);
            corners.Add($"{Mathf.RoundToInt(vertex.x)}:{Mathf.RoundToInt(vertex.z)}");
        }

        return corners;
    }

    private static bool AllTrianglesFace(object mesh, Vector3 expectedNormal)
    {
        IList vertices = GetFieldValue<IList>(mesh, "vertices");
        IList triangles = GetFieldValue<IList>(mesh, "triangles");
        if (triangles.Count == 0 || triangles.Count % 3 != 0)
        {
            return false;
        }

        for (int i = 0; i < triangles.Count; i += 3)
        {
            Vector3 a = ToVector(vertices[(int)triangles[i]]);
            Vector3 b = ToVector(vertices[(int)triangles[i + 1]]);
            Vector3 c = ToVector(vertices[(int)triangles[i + 2]]);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), expectedNormal) <= 0f)
            {
                return false;
            }
        }

        return true;
    }

    private static void AssertUv(object uv, float x, float y)
    {
        Assert.That(GetFieldValue<float>(uv, "x"), Is.EqualTo(x).Within(Tolerance));
        Assert.That(GetFieldValue<float>(uv, "y"), Is.EqualTo(y).Within(Tolerance));
    }

    // Segments of the 4 m container: position.y/z are 0, scale.y is 1 (relative height) and the angle is zero in both modes.
    private static void AssertSegment(object segment, bool hasInterior, float positionX, float scaleX, float scaleZ)
    {
        Assert.That(GetFieldValue<bool>(segment, "hasInterior"), Is.EqualTo(hasInterior));
        AssertVector(ReadVector(segment, "position"), new Vector3(positionX, 0f, 0f), Tolerance);
        AssertAngle(ReadVector(segment, "angle"), Vector3.zero);
        AssertVector(ReadVector(segment, "scale"), new Vector3(scaleX, 1f, scaleZ), Tolerance);
    }

    private static void AssertVector(Vector3 actual, Vector3 expected, float tolerance)
    {
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(tolerance), $"x of {actual} vs {expected}");
        Assert.That(actual.y, Is.EqualTo(expected.y).Within(tolerance), $"y of {actual} vs {expected}");
        Assert.That(actual.z, Is.EqualTo(expected.z).Within(tolerance), $"z of {actual} vs {expected}");
    }

    // Euler angles wrap (0 vs 360), so compare the rotations they describe.
    private static void AssertAngle(Vector3 actualEuler, Vector3 expectedEuler)
    {
        float difference = Quaternion.Angle(Quaternion.Euler(actualEuler), Quaternion.Euler(expectedEuler));
        Assert.That(difference, Is.LessThan(0.05f), $"angle {actualEuler} vs {expectedEuler}");
    }

    private static T GetFieldValue<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"{target.GetType().Name}.{fieldName}");
        return (T)field.GetValue(target);
    }

    private static void SetFieldValue(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"{target.GetType().Name}.{fieldName}");
        field.SetValue(target, value);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"{target.GetType().Name}.{fieldName}");
        field.SetValue(target, value);
    }
}
