using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static TestReflection;

public class RoomBaseboardSettingsTests
{
    private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();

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
    public void RoomDataSavedBeforeBaseboardsReadsAsAutoWithNoExclusions()
    {
        Type roomDataType = GetAssemblyType("RoomData");

        object data = JsonUtility.FromJson("{\"roomNameValue\":\"Living\"}", roomDataType);

        Assert.That(roomDataType.GetProperty("BaseboardMode").GetValue(data).ToString(), Is.EqualTo("Auto"));
        Assert.That(GetIds(data, "BaseboardExcludedWallIds"), Is.Empty);
    }

    [Test]
    public void SetBaseboardExcludedWallIds_DropsBlanksAndDuplicatesAndSkipsNoOpChanges()
    {
        object data = Activator.CreateInstance(GetAssemblyType("RoomData"));
        int changeCount = 0;
        Action countChange = () => changeCount++;
        data.GetType().GetEvent("Changed").AddEventHandler(data, countChange);

        Invoke(data, "SetBaseboardExcludedWallIds", new List<string> { "a", "", "b", "a", " " });
        Invoke(data, "SetBaseboardExcludedWallIds", new List<string> { "a", "b" });

        Assert.That(GetIds(data, "BaseboardExcludedWallIds"), Is.EqualTo(new[] { "a", "b" }));
        Assert.That(changeCount, Is.EqualTo(1));
    }

    [Test]
    public void ReplaceBaseboardExcludedWallIds_FollowsReplacedWallsOnly()
    {
        object data = Activator.CreateInstance(GetAssemblyType("RoomData"));
        Invoke(data, "SetBaseboardExcludedWallIds", new List<string> { "a", "keep" });

        Invoke(data, "ReplaceBaseboardExcludedWallIds", new List<string> { "a" }, new List<string> { "b", "c" });
        Invoke(data, "ReplaceBaseboardExcludedWallIds", new List<string> { "x" }, new List<string> { "y" });

        Assert.That(GetIds(data, "BaseboardExcludedWallIds"), Is.EqualTo(new[] { "keep", "b", "c" }));
    }

    [Test]
    public void ReplaceManualWallIds_StillAppendsAddedIdsWhenNothingWasRemoved()
    {
        object data = Activator.CreateInstance(GetAssemblyType("RoomData"));
        Invoke(data, "SetManualWallIds", new List<string> { "a", "b" });

        Invoke(data, "ReplaceManualWallIds", new List<string> { "x" }, new List<string> { "y" });

        Assert.That(GetIds(data, "ManualWallIds"), Is.EqualTo(new[] { "a", "b", "y" }));
    }

    [Test]
    public void ReplaceWallReferences_MovesBaseboardExclusionToTheSplitWalls()
    {
        Type wallType = GetAssemblyType("Wall");
        Component original = CreateWall("Original", wallType, Vector3.zero, new Vector3(4f, 0f, 0f));
        Component firstHalf = CreateWall("FirstHalf", wallType, Vector3.zero, new Vector3(2f, 0f, 0f));
        Component secondHalf = CreateWall("SecondHalf", wallType, new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f));
        Component unrelated = CreateWall("Unrelated", wallType, new Vector3(0f, 0f, 9f), new Vector3(4f, 0f, 9f));
        Component room = CreateManualRoom(wallType);
        Invoke(room, "SetBaseboardExcludedWallIds", new List<string> { WallId(original) });

        object removed = CreateWallList(wallType, original);
        object added = CreateWallList(wallType, firstHalf, secondHalf, unrelated);
        object changed = Invoke(room, "ReplaceWallReferences", removed, added);

        Assert.That(changed, Is.True);
        Assert.That(
            GetIds(room, "BaseboardExcludedWallIds"),
            Is.EqualTo(new[] { WallId(firstHalf), WallId(secondHalf) }));
    }

    // Room walls are exported to the viewer, so a wall the room does not use must not join them when it is split.
    [Test]
    public void ReplaceWallReferences_SplittingAWallOnlyExcludedFromBaseboards_LeavesManualWallsAlone()
    {
        Type wallType = GetAssemblyType("Wall");
        Component roomWall = CreateWall("RoomWall", wallType, new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 3f));
        Component excluded = CreateWall("Excluded", wallType, Vector3.zero, new Vector3(4f, 0f, 0f));
        Component firstHalf = CreateWall("FirstHalf", wallType, Vector3.zero, new Vector3(2f, 0f, 0f));
        Component secondHalf = CreateWall("SecondHalf", wallType, new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f));
        Component room = CreateManualRoom(wallType);
        Invoke(room, "SetManualWallIds", new List<string> { WallId(roomWall) });
        Invoke(room, "SetBaseboardExcludedWallIds", new List<string> { WallId(excluded) });

        Invoke(room, "ReplaceWallReferences", CreateWallList(wallType, excluded), CreateWallList(wallType, firstHalf, secondHalf));

        Assert.That(GetIds(room, "ManualWallIds"), Is.EqualTo(new[] { WallId(roomWall) }));
        Assert.That(GetIds(room, "BaseboardExcludedWallIds"), Is.EqualTo(new[] { WallId(firstHalf), WallId(secondHalf) }));
    }

    [Test]
    public void ReplaceWallReferences_SplittingBothKindsAtOnce_KeepsEachListToItsOwnPieces()
    {
        Type wallType = GetAssemblyType("Wall");
        Component roomWall = CreateWall("RoomWall", wallType, new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 3f));
        Component roomLower = CreateWall("RoomLower", wallType, new Vector3(4f, 0f, 0f), new Vector3(4f, 0f, 1.5f));
        Component roomUpper = CreateWall("RoomUpper", wallType, new Vector3(4f, 0f, 1.5f), new Vector3(4f, 0f, 3f));
        Component excluded = CreateWall("Excluded", wallType, Vector3.zero, new Vector3(4f, 0f, 0f));
        Component excludedLeft = CreateWall("ExcludedLeft", wallType, Vector3.zero, new Vector3(2f, 0f, 0f));
        Component excludedRight = CreateWall("ExcludedRight", wallType, new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 0f));
        Component room = CreateManualRoom(wallType);
        Invoke(room, "SetManualWallIds", new List<string> { WallId(roomWall) });
        Invoke(room, "SetBaseboardExcludedWallIds", new List<string> { WallId(excluded) });

        Invoke(
            room,
            "ReplaceWallReferences",
            CreateWallList(wallType, roomWall, excluded),
            CreateWallList(wallType, roomLower, roomUpper, excludedLeft, excludedRight));

        Assert.That(GetIds(room, "ManualWallIds"), Is.EqualTo(new[] { WallId(roomLower), WallId(roomUpper) }));
        Assert.That(GetIds(room, "BaseboardExcludedWallIds"), Is.EqualTo(new[] { WallId(excludedLeft), WallId(excludedRight) }));
    }

    [Test]
    public void UpdateRoomBaseboard_ReportsChangesOnlyWhenSomethingDiffers()
    {
        Type managerType = GetAssemblyType("RoomManager");
        Type modeType = GetAssemblyType("BaseboardMode");
        GameObject managerObject = new GameObject("RoomManager");
        createdObjects.Add(managerObject);
        Component manager = managerObject.AddComponent(managerType);
        Component room = CreateManualRoom(GetAssemblyType("Wall"));
        object forceOff = Enum.Parse(modeType, "ForceOff");
        List<string> excluded = new List<string> { "w1" };

        object first = Invoke(manager, "UpdateRoomBaseboard", room, forceOff, excluded);
        object second = Invoke(manager, "UpdateRoomBaseboard", room, forceOff, excluded);

        Assert.That(first, Is.True);
        Assert.That(second, Is.False);
        Assert.That(room.GetType().GetProperty("BaseboardMode").GetValue(room), Is.EqualTo(forceOff));
    }

    private Component CreateWall(string name, Type wallType, Vector3 start, Vector3 end)
    {
        GameObject gameObject = new GameObject(name);
        createdObjects.Add(gameObject);
        Component wall = gameObject.AddComponent(wallType);
        object wallData = Activator.CreateInstance(GetAssemblyType("WallData"), start, end, 0.2f, 3f, 1.5f);
        wallType.GetMethod("Initialize").Invoke(wall, new[] { wallData });
        return wall;
    }

    private Component CreateManualRoom(Type wallType)
    {
        Type roomType = GetAssemblyType("Room");
        GameObject gameObject = new GameObject("Room");
        createdObjects.Add(gameObject);
        Component room = gameObject.AddComponent(roomType);
        object emptyWallSet = Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(wallType));
        List<Vector3> polygon = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(4f, 0f, 0f),
            new Vector3(4f, 0f, 3f),
            new Vector3(0f, 0f, 3f),
        };
        Type geometryType = GetAssemblyType("RoomGeometry");
        Type polygonListType = typeof(IReadOnlyList<Vector3>);
        roomType
            .GetMethod("Initialize", new[] { emptyWallSet.GetType(), geometryType, polygonListType, typeof(bool) })
            .Invoke(room, new[] { emptyWallSet, Activator.CreateInstance(geometryType), polygon, (object)true });
        return room;
    }

    private static object CreateWallList(Type wallType, params Component[] walls)
    {
        IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(wallType));
        for (int i = 0; i < walls.Length; i++)
        {
            list.Add(walls[i]);
        }

        return list;
    }

    private static string WallId(Component wall)
    {
        object data = wall.GetType().GetProperty("Data").GetValue(wall);
        return (string)data.GetType().GetProperty("id").GetValue(data);
    }

    private static string[] GetIds(object target, string propertyName)
    {
        IEnumerable ids = (IEnumerable)target.GetType().GetProperty(propertyName).GetValue(target);
        List<string> results = new List<string>();
        foreach (object id in ids)
        {
            results.Add((string)id);
        }

        return results.ToArray();
    }

    private static object Invoke(object target, string methodName, params object[] arguments)
    {
        return target.GetType().GetMethod(methodName).Invoke(target, arguments);
    }
}
