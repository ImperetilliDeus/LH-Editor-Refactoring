using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

public class LhSceneExportBuilderTests
{
    private GameObject openingObject;

    [TearDown]
    public void TearDown()
    {
        if (openingObject != null)
        {
            UnityEngine.Object.DestroyImmediate(openingObject);
        }
    }

    [Test]
    public void LegacyWindowExport_MapsKoreanWindowNameToMobileViewerPresetCode()
    {
        Component opening = CreateWindowOpening("\uCC3D\uBB38");

        object window = InvokeBuildWindow(opening, true);

        Assert.That(GetFieldValue<string>(window, "code"), Is.EqualTo("W001"));
    }

    [Test]
    public void LegacyWindowExport_WritesHalfTurnAngleOnlyForFlippedOpenings()
    {
        Component opening = CreateWindowOpening("창문");

        object normalWindow = InvokeBuildWindow(opening, true);
        opening.GetType().GetMethod("SetFacingFlipped").Invoke(opening, new object[] { true });
        object flippedWindow = InvokeBuildWindow(opening, true);

        Assert.That(GetVector3Dto(GetFieldValue<object>(normalWindow, "angle")), Is.EqualTo(Vector3.zero));
        Assert.That(GetVector3Dto(GetFieldValue<object>(flippedWindow, "angle")), Is.EqualTo(new Vector3(0f, 180f, 0f)));
    }

    [Test]
    public void LegacyWallRootRotation_ForWallDrawnTowardMinusX_TurnsAboutYWithoutRoll()
    {
        // The export roots walls with FromToRotation(right, direction). For a wall drawn right-to-left the vectors
        // are opposite; the viewer relies on this resolving to a yaw so walls and openings stay upright.
        Quaternion rotation = Quaternion.FromToRotation(Vector3.right, Vector3.left);

        Assert.That(Vector3.Dot(rotation * Vector3.up, Vector3.up), Is.GreaterThan(0.9999f));
        Assert.That(Vector3.Dot(rotation * Vector3.right, Vector3.left), Is.GreaterThan(0.9999f));
    }

    [Test]
    public void BuildLegacy_UsesManualWallSelectionWhenCalculatingCeilingHeight()
    {
        var createdObjects = new List<GameObject>();
        try
        {
            Type wallType = GetAssemblyType("Wall");
            Array walls = Array.CreateInstance(wallType, 4);
            walls.SetValue(CreateWall(createdObjects, "wall01", "manual-a", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f)), 0);
            walls.SetValue(CreateWall(createdObjects, "wall02", "manual-b", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f)), 1);
            walls.SetValue(CreateWall(createdObjects, "wall03", "manual-c", new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f)), 2);
            walls.SetValue(CreateWall(createdObjects, "wall04", "manual-d", new Vector3(-1f, 0f, 1f), new Vector3(-1f, 0f, -1f)), 3);

            var vertices = new List<Vector3>
            {
                new Vector3(-1f, 0f, -1f),
                new Vector3(1f, 0f, -1f),
                new Vector3(1f, 0f, 1f),
                new Vector3(-1f, 0f, 1f),
            };
            GameObject roomObject = new GameObject("ManualRoom");
            createdObjects.Add(roomObject);
            Type roomType = GetAssemblyType("Room");
            Component room = roomObject.AddComponent(roomType);
            object wallSet = CreateWallSet(wallType, walls);
            object geometry = GetAssemblyType("PolygonUtility")
                .GetMethod("CalculateGeometry", BindingFlags.Public | BindingFlags.Static)
                ?.Invoke(null, new object[] { vertices });
            Assert.That(geometry, Is.Not.Null);
            roomType.GetMethod(
                    "Initialize",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { wallSet.GetType(), geometry.GetType(), typeof(IReadOnlyList<Vector3>), typeof(bool) },
                    null)
                ?.Invoke(room, new[] { wallSet, geometry, vertices, true });
            roomType.GetMethod("SetPlacementOffset", BindingFlags.Public | BindingFlags.Instance)
                ?.Invoke(room, new object[] { new Vector3(0f, 0.01f, 0f) });
            object roomData = roomType.GetProperty("Data", BindingFlags.Public | BindingFlags.Instance)?.GetValue(room);
            roomData.GetType().GetMethod("SetWallIds", BindingFlags.Public | BindingFlags.Instance)
                ?.Invoke(roomData, new object[] { new[] { "stale-a", "stale-b", "stale-c", "stale-d" } });
            roomType.GetMethod("SetManualWallIds", BindingFlags.Public | BindingFlags.Instance)
                ?.Invoke(room, new object[] { new[] { "manual-a", "manual-b", "manual-c", "manual-d" } });

            Array rooms = Array.CreateInstance(roomType, 1);
            rooms.SetValue(room, 0);
            object scene = InvokeBuildLegacy(Vector3.zero, walls, rooms);

            Assert.That(GetFirstRoomCeilingPositionY(scene), Is.EqualTo(22f).Within(0.0001f));
        }
        finally
        {
            for (int i = 0; i < createdObjects.Count; i++)
            {
                UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
        }
    }

    [Test]
    public void BuildLegacy_MatchesMobileViewerOldContractSnapshot()
    {
        var createdObjects = new List<GameObject>();
        try
        {
            Type wallType = GetAssemblyType("Wall");
            Array walls = CreateContractWalls(createdObjects, wallType);
            Component room = CreateContractRoom(createdObjects, wallType, walls);
            CreateContractFurniture(createdObjects, room);

            Type roomType = GetAssemblyType("Room");
            Array rooms = Array.CreateInstance(roomType, 1);
            rooms.SetValue(room, 0);
            object scene = InvokeBuildLegacy(new Vector3(0.5f, 0f, -0.5f), walls, rooms);
            LegacyContractSnapshot snapshot = LegacyContractSnapshot.FromScene(scene);
            string actualJson = JsonUtility.ToJson(snapshot, true).Replace("\r\n", "\n");
            string expectedPath = Path.Combine(Application.dataPath, "Tests/Editor/Fixtures/legacy-mobile-viewer-contract.snapshot.json");
            string expectedJson = File.ReadAllText(expectedPath).Replace("\r\n", "\n");

            Assert.That(actualJson.TrimEnd(), Is.EqualTo(expectedJson.TrimEnd()));
        }
        finally
        {
            DestroyObjects(createdObjects);
        }
    }

    [Test]
    public void BuildLegacy_RewritesFurnitureDefectRoomCodeToContainingRoom()
    {
        var createdObjects = new List<GameObject>();
        try
        {
            Type roomType = GetAssemblyType("Room");
            Component staleRoom = CreateRoomFromPolygon(
                createdObjects,
                roomType,
                "Bathroom",
                "901",
                new List<Vector3>
                {
                    new Vector3(-4f, 0f, -1f),
                    new Vector3(-2f, 0f, -1f),
                    new Vector3(-2f, 0f, 1f),
                    new Vector3(-4f, 0f, 1f),
                });
            Component containingRoom = CreateRoomFromPolygon(
                createdObjects,
                roomType,
                "Kitchen",
                "902",
                new List<Vector3>
                {
                    new Vector3(-1f, 0f, -1f),
                    new Vector3(1f, 0f, -1f),
                    new Vector3(1f, 0f, 1f),
                    new Vector3(-1f, 0f, 1f),
                });
            CreateFurnitureWithDefect(createdObjects, "Sink", Vector3.zero, staleRoom, "901");

            Array rooms = Array.CreateInstance(roomType, 2);
            rooms.SetValue(staleRoom, 0);
            rooms.SetValue(containingRoom, 1);
            object scene = InvokeBuildLegacy(Vector3.zero, Array.CreateInstance(GetAssemblyType("Wall"), 0), rooms);

            object exportedKitchen = GetFieldValue<IList>(scene, "roomData")[1];
            object furniture = GetFieldValue<IList>(exportedKitchen, "furnish")[0];
            object defect = GetFieldValue<IList>(furniture, "defects")[0];

            Assert.That(GetFieldValue<string>(defect, "mntnCd"), Is.EqualTo("902"));
        }
        finally
        {
            DestroyObjects(createdObjects);
        }
    }

    [Test]
    public void BuildLegacy_FiltersNearZeroLengthWallsFromRoomReferences()
    {
        var createdObjects = new List<GameObject>();
        try
        {
            Type wallType = GetAssemblyType("Wall");
            Array walls = Array.CreateInstance(wallType, 2);
            walls.SetValue(CreateWall(createdObjects, "wall01", "wall-a", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f)), 0);
            walls.SetValue(CreateWall(createdObjects, "wall44", "wall-tiny", new Vector3(0f, 0f, 0f), new Vector3(0.01f, 0f, 0f)), 1);

            Component room = CreateRoomFromPolygon(
                createdObjects,
                GetAssemblyType("Room"),
                "Kitchen",
                "902",
                new List<Vector3>
                {
                    new Vector3(-1f, 0f, -1f),
                    new Vector3(1f, 0f, -1f),
                    new Vector3(1f, 0f, 1f),
                    new Vector3(-1f, 0f, 1f),
                });
            room.GetType().GetMethod("SetManualWallIds", BindingFlags.Public | BindingFlags.Instance)
                ?.Invoke(room, new object[] { new[] { "wall-a", "wall-tiny" } });

            Array rooms = Array.CreateInstance(GetAssemblyType("Room"), 1);
            rooms.SetValue(room, 0);
            object scene = InvokeBuildLegacy(Vector3.zero, walls, rooms);

            object exportedRoom = GetFieldValue<IList>(scene, "roomData")[0];
            IList roomWalls = GetFieldValue<IList>(exportedRoom, "walls");

            Assert.That(roomWalls, Has.Count.EqualTo(1));
        }
        finally
        {
            DestroyObjects(createdObjects);
        }
    }

    [Test]
    public void BuildLegacy_RemovesSmallerAxisAlignedRoomOverlapFromLargerRoomSurface()
    {
        var createdObjects = new List<GameObject>();
        try
        {
            Type roomType = GetAssemblyType("Room");
            Component largeRoom = CreateRoomFromPolygon(
                createdObjects,
                roomType,
                "LargeRoom",
                new List<Vector3>
                {
                    new Vector3(-2f, 0f, -2f),
                    new Vector3(2f, 0f, -2f),
                    new Vector3(2f, 0f, 2f),
                    new Vector3(-2f, 0f, 2f),
                });
            Component smallRoom = CreateRoomFromPolygon(
                createdObjects,
                roomType,
                "SmallRoom",
                new List<Vector3>
                {
                    new Vector3(-1f, 0f, -1f),
                    new Vector3(1f, 0f, -1f),
                    new Vector3(1f, 0f, 1f),
                    new Vector3(-1f, 0f, 1f),
                });

            Array rooms = Array.CreateInstance(roomType, 2);
            rooms.SetValue(largeRoom, 0);
            rooms.SetValue(smallRoom, 1);
            object scene = InvokeBuildLegacy(Vector3.zero, Array.CreateInstance(GetAssemblyType("Wall"), 0), rooms);

            object exportedLargeRoom = GetFieldValue<IList>(scene, "roomData")[0];
            object floor = GetFieldValue<object>(exportedLargeRoom, "floor");
            object mesh = GetFieldValue<object>(floor, "mesh");
            IList vertices = GetFieldValue<IList>(mesh, "vertices");
            IList triangles = GetFieldValue<IList>(mesh, "triangles");

            Assert.That(vertices.Count, Is.EqualTo(16));
            Assert.That(triangles.Count, Is.EqualTo(24));
            AssertMeshHasNoTriangleCentroidInsideBounds(
                vertices,
                triangles,
                GetVector3Dto(GetFieldValue<object>(exportedLargeRoom, "position")),
                -1f,
                1f,
                -1f,
                1f);
        }
        finally
        {
            DestroyObjects(createdObjects);
        }
    }

    [Test]
    public void ValidateLegacy_ReportsMissingRoomCode()
    {
        object scene = CreateLegacySceneDto();
        AddValidLegacyWall(scene, 1);
        object room = CreateLegacyRoomDto("Room Without Code", string.Empty);
        AddToList(GetFieldValue<IList>(scene, "roomData"), room);

        object result = InvokeValidateLegacy(scene);

        Assert.That(GetPropertyValue<bool>(result, "IsValid"), Is.False);
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Does.Contain("roomData[0] 'Room Without Code' is missing code."));
    }

    [Test]
    public void ValidateLegacy_ReportsMissingFurnitureDefectTupleFields()
    {
        object scene = CreateLegacySceneDto();
        AddValidLegacyWall(scene, 1);
        object room = CreateLegacyRoomDto("Living", "900");
        object furniture = CreateLegacyFurnitureDto("SOFA");
        object defect = CreateFurnitureDefectDto("900", string.Empty, "080");
        AddToList(GetFieldValue<IList>(furniture, "defects"), defect);
        AddToList(GetFieldValue<IList>(room, "furnish"), furniture);
        AddToList(GetFieldValue<IList>(scene, "roomData"), room);

        object result = InvokeValidateLegacy(scene);

        Assert.That(GetPropertyValue<bool>(result, "IsValid"), Is.False);
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Does.Contain("roomData[0].furnish[0].defects[0] is missing locCd."));
    }

    [Test]
    public void ValidateLegacy_AcceptsMobileViewerOldContractScene()
    {
        object scene = CreateValidLegacySceneDto();

        object result = InvokeValidateLegacy(scene);

        Assert.That(GetPropertyValue<bool>(result, "IsValid"), Is.True);
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Is.Empty);
    }

    [Test]
    public void ValidateLegacy_ReportsRoomWallReferenceMissingFromWallData()
    {
        object scene = CreateLegacySceneDto();
        AddValidLegacyWall(scene, 1);
        object room = CreateLegacyRoomDto("Living", "900");
        IList walls = GetFieldValue<IList>(room, "walls");
        walls.Clear();
        walls.Add(404);
        AddToList(GetFieldValue<IList>(scene, "roomData"), room);

        object result = InvokeValidateLegacy(scene);

        Assert.That(GetPropertyValue<bool>(result, "IsValid"), Is.False);
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Does.Contain("roomData[0].walls[0] references missing wall id 404."));
    }

    [Test]
    public void ValidateLegacy_ReportsInteriorSegmentWithoutOpening()
    {
        object scene = CreateLegacySceneDto();
        object wall = CreateLegacyWallDto(1, "wall01");
        object segment = CreateWallSegmentDto();
        SetFieldValue(segment, "hasInterior", true);
        AddToList(GetFieldValue<IList>(wall, "segments"), segment);
        AddToList(GetFieldValue<IList>(scene, "wallData"), wall);
        AddToList(GetFieldValue<IList>(scene, "roomData"), CreateLegacyRoomDto("Living", "900"));

        object result = InvokeValidateLegacy(scene);

        Assert.That(GetPropertyValue<bool>(result, "IsValid"), Is.False);
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Does.Contain("wallData[0].segments[0] hasInterior is true but has no existing door or window."));
    }

    [Test]
    public void ValidateLegacy_ReportsCustomSurfaceMeshShapeProblems()
    {
        object scene = CreateLegacySceneDto();
        AddValidLegacyWall(scene, 1);
        object room = CreateLegacyRoomDto("Living", "900");
        object floor = GetFieldValue<object>(room, "floor");
        SetFieldValue(floor, "meshType", 1);
        object mesh = GetFieldValue<object>(floor, "mesh");
        SetFieldValue(mesh, "normals", null);
        IList triangles = GetFieldValue<IList>(mesh, "triangles");
        triangles.Add(0);
        SetFieldValue(floor, "mesh", mesh);
        SetFieldValue(room, "floor", floor);
        AddToList(GetFieldValue<IList>(scene, "roomData"), room);

        object result = InvokeValidateLegacy(scene);

        Assert.That(GetPropertyValue<bool>(result, "IsValid"), Is.False);
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Does.Contain("roomData[0].floor custom mesh has no normals list."));
        Assert.That(GetPropertyValue<IList>(result, "Errors"), Does.Contain("roomData[0].floor custom mesh triangle list length is not divisible by 3."));
    }

    private Component CreateWindowOpening(string windowTypeKey)
    {
        openingObject = new GameObject("WindowOpening");
        Type openingType = GetAssemblyType("WallOpening");
        Type placementManagerType = GetAssemblyType("WallOpeningPlacementManager");
        Type enumType = placementManagerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);
        Component opening = openingObject.AddComponent(openingType);
        object windowType = Enum.Parse(enumType, "Window");

        openingType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance)?.Invoke(
            opening,
            new[]
            {
                null,
                null,
                windowType,
                string.Empty,
                windowTypeKey,
                false,
                false,
                0f,
                1f,
                1f,
                1f,
                0f,
            });
        return opening;
    }

    private static Component CreateWall(List<GameObject> createdObjects, string name, string id, Vector3 start, Vector3 end)
    {
        Type wallType = GetAssemblyType("Wall");
        Type wallDataType = GetAssemblyType("WallData");
        GameObject wallObject = new GameObject(name);
        createdObjects.Add(wallObject);
        Component wall = wallObject.AddComponent(wallType);
        object wallData = Activator.CreateInstance(wallDataType, start, end, 1.5f, 22f, 11.01f);
        wallDataType.GetProperty("id", BindingFlags.Public | BindingFlags.Instance)?.SetValue(wallData, id);
        wallType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance)?.Invoke(wall, new[] { wallData });
        return wall;
    }

    private static object CreateWallSet(Type wallType, Array walls)
    {
        Type wallSetType = typeof(HashSet<>).MakeGenericType(wallType);
        object wallSet = Activator.CreateInstance(wallSetType);
        MethodInfo addMethod = wallSetType.GetMethod("Add", BindingFlags.Public | BindingFlags.Instance);
        for (int i = 0; i < walls.Length; i++)
        {
            addMethod.Invoke(wallSet, new[] { walls.GetValue(i) });
        }

        return wallSet;
    }

    private static Array CreateContractWalls(List<GameObject> createdObjects, Type wallType)
    {
        Array walls = Array.CreateInstance(wallType, 4);
        walls.SetValue(CreateWall(createdObjects, "wall01", "contract-a", new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f)), 0);
        walls.SetValue(CreateWall(createdObjects, "wall02", "contract-b", new Vector3(1f, 0f, -1f), new Vector3(1f, 0f, 1f)), 1);
        walls.SetValue(CreateWall(createdObjects, "wall03", "contract-c", new Vector3(1f, 0f, 1f), new Vector3(-1f, 0f, 1f)), 2);
        walls.SetValue(CreateWall(createdObjects, "wall04", "contract-d", new Vector3(-1f, 0f, 1f), new Vector3(-1f, 0f, -1f)), 3);
        return walls;
    }

    private static Component CreateContractRoom(List<GameObject> createdObjects, Type wallType, Array walls)
    {
        var vertices = new List<Vector3>
        {
            new Vector3(-1f, 0f, -1f),
            new Vector3(1f, 0f, -1f),
            new Vector3(1f, 0f, 1f),
            new Vector3(-1f, 0f, 1f),
        };

        GameObject roomObject = new GameObject("LivingRoom");
        createdObjects.Add(roomObject);
        Type roomType = GetAssemblyType("Room");
        Component room = roomObject.AddComponent(roomType);
        object wallSet = CreateWallSet(wallType, walls);
        object geometry = GetAssemblyType("PolygonUtility")
            .GetMethod("CalculateGeometry", BindingFlags.Public | BindingFlags.Static)
            ?.Invoke(null, new object[] { vertices });
        roomType.GetMethod(
                "Initialize",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { wallSet.GetType(), geometry.GetType(), typeof(IReadOnlyList<Vector3>), typeof(bool) },
                null)
            ?.Invoke(room, new[] { wallSet, geometry, vertices, true });
        roomType.GetMethod("SetRoomName", BindingFlags.Public | BindingFlags.Instance)?.Invoke(room, new object[] { "Living" });
        roomType.GetMethod("SetRoomCode", BindingFlags.Public | BindingFlags.Instance)?.Invoke(room, new object[] { "900" });
        roomType.GetMethod("SetFloorTextureCode", BindingFlags.Public | BindingFlags.Instance)?.Invoke(room, new object[] { "F001" });
        roomType.GetMethod("SetCeilingTextureCode", BindingFlags.Public | BindingFlags.Instance)?.Invoke(room, new object[] { "C001" });
        return room;
    }

    private static Component CreateRoomFromPolygon(List<GameObject> createdObjects, Type roomType, string name, List<Vector3> vertices)
    {
        return CreateRoomFromPolygon(createdObjects, roomType, name, "900", vertices);
    }

    private static Component CreateRoomFromPolygon(List<GameObject> createdObjects, Type roomType, string name, string roomCode, List<Vector3> vertices)
    {
        GameObject roomObject = new GameObject(name);
        createdObjects.Add(roomObject);
        Component room = roomObject.AddComponent(roomType);
        object wallSet = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(GetAssemblyType("Wall")));
        object geometry = GetAssemblyType("PolygonUtility")
            .GetMethod("CalculateGeometry", BindingFlags.Public | BindingFlags.Static)
            ?.Invoke(null, new object[] { vertices });
        roomType.GetMethod(
                "Initialize",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { wallSet.GetType(), geometry.GetType(), typeof(IReadOnlyList<Vector3>), typeof(bool) },
                null)
            ?.Invoke(room, new[] { wallSet, geometry, vertices, true });
        roomType.GetMethod("SetRoomName", BindingFlags.Public | BindingFlags.Instance)?.Invoke(room, new object[] { name });
        roomType.GetMethod("SetRoomCode", BindingFlags.Public | BindingFlags.Instance)?.Invoke(room, new object[] { roomCode });
        return room;
    }

    private static Component CreateFurnitureWithDefect(
        List<GameObject> createdObjects,
        string name,
        Vector3 position,
        Component currentRoom,
        string mntnCd)
    {
        GameObject furnitureObject = new GameObject(name);
        createdObjects.Add(furnitureObject);
        furnitureObject.transform.position = position;
        Type instanceType = GetAssemblyType("FurnitureInstance");
        Type itemType = GetAssemblyType("FurnitureCatalogItem");
        Type defectType = GetAssemblyType("FurnitureDefectCatalogEntry");
        Component instance = furnitureObject.AddComponent(instanceType);
        object item = Activator.CreateInstance(itemType);
        SetFieldValue(item, "code", "S001_INTERNAL");
        SetFieldValue(item, "exportCode", "S001");
        SetFieldValue(item, "nativeCode", "S001_NATIVE");
        SetFieldValue(item, "boundsSize", Vector3.one * 0.25f);
        IList defects = GetFieldValue<IList>(item, "defects");
        object defect = Activator.CreateInstance(defectType);
        SetFieldValue(defect, "mntnCd", mntnCd);
        SetFieldValue(defect, "locCd", "2");
        SetFieldValue(defect, "mtrlCd", "080");
        AddToList(defects, defect);
        instanceType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance)?.Invoke(instance, new[] { item });
        instanceType.GetMethod("SetCurrentRoom", BindingFlags.Public | BindingFlags.Instance)?.Invoke(instance, new object[] { currentRoom });
        instanceType.GetMethod("SetPlaced", BindingFlags.Public | BindingFlags.Instance)?.Invoke(instance, new object[] { true });
        return instance;
    }

    private static Component CreateContractFurniture(List<GameObject> createdObjects, Component room)
    {
        GameObject furnitureObject = new GameObject("Sofa");
        createdObjects.Add(furnitureObject);
        furnitureObject.transform.position = Vector3.zero;
        Type instanceType = GetAssemblyType("FurnitureInstance");
        Type itemType = GetAssemblyType("FurnitureCatalogItem");
        Type defectType = GetAssemblyType("FurnitureDefectCatalogEntry");
        Component instance = furnitureObject.AddComponent(instanceType);
        object item = Activator.CreateInstance(itemType);
        SetFieldValue(item, "code", "SOFA_INTERNAL");
        SetFieldValue(item, "exportCode", "SOFA_EXPORT");
        SetFieldValue(item, "nativeCode", "SOFA_NATIVE");
        SetFieldValue(item, "boundsSize", Vector3.one * 0.25f);
        IList defects = GetFieldValue<IList>(item, "defects");
        object defect = Activator.CreateInstance(defectType);
        SetFieldValue(defect, "mntnCd", "900");
        SetFieldValue(defect, "locCd", "2");
        SetFieldValue(defect, "mtrlCd", "080");
        AddToList(defects, defect);
        instanceType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance)?.Invoke(instance, new[] { item });
        instanceType.GetMethod("SetCurrentRoom", BindingFlags.Public | BindingFlags.Instance)?.Invoke(instance, new object[] { room });
        instanceType.GetMethod("SetPlaced", BindingFlags.Public | BindingFlags.Instance)?.Invoke(instance, new object[] { true });
        return instance;
    }

    private static object CreateLegacySceneDto()
    {
        Type sceneType = GetAssemblyType("LH.Schema.LhLegacySceneDto");
        Type wallType = GetAssemblyType("LH.Schema.LhLegacyWallDto");
        Type roomType = GetAssemblyType("LH.Schema.LhLegacyRoomDto");
        object scene = Activator.CreateInstance(sceneType);
        SetFieldValue(scene, "startPoint", CreateVector3Dto(Vector3.zero));
        SetFieldValue(scene, "wallData", CreateList(wallType));
        SetFieldValue(scene, "roomData", CreateList(roomType));
        return scene;
    }

    private static object CreateValidLegacySceneDto()
    {
        object scene = CreateLegacySceneDto();
        AddValidLegacyWall(scene, 1);
        AddToList(GetFieldValue<IList>(scene, "roomData"), CreateLegacyRoomDto("Living", "900"));
        return scene;
    }

    private static void AddValidLegacyWall(object scene, int id)
    {
        object wall = CreateLegacyWallDto(id, $"wall{id:00}");
        AddToList(GetFieldValue<IList>(wall, "segments"), CreateWallSegmentDto());
        AddToList(GetFieldValue<IList>(scene, "wallData"), wall);
    }

    private static object CreateLegacyWallDto(int id, string name)
    {
        Type wallType = GetAssemblyType("LH.Schema.LhLegacyWallDto");
        object wall = Activator.CreateInstance(wallType);
        SetFieldValue(wall, "name", name);
        SetFieldValue(wall, "id", id);
        SetFieldValue(wall, "texture", "W001");
        SetFieldValue(wall, "position", CreateVector3Dto(Vector3.zero));
        SetFieldValue(wall, "angle", CreateVector3Dto(Vector3.zero));
        SetFieldValue(wall, "scale", CreateVector3Dto(Vector3.one));
        SetFieldValue(wall, "segments", CreateList(GetAssemblyType("LH.Schema.LhWallSegmentDto")));
        return wall;
    }

    private static object CreateWallSegmentDto()
    {
        Type segmentType = GetAssemblyType("LH.Schema.LhWallSegmentDto");
        object segment = Activator.CreateInstance(segmentType);
        SetFieldValue(segment, "position", CreateVector3Dto(Vector3.zero));
        SetFieldValue(segment, "angle", CreateVector3Dto(Vector3.zero));
        SetFieldValue(segment, "scale", CreateVector3Dto(Vector3.one));
        SetFieldValue(segment, "hasInterior", false);
        SetFieldValue(segment, "door", null);
        SetFieldValue(segment, "window", null);
        return segment;
    }

    private static object CreateLegacyRoomDto(string name, string code)
    {
        Type roomType = GetAssemblyType("LH.Schema.LhLegacyRoomDto");
        object room = Activator.CreateInstance(roomType);
        SetFieldValue(room, "name", name);
        SetFieldValue(room, "code", code);
        SetFieldValue(room, "position", CreateVector3Dto(Vector3.zero));
        SetFieldValue(room, "angle", CreateVector3Dto(Vector3.zero));
        SetFieldValue(room, "scale", CreateVector3Dto(Vector3.one));
        IList walls = CreateList(typeof(int));
        AddToList(walls, 1);
        SetFieldValue(room, "walls", walls);
        SetFieldValue(room, "floor", CreateValidSurface());
        SetFieldValue(room, "ceil", CreateValidSurface());
        SetFieldValue(room, "furnish", CreateList(GetAssemblyType("LH.Schema.LhLegacyFurnitureDto")));
        return room;
    }

    private static object CreateLegacyFurnitureDto(string code)
    {
        Type furnitureType = GetAssemblyType("LH.Schema.LhLegacyFurnitureDto");
        object furniture = Activator.CreateInstance(furnitureType);
        SetFieldValue(furniture, "code", code);
        SetFieldValue(furniture, "position", CreateVector3Dto(Vector3.zero));
        SetFieldValue(furniture, "angle", CreateVector3Dto(Vector3.zero));
        SetFieldValue(furniture, "scale", CreateVector3Dto(Vector3.one));
        SetFieldValue(furniture, "defects", CreateList(GetAssemblyType("LH.Schema.LhFurnitureDefectDto")));
        return furniture;
    }

    private static object CreateFurnitureDefectDto(string mntnCd, string locCd, string mtrlCd)
    {
        Type defectType = GetAssemblyType("LH.Schema.LhFurnitureDefectDto");
        object defect = Activator.CreateInstance(defectType);
        SetFieldValue(defect, "mntnCd", mntnCd);
        SetFieldValue(defect, "locCd", locCd);
        SetFieldValue(defect, "mtrlCd", mtrlCd);
        return defect;
    }

    private static object CreateValidSurface()
    {
        Type surfaceType = GetAssemblyType("LH.Schema.LhSurfaceDto");
        object surface = Activator.CreateInstance(surfaceType);
        SetFieldValue(surface, "position", CreateVector3Dto(Vector3.zero));
        SetFieldValue(surface, "angle", CreateVector3Dto(Vector3.zero));
        SetFieldValue(surface, "scale", CreateVector3Dto(Vector3.one));
        SetFieldValue(surface, "meshType", 0);
        SetFieldValue(surface, "mesh", CreateEmptyMeshDto());
        SetFieldValue(surface, "texture", string.Empty);
        return surface;
    }

    private static object CreateEmptyMeshDto()
    {
        Type meshType = GetAssemblyType("LH.Schema.LhMeshDto");
        object mesh = Activator.CreateInstance(meshType);
        SetFieldValue(mesh, "vertices", CreateList(GetAssemblyType("LH.Schema.LhVector3Dto")));
        SetFieldValue(mesh, "triangles", CreateList(typeof(int)));
        SetFieldValue(mesh, "normals", CreateList(GetAssemblyType("LH.Schema.LhVector3Dto")));
        SetFieldValue(mesh, "uvs", CreateList(GetAssemblyType("LH.Schema.LhVector2Dto")));
        return mesh;
    }

    private static object CreateVector3Dto(Vector3 value)
    {
        Type vectorType = GetAssemblyType("LH.Schema.LhVector3Dto");
        object vector = Activator.CreateInstance(vectorType);
        SetFieldValue(vector, "x", value.x);
        SetFieldValue(vector, "y", value.y);
        SetFieldValue(vector, "z", value.z);
        return vector;
    }

    private static Vector3 GetVector3Dto(object value)
    {
        return new Vector3(
            Convert.ToSingle(GetFieldValue<object>(value, "x")),
            Convert.ToSingle(GetFieldValue<object>(value, "y")),
            Convert.ToSingle(GetFieldValue<object>(value, "z")));
    }

    private static void AssertMeshHasNoTriangleCentroidInsideBounds(
        IList vertices,
        IList triangles,
        Vector3 roomPosition,
        float minX,
        float maxX,
        float minZ,
        float maxZ)
    {
        for (int i = 0; i + 2 < triangles.Count; i += 3)
        {
            Vector3 a = roomPosition + GetVector3Dto(vertices[Convert.ToInt32(triangles[i])]);
            Vector3 b = roomPosition + GetVector3Dto(vertices[Convert.ToInt32(triangles[i + 1])]);
            Vector3 c = roomPosition + GetVector3Dto(vertices[Convert.ToInt32(triangles[i + 2])]);
            Vector3 centroid = (a + b + c) / 3f;
            bool inside = centroid.x > minX &&
                          centroid.x < maxX &&
                          centroid.z > minZ &&
                          centroid.z < maxZ;
            Assert.That(inside, Is.False, $"Triangle centroid remained in the overlapped room surface at {centroid}.");
        }
    }

    private static IList CreateList(Type itemType)
    {
        return (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(itemType));
    }

    private static void AddToList(IList list, object value)
    {
        Assert.That(list, Is.Not.Null);
        list.Add(value);
    }

    private static object InvokeValidateLegacy(object scene)
    {
        Type validatorType = GetAssemblyType("LH.Export.LhSceneExportValidator");
        MethodInfo method = validatorType.GetMethod("ValidateLegacy", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        return method.Invoke(null, new[] { scene });
    }

    private static void DestroyObjects(List<GameObject> createdObjects)
    {
        for (int i = 0; i < createdObjects.Count; i++)
        {
            UnityEngine.Object.DestroyImmediate(createdObjects[i]);
        }
    }

    private static object InvokeBuildWindow(Component opening, bool legacyExact)
    {
        Type builderType = GetAssemblyType("LH.Export.LhSceneExportBuilder");
        MethodInfo method = builderType.GetMethod(
            "BuildWindow",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        return method.Invoke(
            null,
            new object[] { opening, Vector3.zero, Quaternion.identity, Vector3.one, legacyExact });
    }

    private static object InvokeBuildLegacy(Vector3 startPoint, Array walls, Array rooms)
    {
        Type builderType = GetAssemblyType("LH.Export.LhSceneExportBuilder");
        MethodInfo method = builderType.GetMethod("BuildLegacy", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        return method.Invoke(null, new object[] { startPoint, walls, rooms });
    }

    private static float GetFirstRoomCeilingPositionY(object scene)
    {
        IList roomData = GetFieldValue<IList>(scene, "roomData");
        object room = roomData[0];
        object ceil = GetFieldValue<object>(room, "ceil");
        object position = GetFieldValue<object>(ceil, "position");
        return Convert.ToSingle(GetFieldValue<object>(position, "y"));
    }

    private static T GetFieldValue<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null);
        return (T)field.GetValue(target);
    }

    private static T GetPropertyValue<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null);
        return (T)property.GetValue(target);
    }

    private static void SetFieldValue(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null);
        field.SetValue(target, value);
    }

    [Serializable]
    private class LegacyContractSnapshot
    {
        public bool hasVersionField;
        public int wallCount;
        public int roomCount;
        public string firstRoomCode;
        public int firstRoomWallCount;
        public bool firstRoomHasFloor;
        public bool firstRoomHasCeil;
        public int firstRoomFurnishCount;
        public string firstFurnitureCode;
        public int firstFurnitureDefectCount;
        public string firstFurnitureFirstDefectMntnCd;
        public string firstFurnitureFirstDefectLocCd;
        public string firstFurnitureFirstDefectMtrlCd;

        public static LegacyContractSnapshot FromScene(object scene)
        {
            IList wallData = GetFieldValue<IList>(scene, "wallData");
            IList roomData = GetFieldValue<IList>(scene, "roomData");
            object firstRoom = roomData[0];
            IList roomWalls = GetFieldValue<IList>(firstRoom, "walls");
            IList furnish = GetFieldValue<IList>(firstRoom, "furnish");
            object firstFurniture = furnish[0];
            IList defects = GetFieldValue<IList>(firstFurniture, "defects");
            object firstDefect = defects[0];

            return new LegacyContractSnapshot
            {
                hasVersionField = scene.GetType().GetField("version", BindingFlags.Public | BindingFlags.Instance) != null,
                wallCount = wallData.Count,
                roomCount = roomData.Count,
                firstRoomCode = GetFieldValue<string>(firstRoom, "code"),
                firstRoomWallCount = roomWalls.Count,
                firstRoomHasFloor = firstRoom.GetType().GetField("floor", BindingFlags.Public | BindingFlags.Instance) != null,
                firstRoomHasCeil = firstRoom.GetType().GetField("ceil", BindingFlags.Public | BindingFlags.Instance) != null,
                firstRoomFurnishCount = furnish.Count,
                firstFurnitureCode = GetFieldValue<string>(firstFurniture, "code"),
                firstFurnitureDefectCount = defects.Count,
                firstFurnitureFirstDefectMntnCd = GetFieldValue<string>(firstDefect, "mntnCd"),
                firstFurnitureFirstDefectLocCd = GetFieldValue<string>(firstDefect, "locCd"),
                firstFurnitureFirstDefectMtrlCd = GetFieldValue<string>(firstDefect, "mtrlCd"),
            };
        }
    }
}
