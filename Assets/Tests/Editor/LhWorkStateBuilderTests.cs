using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

public class LhWorkStateBuilderTests
{
    private GameObject wallRoot;
    private GameObject furnitureRoot;

    [SetUp]
    public void SetUp()
    {
        wallRoot = new GameObject("Walls");
        furnitureRoot = new GameObject("FurnitureRoot");
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(wallRoot);
        UnityEngine.Object.DestroyImmediate(furnitureRoot);
    }

    [Test]
    public void Build_CapturesStandaloneWallGeometryAndFlags()
    {
        GameObject wallObject = CreateWallObject("Wall_A", wallRoot.transform);
        ConfigureWall(
            wallObject,
            new Vector3(0f, 0f, 0f),
            new Vector3(2f, 0f, 0f),
            0.2f,
            3f,
            1.5f,
            10,
            11,
            true,
            false,
            false,
            true);

        Type builderType = GetAssemblyType("LhWorkStateBuilder");
        object state = builderType.GetMethod("Build", BindingFlags.Public | BindingFlags.Static)
            ?.Invoke(null, new object[] { wallRoot.transform, null, furnitureRoot.transform });

        IList walls = GetFieldValue<IList>(state, "walls");
        Assert.That(walls, Has.Count.EqualTo(1));
        object wall = walls[0];
        Assert.That(GetFieldValue<string>(wall, "name"), Is.EqualTo("Wall_A"));
        Assert.That(ToVector3(GetFieldValue<object>(wall, "start")), Is.EqualTo(new Vector3(0f, 0f, 0f)));
        Assert.That(ToVector3(GetFieldValue<object>(wall, "end")), Is.EqualTo(new Vector3(2f, 0f, 0f)));
        Assert.That(GetFieldValue<float>(wall, "thickness"), Is.EqualTo(0.2f));
        Assert.That(GetFieldValue<float>(wall, "height"), Is.EqualTo(3f));
        Assert.That(GetFieldValue<float>(wall, "centerY"), Is.EqualTo(1.5f));
        Assert.That(GetFieldValue<int>(wall, "startVertexId"), Is.EqualTo(10));
        Assert.That(GetFieldValue<int>(wall, "endVertexId"), Is.EqualTo(11));
        Assert.That(GetFieldValue<bool>(wall, "suppressStartHandle"), Is.True);
        Assert.That(GetFieldValue<bool>(wall, "suppressEndHandle"), Is.False);
        Assert.That(GetFieldValue<bool>(wall, "startSplitPoint"), Is.False);
        Assert.That(GetFieldValue<bool>(wall, "endSplitPoint"), Is.True);
    }

    [Test]
    public void Build_SkipsWallPreview()
    {
        GameObject wallObject = CreateWallObject("WallPreview", wallRoot.transform);
        ConfigureWall(
            wallObject,
            new Vector3(0f, 0f, 0f),
            new Vector3(2f, 0f, 0f),
            0.2f,
            3f,
            1.5f,
            1,
            2,
            false,
            false,
            false,
            false);

        object state = BuildState(null);

        Assert.That(GetFieldValue<IList>(state, "walls"), Is.Empty);
    }

    [Test]
    public void Build_CollapsesOpeningContainerAndCapturesOpeningData()
    {
        GameObject containerObject = CreateOpeningContainer(
            "Wall_With_Opening",
            wallRoot.transform,
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            0.25f,
            3.2f,
            1.6f,
            100,
            101);
        GameObject firstSegment = CreateWallObject("Segment_A", containerObject.transform);
        ConfigureWall(firstSegment, new Vector3(0f, 0f, 0f), new Vector3(1.5f, 0f, 0f), 0.25f, 3.2f, 1.6f, 100, 200, false, true, false, true);
        SetWallId(firstSegment, "segment-a");
        GameObject secondSegment = CreateWallObject("Segment_B", containerObject.transform);
        ConfigureWall(secondSegment, new Vector3(2.5f, 0f, 0f), new Vector3(4f, 0f, 0f), 0.25f, 3.2f, 1.6f, 201, 101, true, false, true, false);
        SetWallId(secondSegment, "segment-b");
        CreateOpening(
            containerObject.transform,
            containerObject.GetComponent(GetAssemblyType("WallOpeningContainer")),
            "Door",
            "hinged-door",
            string.Empty,
            true,
            false,
            2f,
            0.9f,
            2.1f,
            0.05f,
            0.1f);
        Component openingComponent = containerObject.GetComponentInChildren(GetAssemblyType("WallOpening"), true);
        Type facingModeType = GetAssemblyType("OpeningFacingMode");
        openingComponent.GetType().GetMethod("SetFacingMode").Invoke(openingComponent, new[] { Enum.Parse(facingModeType, "Flipped") });

        object state = BuildState(null);

        IList walls = GetFieldValue<IList>(state, "walls");
        Assert.That(walls, Has.Count.EqualTo(1));
        object wall = walls[0];
        Assert.That(GetFieldValue<string>(wall, "id"), Is.EqualTo("segment-a"));
        Assert.That(GetFieldValue<string>(wall, "name"), Is.EqualTo("Wall_With_Opening"));
        Assert.That(ToVector3(GetFieldValue<object>(wall, "start")), Is.EqualTo(new Vector3(0f, 0f, 0f)));
        Assert.That(ToVector3(GetFieldValue<object>(wall, "end")), Is.EqualTo(new Vector3(4f, 0f, 0f)));
        Assert.That(GetFieldValue<float>(wall, "thickness"), Is.EqualTo(0.25f));
        Assert.That(GetFieldValue<float>(wall, "height"), Is.EqualTo(3.2f));
        Assert.That(GetFieldValue<float>(wall, "centerY"), Is.EqualTo(1.6f));
        Assert.That(GetFieldValue<int>(wall, "startVertexId"), Is.EqualTo(100));
        Assert.That(GetFieldValue<int>(wall, "endVertexId"), Is.EqualTo(101));

        IList openings = GetFieldValue<IList>(wall, "openings");
        Assert.That(openings, Has.Count.EqualTo(1));
        object opening = openings[0];
        Assert.That(GetFieldValue<string>(opening, "type"), Is.EqualTo("Door"));
        Assert.That(GetFieldValue<string>(opening, "doorTypeKey"), Is.EqualTo("hinged-door"));
        Assert.That(GetFieldValue<bool>(opening, "doorOpensRight"), Is.True);
        Assert.That(GetFieldValue<int>(opening, "facingMode"), Is.EqualTo(2));
        Assert.That(GetFieldValue<float>(opening, "centerDistance"), Is.EqualTo(2f));
        Assert.That(GetFieldValue<float>(opening, "width"), Is.EqualTo(0.9f));
        Assert.That(GetFieldValue<float>(opening, "height"), Is.EqualTo(2.1f));
        Assert.That(GetFieldValue<float>(opening, "depth"), Is.EqualTo(0.05f));
        Assert.That(GetFieldValue<float>(opening, "bottomY"), Is.EqualTo(0.1f));
    }

    [Test]
    public void Build_NormalizesRoomWallIdsForCollapsedOpeningContainer()
    {
        GameObject containerObject = CreateOpeningContainer(
            "Wall_With_Opening",
            wallRoot.transform,
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            0.25f,
            3.2f,
            1.6f,
            100,
            101);
        GameObject firstSegment = CreateWallObject("Segment_A", containerObject.transform);
        ConfigureWall(firstSegment, new Vector3(0f, 0f, 0f), new Vector3(1.5f, 0f, 0f), 0.25f, 3.2f, 1.6f, 100, 200, false, false, false, false);
        SetWallId(firstSegment, "segment-a");
        GameObject secondSegment = CreateWallObject("Segment_B", containerObject.transform);
        ConfigureWall(secondSegment, new Vector3(2.5f, 0f, 0f), new Vector3(4f, 0f, 0f), 0.25f, 3.2f, 1.6f, 201, 101, false, false, false, false);
        SetWallId(secondSegment, "segment-b");
        object roomManager = CreateRoomManagerWithRoom(
            furnitureRoot.transform,
            new[] { "segment-b", "segment-a", "segment-b", "external-wall" },
            new[] { "segment-a", "segment-b", "segment-a" });

        object state = BuildState(roomManager);

        IList rooms = GetFieldValue<IList>(state, "rooms");
        Assert.That(rooms, Has.Count.EqualTo(1));
        object room = rooms[0];
        CollectionAssert.AreEqual(new[] { "segment-a" }, ToStringArray(GetFieldValue<IList>(room, "wallIds")));
        CollectionAssert.AreEqual(new[] { "segment-a" }, ToStringArray(GetFieldValue<IList>(room, "manualWallIds")));
    }

    [Test]
    public void Build_SavesBaseboardModeAndCollapsesExcludedSegmentIds()
    {
        GameObject containerObject = CreateOpeningContainer(
            "Wall_With_Opening",
            wallRoot.transform,
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            0.25f,
            3.2f,
            1.6f,
            100,
            101);
        GameObject firstSegment = CreateWallObject("Segment_A", containerObject.transform);
        ConfigureWall(firstSegment, new Vector3(0f, 0f, 0f), new Vector3(1.5f, 0f, 0f), 0.25f, 3.2f, 1.6f, 100, 200, false, false, false, false);
        SetWallId(firstSegment, "segment-a");
        GameObject secondSegment = CreateWallObject("Segment_B", containerObject.transform);
        ConfigureWall(secondSegment, new Vector3(2.5f, 0f, 0f), new Vector3(4f, 0f, 0f), 0.25f, 3.2f, 1.6f, 201, 101, false, false, false, false);
        SetWallId(secondSegment, "segment-b");
        object roomManager = CreateRoomManagerWithRoom(furnitureRoot.transform, new string[0], new string[0]);
        object roomData = GetProperty<object>(((IList)GetAssemblyType("RoomManager")
            .GetField("allRooms", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(roomManager))[0], "Data");
        roomData.GetType().GetProperty("BaseboardMode")
            .SetValue(roomData, Enum.Parse(GetAssemblyType("BaseboardMode"), "ForceOff"));
        roomData.GetType().GetMethod("SetBaseboardExcludedWallIds")
            .Invoke(roomData, new object[] { new[] { "segment-b", "segment-a", "external-wall" } });

        object state = BuildState(roomManager);

        object room = GetFieldValue<IList>(state, "rooms")[0];
        Assert.That(GetFieldValue<int>(room, "baseboardMode"), Is.EqualTo(2));
        CollectionAssert.AreEqual(new[] { "segment-a" }, ToStringArray(GetFieldValue<IList>(room, "baseboardExcludedWallIds")));
    }

    [Test]
    public void Build_ResolvesFurnitureRoomByCoordinates_WhenCurrentRoomIsStale()
    {
        Component staleRoom = CreateRoom(
            "Storage",
            "Storage Room",
            "918",
            new[]
            {
                new Vector3(10f, 0f, 10f),
                new Vector3(12f, 0f, 10f),
                new Vector3(12f, 0f, 12f),
                new Vector3(10f, 0f, 12f),
            });
        CreateRoom(
            "Bathroom",
            "Bathroom 1",
            "901",
            new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                new Vector3(2f, 0f, 2f),
                new Vector3(0f, 0f, 2f),
            });
        Component furniture = CreateFurniture(
            "BT001",
            new Vector3(1f, 0f, 1f),
            staleRoom,
            CreateFurnitureDefect("918", "2", "001"));

        object state = BuildState(null);

        IList furnitureItems = GetFieldValue<IList>(state, "furniture");
        Assert.That(furnitureItems, Has.Count.EqualTo(1));
        object furnitureDto = furnitureItems[0];
        Assert.That(GetFieldValue<string>(furnitureDto, "name"), Is.EqualTo("BT001"));
        Assert.That(GetFieldValue<string>(furnitureDto, "roomName"), Is.EqualTo("Bathroom 1"));
        IList defects = GetFieldValue<IList>(furnitureDto, "defects");
        Assert.That(defects, Has.Count.EqualTo(1));
        Assert.That(GetFieldValue<string>(defects[0], "mntnCd"), Is.EqualTo("901"));
        Assert.That(GetProperty<object>(furniture, "CurrentRoom"), Is.Not.EqualTo(staleRoom));
    }

    [Test]
    public void Build_KeepsCurrentRoom_WhenFurnitureIsStillInsideIt()
    {
        Component livingRoom = CreateRoom(
            "Living",
            "Living Room",
            "910",
            new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(10f, 0f, 0f),
                new Vector3(10f, 0f, 10f),
                new Vector3(0f, 0f, 10f),
            });
        CreateRoom(
            "Closet",
            "Closet 1",
            "911",
            new[]
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(2f, 0f, 0f),
                new Vector3(2f, 0f, 2f),
                new Vector3(0f, 0f, 2f),
            });
        Component furniture = CreateFurniture(
            "BT001",
            new Vector3(1f, 0f, 1f),
            livingRoom,
            CreateFurnitureDefect("910", "2", "001"));

        object state = BuildState(null);

        object furnitureDto = GetFieldValue<IList>(state, "furniture")[0];
        Assert.That(GetFieldValue<string>(furnitureDto, "roomName"), Is.EqualTo("Living Room"));
        IList defects = GetFieldValue<IList>(furnitureDto, "defects");
        Assert.That(GetFieldValue<string>(defects[0], "mntnCd"), Is.EqualTo("910"));
        Assert.That(GetProperty<object>(furniture, "CurrentRoom"), Is.EqualTo(livingRoom));
    }

    private object BuildState(object roomManager)
    {
        Type builderType = GetAssemblyType("LhWorkStateBuilder");
        return builderType.GetMethod("Build", BindingFlags.Public | BindingFlags.Static)
            ?.Invoke(null, new[] { wallRoot.transform, roomManager, furnitureRoot.transform });
    }

    private static GameObject CreateWallObject(string name, Transform parent)
    {
        Type factoryType = GetAssemblyType("WallObjectFactory");
        Type visualStateType = GetAssemblyType("WallVisualState");
        MethodInfo method = factoryType.GetMethod("CreateWallObject", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        return (GameObject)method.Invoke(null, new[] { name, parent, null, Activator.CreateInstance(visualStateType) });
    }

    private static void ConfigureWall(
        GameObject wallObject,
        Vector3 start,
        Vector3 end,
        float thickness,
        float height,
        float centerY,
        int startVertexId,
        int endVertexId,
        bool suppressStartHandle,
        bool suppressEndHandle,
        bool startSplitPoint,
        bool endSplitPoint)
    {
        Type wallDataType = GetAssemblyType("WallData");
        object wallData = Activator.CreateInstance(wallDataType, start, end, thickness, height, centerY);
        Type factoryType = GetAssemblyType("WallObjectFactory");
        MethodInfo method = factoryType.GetMethod("ConfigureWall", BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null);
        method.Invoke(
            null,
            new[]
            {
                wallObject,
                wallData,
                startVertexId,
                endVertexId,
                suppressStartHandle,
                suppressEndHandle,
                startSplitPoint,
                endSplitPoint,
                0.01f,
                null,
                false,
            });
    }

    private static GameObject CreateOpeningContainer(
        string name,
        Transform parent,
        Vector3 start,
        Vector3 end,
        float thickness,
        float height,
        float centerY,
        int startVertexId,
        int endVertexId)
    {
        Type containerType = GetAssemblyType("WallOpeningContainer");
        Type visualStateType = GetAssemblyType("WallVisualState");
        GameObject containerObject = new GameObject(name);
        containerObject.transform.SetParent(parent, false);
        object container = containerObject.AddComponent(containerType);
        MethodInfo initialize = containerType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance);
        Assert.That(initialize, Is.Not.Null);
        initialize.Invoke(
            container,
            new[]
            {
                start,
                end,
                thickness,
                height,
                centerY,
                Activator.CreateInstance(visualStateType),
                startVertexId,
                endVertexId,
                false,
                false,
                false,
                false,
            });
        return containerObject;
    }

    private static void CreateOpening(
        Transform parent,
        object container,
        string typeName,
        string doorTypeKey,
        string windowTypeKey,
        bool doorOpensRight,
        bool doorVerticalFlip,
        float centerDistance,
        float width,
        float height,
        float depth,
        float bottomY)
    {
        Type openingType = GetAssemblyType("WallOpening");
        Type placementManagerType = GetAssemblyType("WallOpeningPlacementManager");
        Type enumType = placementManagerType.GetNestedType("OpeningPlacementType", BindingFlags.Public);
        Assert.That(enumType, Is.Not.Null);
        GameObject openingObject = new GameObject("Opening");
        openingObject.transform.SetParent(parent, false);
        object opening = openingObject.AddComponent(openingType);
        MethodInfo initialize = openingType.GetMethod("Initialize", BindingFlags.Public | BindingFlags.Instance);
        Assert.That(initialize, Is.Not.Null);
        initialize.Invoke(
            opening,
            new[]
            {
                null,
                container,
                Enum.Parse(enumType, typeName),
                doorTypeKey,
                windowTypeKey,
                doorOpensRight,
                doorVerticalFlip,
                centerDistance,
                width,
                height,
                depth,
                bottomY,
            });
    }

    private static void SetWallId(GameObject wallObject, string id)
    {
        object wall = wallObject.GetComponent(GetAssemblyType("Wall"));
        object data = wall.GetType().GetProperty("Data", BindingFlags.Public | BindingFlags.Instance)?.GetValue(wall);
        Assert.That(data, Is.Not.Null);
        PropertyInfo idProperty = data.GetType().GetProperty("id", BindingFlags.Public | BindingFlags.Instance);
        Assert.That(idProperty, Is.Not.Null);
        idProperty.SetValue(data, id);
    }

    private static object CreateRoomManagerWithRoom(Transform parent, IEnumerable<string> wallIds, IEnumerable<string> manualWallIds)
    {
        Type roomManagerType = GetAssemblyType("RoomManager");
        Type roomType = GetAssemblyType("Room");
        GameObject roomManagerObject = new GameObject("RoomManager");
        roomManagerObject.transform.SetParent(parent, false);
        object roomManager = roomManagerObject.AddComponent(roomManagerType);
        GameObject roomObject = new GameObject("Room_A");
        roomObject.transform.SetParent(parent, false);
        object room = roomObject.AddComponent(roomType);
        object data = roomType.GetProperty("Data", BindingFlags.Public | BindingFlags.Instance)?.GetValue(room);
        Assert.That(data, Is.Not.Null);
        data.GetType().GetMethod("SetWallIds", BindingFlags.Public | BindingFlags.Instance)
            ?.Invoke(data, new object[] { wallIds });
        data.GetType().GetMethod("SetManualWallIds", BindingFlags.Public | BindingFlags.Instance)
            ?.Invoke(data, new object[] { manualWallIds });

        FieldInfo allRoomsField = roomManagerType.GetField("allRooms", BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(allRoomsField, Is.Not.Null);
        IList allRooms = (IList)allRoomsField.GetValue(roomManager);
        allRooms.Add(room);
        return roomManager;
    }

    private Component CreateRoom(string objectName, string roomName, string roomCode, IReadOnlyList<Vector3> polygon)
    {
        Type roomType = GetAssemblyType("Room");
        Type roomGeometryType = GetAssemblyType("RoomGeometry");
        GameObject roomObject = new GameObject(objectName);
        roomObject.transform.SetParent(furnitureRoot.transform, false);
        Component room = roomObject.AddComponent(roomType);
        object wallSet = CreateWallSet(GetAssemblyType("Wall"));
        object geometry = Activator.CreateInstance(roomGeometryType);
        roomGeometryType.GetField("Center")?.SetValue(geometry, Vector3.zero);
        roomGeometryType.GetField("Area")?.SetValue(geometry, 4f);
        roomGeometryType.GetField("WallCount")?.SetValue(geometry, 4);
        roomType.GetMethod("Initialize", new[] { wallSet.GetType(), roomGeometryType, typeof(IReadOnlyList<Vector3>), typeof(bool) })
            ?.Invoke(room, new[] { wallSet, geometry, polygon, true });
        roomType.GetMethod("SetRoomName")?.Invoke(room, new object[] { roomName });
        roomType.GetMethod("SetRoomCode")?.Invoke(room, new object[] { roomCode });
        return room;
    }

    private Component CreateFurniture(
        string objectName,
        Vector3 position,
        Component currentRoom,
        params object[] defects)
    {
        Type furnitureType = GetAssemblyType("FurnitureInstance");
        Type defectType = GetAssemblyType("FurnitureDefectCatalogEntry");
        GameObject furnitureObject = new GameObject(objectName);
        furnitureObject.transform.SetParent(furnitureRoot.transform, false);
        furnitureObject.transform.position = position;
        Component furniture = furnitureObject.AddComponent(furnitureType);
        Array typedDefects = Array.CreateInstance(defectType, defects != null ? defects.Length : 0);
        if (defects != null)
        {
            for (int i = 0; i < defects.Length; i++)
            {
                typedDefects.SetValue(defects[i], i);
            }
        }

        furnitureType.GetMethod("SetPlaced", BindingFlags.Public | BindingFlags.Instance)
            ?.Invoke(furniture, new object[] { true });
        furnitureType.GetMethod("SetCurrentRoom", BindingFlags.Public | BindingFlags.Instance)
            ?.Invoke(furniture, new object[] { currentRoom });
        furnitureType.GetMethod("SetExportDefects", BindingFlags.Public | BindingFlags.Instance)
            ?.Invoke(furniture, new object[] { typedDefects });
        return furniture;
    }

    private static object CreateFurnitureDefect(string mntnCd, string locCd, string mtrlCd)
    {
        Type defectType = GetAssemblyType("FurnitureDefectCatalogEntry");
        object defect = Activator.CreateInstance(defectType);
        defectType.GetField("mntnCd", BindingFlags.Public | BindingFlags.Instance)?.SetValue(defect, mntnCd);
        defectType.GetField("locCd", BindingFlags.Public | BindingFlags.Instance)?.SetValue(defect, locCd);
        defectType.GetField("mtrlCd", BindingFlags.Public | BindingFlags.Instance)?.SetValue(defect, mtrlCd);
        return defect;
    }

    private static object CreateWallSet(Type wallType, params Component[] walls)
    {
        Type wallSetType = typeof(HashSet<>).MakeGenericType(wallType);
        object wallSet = Activator.CreateInstance(wallSetType);
        MethodInfo addMethod = wallSetType.GetMethod("Add");
        Assert.That(addMethod, Is.Not.Null);

        for (int i = 0; i < walls.Length; i++)
        {
            addMethod.Invoke(wallSet, new object[] { walls[i] });
        }

        return wallSet;
    }

    private static string[] ToStringArray(IList values)
    {
        List<string> results = new List<string>();
        for (int i = 0; i < values.Count; i++)
        {
            results.Add((string)values[i]);
        }

        return results.ToArray();
    }

    private static Vector3 ToVector3(object target)
    {
        return (Vector3)target.GetType()
            .GetMethod("ToVector3", BindingFlags.Public | BindingFlags.Instance)
            ?.Invoke(target, null);
    }

    private static T GetProperty<T>(object target, string propertyName)
    {
        PropertyInfo property = target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null);
        return (T)property.GetValue(target);
    }

    private static T GetFieldValue<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null);
        return (T)field.GetValue(target);
    }
}
