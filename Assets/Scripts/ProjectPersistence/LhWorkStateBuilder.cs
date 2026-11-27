using System.Collections.Generic;
using UnityEngine;

// Reads the scene into a LhWorkStateSceneSnapshot and lets LhWorkStateAssembler build the saved state. Two side
// effects of saving stay here: reading Wall.Data gives a wall without an id a new one, and placed furniture is
// moved to the room it now stands in. That room, decided by FurnitureRoomResolver from the live footprint, is what
// gets saved; the point-only repair of saved data runs on load only.
public static class LhWorkStateBuilder
{
    public static LhWorkStateDto Build(Transform wallRoot, RoomManager roomManager, Transform furnitureRoot)
    {
        var snapshot = new LhWorkStateSceneSnapshot();
        CollectWalls(wallRoot, snapshot.Walls);
        CollectRooms(roomManager, snapshot.Rooms);
        CollectFurniture(furnitureRoot, roomManager, snapshot.Furniture);
        return LhWorkStateAssembler.Build(snapshot);
    }

    private static void CollectWalls(Transform wallRoot, List<LhWorkStateWallSource> results)
    {
        var walls = new List<Wall>();
        var collectedRoots = new HashSet<Transform>();
        WallHierarchyUtility.CollectWalls(wallRoot, walls, true);
        for (int i = 0; i < walls.Count; i++)
        {
            Wall wall = walls[i];
            if (wall == null)
            {
                continue;
            }

            WallOpeningContainer container = wall.GetComponentInParent<WallOpeningContainer>();
            Transform root = container != null ? container.transform : wall.transform;
            if (root == null || !collectedRoots.Add(root) || IsPreviewWall(root))
            {
                continue;
            }

            results.Add(container != null ? ReadContainer(container) : ReadWall(wall));
        }
    }

    private static LhWorkStateWallSource ReadWall(Wall wall)
    {
        return new LhWorkStateWallSource
        {
            Name = wall.name ?? string.Empty,
            Wall = wall.Data,
            StartVertexId = wall.StartVertexId,
            EndVertexId = wall.EndVertexId,
            SuppressStartHandle = wall.SuppressStartHandle,
            SuppressEndHandle = wall.SuppressEndHandle,
            StartSplitPoint = wall.IsStartSplitPoint,
            EndSplitPoint = wall.IsEndSplitPoint,
        };
    }

    private static LhWorkStateWallSource ReadContainer(WallOpeningContainer container)
    {
        var source = new LhWorkStateWallSource
        {
            Name = container.name ?? string.Empty,
            IsContainer = true,
            Container = container.Data,
        };

        Wall[] segments = container.GetComponentsInChildren<Wall>(true);
        for (int i = 0; i < segments.Length; i++)
        {
            source.SegmentWalls.Add(segments[i] != null ? segments[i].Data : null);
        }

        WallOpening[] openings = container.GetComponentsInChildren<WallOpening>(true);
        for (int i = 0; i < openings.Length; i++)
        {
            if (openings[i] != null)
            {
                source.Openings.Add(openings[i].Data);
            }
        }

        return source;
    }

    private static void CollectRooms(RoomManager roomManager, List<LhWorkStateRoomSource> results)
    {
        if (roomManager == null)
        {
            return;
        }

        List<Room> rooms = roomManager.GetAllRooms();
        for (int i = 0; i < rooms.Count; i++)
        {
            Room room = rooms[i];
            if (room != null)
            {
                results.Add(new LhWorkStateRoomSource { Data = room.Data, ObjectName = room.name ?? string.Empty });
            }
        }
    }

    private static void CollectFurniture(Transform furnitureRoot, RoomManager roomManager, List<LhWorkStateFurnitureSource> results)
    {
        if (furnitureRoot == null)
        {
            return;
        }

        FurnitureInstance[] instances = furnitureRoot.GetComponentsInChildren<FurnitureInstance>(true);
        for (int i = 0; i < instances.Length; i++)
        {
            FurnitureInstance instance = instances[i];
            if (instance == null || !instance.IsPlaced)
            {
                continue;
            }

            Room currentRoom = FurnitureRoomResolver.Resolve(instance, CollectRoomCandidates(roomManager)) ?? instance.CurrentRoom;
            if (currentRoom != null && currentRoom != instance.CurrentRoom)
            {
                instance.SetCurrentRoom(currentRoom);
            }

            var source = new LhWorkStateFurnitureSource
            {
                CatalogCode = instance.CatalogCode ?? string.Empty,
                ExportCode = instance.ExportCode ?? string.Empty,
                NativeCode = instance.NativeCode ?? string.Empty,
                Name = instance.name ?? string.Empty,
                FurnishLocationCode = instance.FurnishLocationCode ?? string.Empty,
                Position = instance.transform.position,
                EulerAngles = instance.transform.eulerAngles,
                LocalScale = instance.transform.localScale,
                IsPlaced = instance.IsPlaced,
                RoomName = currentRoom != null ? LhWorkStateAssembler.RoomDisplayName(currentRoom.RoomName, currentRoom.name) : string.Empty,
                RoomCode = RoomCodeResolver.Resolve(currentRoom),
            };

            if (instance.ExportDefects != null)
            {
                source.Defects.AddRange(instance.ExportDefects);
            }

            results.Add(source);
        }
    }

    // The furniture may stand in a room the manager does not list yet, so active scene rooms are candidates too.
    private static List<Room> CollectRoomCandidates(RoomManager roomManager)
    {
        var results = new List<Room>();
        if (roomManager != null)
        {
            List<Room> managerRooms = roomManager.GetAllRooms();
            if (managerRooms != null)
            {
                for (int i = 0; i < managerRooms.Count; i++)
                {
                    AddUniqueRoom(results, managerRooms[i]);
                }
            }
        }

        Room[] sceneRooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sceneRooms.Length; i++)
        {
            AddUniqueRoom(results, sceneRooms[i]);
        }

        return results;
    }

    private static void AddUniqueRoom(List<Room> rooms, Room room)
    {
        if (room != null && !rooms.Contains(room))
        {
            rooms.Add(room);
        }
    }

    private static bool IsPreviewWall(Transform root)
    {
        return string.Equals(root.name, "WallPreview", System.StringComparison.OrdinalIgnoreCase);
    }
}
