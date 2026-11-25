using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using static TestReflection;

public class RoomBaseboardWallListTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();
    private Component controller;
    private Component room;
    private Component boundaryWall;
    private Component farWall;

    [SetUp]
    public void SetUp()
    {
        Transform wallRoot = CreateObject("Walls").transform;
        boundaryWall = CreateWall("Wall_A", "wall-a", wallRoot, Vector3.zero, new Vector3(4f, 0f, 0f));
        farWall = CreateWall("Wall_B", "wall-b", wallRoot, new Vector3(0f, 0f, 10f), new Vector3(4f, 0f, 10f));
        room = CreateRoom();

        Component roomManager = CreateObject("RoomManager").AddComponent(GetAssemblyType("RoomManager"));
        Component baseboardManager = CreateObject("BaseboardManager").AddComponent(GetAssemblyType("BaseboardManager"));
        SetField(baseboardManager, "wallRoot", wallRoot);
        SetField(baseboardManager, "roomManager", roomManager);

        RectTransform toggleContainer = CreateObject("ToggleContainer").AddComponent<RectTransform>();
        GameObject templateObject = new GameObject("_WallToggleTemplate", typeof(RectTransform), typeof(Toggle));
        createdObjects.Add(templateObject);
        templateObject.transform.SetParent(toggleContainer, false);
        templateObject.SetActive(false);

        controller = CreateObject("RoomWallAuthoringPanel").AddComponent(GetAssemblyType("RoomWallAuthoringPanelController"));
        SetField(controller, "wallRoot", wallRoot);
        SetField(controller, "wallToggleContainer", toggleContainer);
        SetField(controller, "wallToggleTemplate", templateObject.GetComponent<Toggle>());
        SetField(controller, "roomManager", roomManager);
        SetField(controller, "baseboardManager", baseboardManager);
        InvokePrivate(controller, "HandleSelectedRoomChanged", room);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                UnityEngine.Object.DestroyImmediate(createdObjects[i]);
            }
        }

        createdObjects.Clear();
    }

    [Test]
    public void BaseboardMode_ListsOnlyWallsAlongTheRoomAndShowsThemOn()
    {
        SetBaseboardListMode(true);

        Assert.That(WallItems().Count, Is.EqualTo(1));
        Assert.That(IsWallSelected(boundaryWall), Is.True);
        Assert.That(IsWallSelected(farWall), Is.False);
    }

    [Test]
    public void BaseboardMode_TogglingAWallOffStoresAnExclusionAndBackOnClearsIt()
    {
        SetBaseboardListMode(true);

        ToggleFirstItem(false);

        Assert.That(ExcludedIds(), Is.EqualTo(new[] { "wall-a" }));
        Assert.That(IsWallSelected(boundaryWall), Is.False);

        ToggleFirstItem(true);

        Assert.That(ExcludedIds(), Is.Empty);
        Assert.That(IsWallSelected(boundaryWall), Is.True);
    }

    [Test]
    public void LeavingBaseboardMode_RestoresTheMembershipList()
    {
        SetBaseboardListMode(true);
        SetBaseboardListMode(false);

        Assert.That(WallItems().Count, Is.EqualTo(2));
        Assert.That(IsWallSelected(boundaryWall), Is.False, "The manual room owns no walls, so nothing is selected.");
    }

    private void SetBaseboardListMode(bool enabled)
    {
        controller.GetType().GetMethod("SetBaseboardListMode").Invoke(controller, new object[] { enabled });
    }

    // The test does not run Awake, so RoomsChanged is relayed by hand like the scene subscription would.
    private void ToggleFirstItem(bool value)
    {
        InvokePrivate(controller, "HandleWallToggleChanged", WallItems()[0], value);
        InvokePrivate(controller, "HandleRoomsChanged");
    }

    private IList WallItems()
    {
        return (IList)controller.GetType().GetField("wallItems", PrivateInstance).GetValue(controller);
    }

    private bool IsWallSelected(Component wall)
    {
        return (bool)controller.GetType().GetMethod("IsWallSelectedForAuthoring").Invoke(controller, new object[] { wall });
    }

    private string[] ExcludedIds()
    {
        List<string> ids = new List<string>();
        foreach (object id in (IEnumerable)room.GetType().GetProperty("BaseboardExcludedWallIds").GetValue(room))
        {
            ids.Add((string)id);
        }

        return ids.ToArray();
    }

    private GameObject CreateObject(string name)
    {
        GameObject gameObject = new GameObject(name);
        createdObjects.Add(gameObject);
        return gameObject;
    }

    private Component CreateWall(string name, string id, Transform parent, Vector3 start, Vector3 end)
    {
        Type wallType = GetAssemblyType("Wall");
        Type wallDataType = GetAssemblyType("WallData");
        GameObject wallObject = CreateObject(name);
        wallObject.transform.SetParent(parent, false);
        Component wall = wallObject.AddComponent(wallType);
        object wallData = Activator.CreateInstance(wallDataType, start, end, 0.2f, 3f, 1.5f);
        wallType.GetMethod("Initialize").Invoke(wall, new[] { wallData });
        object data = wallType.GetProperty("Data").GetValue(wall);
        wallDataType.GetProperty("id").SetValue(data, id);
        return wall;
    }

    private Component CreateRoom()
    {
        Type roomType = GetAssemblyType("Room");
        Type wallType = GetAssemblyType("Wall");
        Type geometryType = GetAssemblyType("RoomGeometry");
        Component created = CreateObject("Room").AddComponent(roomType);
        object emptyWallSet = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(wallType));
        List<Vector3> polygon = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            new Vector3(4f, 0f, 3f),
            new Vector3(0f, 0f, 3f),
        };
        roomType
            .GetMethod("Initialize", new[] { emptyWallSet.GetType(), geometryType, typeof(IReadOnlyList<Vector3>), typeof(bool) })
            .Invoke(created, new[] { emptyWallSet, Activator.CreateInstance(geometryType), polygon, (object)true });
        return created;
    }

    private static void SetField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName, PrivateInstance);
        Assert.That(field, Is.Not.Null, fieldName);
        field.SetValue(target, value);
    }

    private static void InvokePrivate(object target, string methodName, params object[] arguments)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, PrivateInstance);
        Assert.That(method, Is.Not.Null, methodName);
        method.Invoke(target, arguments);
    }
}
