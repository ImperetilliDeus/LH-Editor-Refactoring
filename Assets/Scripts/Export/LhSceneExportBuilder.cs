using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    // Reads the scene into a LhSceneExportSnapshot and lets LhSceneExportAssembler build the viewer export with
    // Unity's own rotation maths. Scene-only work stays here: walking the wall hierarchy, the furniture search
    // and its room assignment, transforms, and the catalog, room manager and room-code lookups.
    public static class LhSceneExportBuilder
    {
        public enum ExportMode
        {
            Extended = 0,
            LegacyExact = 1,
        }

        public static LhSceneDto Build(Vector3 startPoint, IEnumerable<Wall> walls, IEnumerable<Room> rooms)
        {
            return LhSceneExportAssembler.Build(CreateSnapshot(startPoint, walls, rooms), UnityExportRotationMath.Instance);
        }

        public static LhLegacySceneDto BuildLegacy(Vector3 startPoint, IEnumerable<Wall> walls, IEnumerable<Room> rooms)
        {
            return LhSceneExportAssembler.BuildLegacy(CreateSnapshot(startPoint, walls, rooms), UnityExportRotationMath.Instance);
        }

        public static List<string> CollectLegacyWarnings(IEnumerable<Wall> walls)
        {
            var snapshot = new LhSceneExportSnapshot();
            foreach (Transform root in CollectExportRoots(walls))
            {
                snapshot.Walls.Add(new LhExportWallSource { Name = root.name });
            }

            return LhSceneExportAssembler.CollectLegacyWarnings(snapshot);
        }

        public static LhSceneExportSnapshot CreateSnapshot(Vector3 startPoint, IEnumerable<Wall> walls, IEnumerable<Room> rooms)
        {
            var snapshot = new LhSceneExportSnapshot { StartPoint = startPoint };
            var rootIndices = new Dictionary<Transform, int>();
            foreach (Transform root in CollectExportRoots(walls))
            {
                rootIndices[root] = snapshot.Walls.Count;
                snapshot.Walls.Add(ReadWall(root));
            }

            List<Room> roomList = CollectRooms(rooms);
            Dictionary<Room, List<FurnitureInstance>> furnitureByRoom = CollectFurnitureByRoom(roomList);
            for (int i = 0; i < roomList.Count; i++)
            {
                snapshot.Rooms.Add(ReadRoom(roomList[i], rootIndices, furnitureByRoom));
            }

            DrawManager drawManager = Object.FindFirstObjectByType<DrawManager>();
            if (drawManager != null)
            {
                snapshot.DefaultWallTopY = drawManager.DefaultWallTopY;
            }

            snapshot.Baseboard = ReadBaseboardSettings();

            RoomManager roomManager = RoomManager.Instance;
            if (roomManager != null)
            {
                snapshot.TextureDefaults = new LhExportTextureDefaults
                {
                    Wall = roomManager.DefaultWallTextureCode,
                    Floor = roomManager.DefaultFloorTextureCode,
                    Ceiling = roomManager.DefaultCeilingTextureCode,
                };
            }

            return snapshot;
        }

        // A wall line with openings exports as one root holding its segment walls; other walls are their own root.
        // The rules the scene's baseboard view uses, so the export carries the boards the editor shows.
        private static LhExportBaseboardSettings ReadBaseboardSettings()
        {
            BaseboardManager manager = Object.FindFirstObjectByType<BaseboardManager>();
            bool created = false;
            BaseboardSettings settings = manager != null && manager.Settings != null
                ? manager.Settings
                : BaseboardSettings.LoadOrCreateDefault(out created);
            var result = new LhExportBaseboardSettings
            {
                Height = settings.Height,
                Thickness = settings.Thickness,
                DoorCutMargin = settings.DoorCutMargin,
                ThresholdWidth = settings.ThresholdWidth,
                ThresholdHeight = settings.ThresholdHeight,
                DoorSillHeight = settings.DoorSillHeight,
            };
            result.ExcludedRoomTypeKeywords.AddRange(settings.ExcludedRoomTypeKeywords);
            result.EntranceRoomTypeKeywords.AddRange(settings.EntranceRoomTypeKeywords);
            result.DoorSillRoomTypeKeywords.AddRange(settings.DoorSillRoomTypeKeywords);
            result.WallFinishRules.AddRange(settings.WallFinishRules);
            if (created)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(settings);
                }
                else
                {
                    Object.DestroyImmediate(settings);
                }
            }

            return result;
        }

        private static List<Transform> CollectExportRoots(IEnumerable<Wall> walls)
        {
            var roots = new List<Transform>();
            if (walls == null)
            {
                return roots;
            }

            var seenRoots = new HashSet<Transform>();
            foreach (Wall wall in walls)
            {
                if (wall == null)
                {
                    continue;
                }

                Transform root = GetWallExportRoot(wall.transform);
                if (seenRoots.Add(root))
                {
                    roots.Add(root);
                }
            }

            return roots;
        }

        private static Transform GetWallExportRoot(Transform wallTransform)
        {
            WallOpeningContainer container = wallTransform.GetComponentInParent<WallOpeningContainer>();
            return container != null ? container.transform : wallTransform;
        }

        private static LhExportWallSource ReadWall(Transform root)
        {
            Wall rootWall = root.GetComponent<Wall>();
            var source = new LhExportWallSource
            {
                Name = root.name,
                RootWall = rootWall != null ? rootWall.Data : null,
            };

            Wall[] hierarchyWalls = root.GetComponentsInChildren<Wall>(true);
            for (int i = 0; i < hierarchyWalls.Length; i++)
            {
                source.HierarchyWalls.Add(hierarchyWalls[i] != null ? hierarchyWalls[i].Data : null);
            }

            WallOpeningContainer container = root.GetComponent<WallOpeningContainer>();
            if (container != null)
            {
                source.IsContainer = true;
                source.Container = container.Data;
                WallOpening[] openings = container.GetComponentsInChildren<WallOpening>(true);
                for (int i = 0; i < openings.Length; i++)
                {
                    if (openings[i] != null)
                    {
                        source.Openings.Add(ReadOpening(openings[i]));
                    }
                }
            }

            return source;
        }

        private static LhExportOpeningSource ReadOpening(WallOpening opening)
        {
            Transform transform = opening.transform;
            var source = new LhExportOpeningSource
            {
                Data = opening.Data,
                IsFacingFlipped = opening.IsFacingFlipped,
                Position = transform.position,
                Rotation = UnityExportRotationMath.ToExport(transform.rotation),
                LossyScale = transform.lossyScale,
            };

            if (TryResolveOpeningCatalogItem(opening, out OpeningTypeCatalogItem item))
            {
                source.Catalog = new LhExportOpeningCatalogInfo
                {
                    Found = true,
                    UseParametricModel = item.UseParametricModel,
                    ParametricProfileKey = item.ParametricProfileKey,
                    AuthoredSize = item.AuthoredSize,
                    ModelLayoutKind = item.ModelLayoutKind.ToString(),
                    CollisionPolicy = item.CollisionPolicy.ToString(),
                    Selectable = item.Selectable,
                };
            }

            return source;
        }

        private static bool TryResolveOpeningCatalogItem(WallOpening opening, out OpeningTypeCatalogItem item)
        {
            item = null;
            OpeningTypeCatalog catalog = Resources.Load<OpeningTypeCatalog>("OpeningTypeCatalog");
            if (catalog == null || catalog.Items == null)
            {
                return false;
            }

            string key = opening.Type == OpeningPlacementType.Door ? opening.DoorTypeKey : opening.WindowTypeKey;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            IReadOnlyList<OpeningTypeCatalogItem> items = catalog.Items;
            for (int i = 0; i < items.Count; i++)
            {
                OpeningTypeCatalogItem candidate = items[i];
                if (candidate != null &&
                    candidate.OpeningType == opening.Type &&
                    string.Equals(candidate.TypeKey, key, System.StringComparison.Ordinal))
                {
                    item = candidate;
                    return true;
                }
            }

            return false;
        }

        private static List<Room> CollectRooms(IEnumerable<Room> rooms)
        {
            var results = new List<Room>();
            if (rooms == null)
            {
                return results;
            }

            foreach (Room room in rooms)
            {
                if (room != null)
                {
                    results.Add(room);
                }
            }

            return results;
        }

        private static LhExportRoomSource ReadRoom(Room room, Dictionary<Transform, int> rootIndices, Dictionary<Room, List<FurnitureInstance>> furnitureByRoom)
        {
            var source = new LhExportRoomSource
            {
                Data = room.Data,
                ObjectName = room.name,
                RoomCode = RoomCodeResolver.Resolve(room.Data),
            };

            if (room.WallSet != null)
            {
                source.WallSet = new List<LhExportRoomWall>(room.WallSet.Count);
                foreach (Wall wall in room.WallSet)
                {
                    var entry = new LhExportRoomWall();
                    if (wall != null)
                    {
                        entry.Data = wall.Data;
                        entry.RootIndex = rootIndices.TryGetValue(GetWallExportRoot(wall.transform), out int index) ? index : -1;
                    }

                    source.WallSet.Add(entry);
                }
            }

            if (furnitureByRoom.TryGetValue(room, out List<FurnitureInstance> instances))
            {
                for (int i = 0; i < instances.Count; i++)
                {
                    FurnitureInstance instance = instances[i];
                    if (instance != null && instance.IsPlaced)
                    {
                        source.Furniture.Add(ReadFurniture(instance, room.transform));
                    }
                }
            }

            return source;
        }

        private static LhExportFurnitureSource ReadFurniture(FurnitureInstance instance, Transform roomTransform)
        {
            Transform transform = instance.transform;
            var source = new LhExportFurnitureSource
            {
                Name = instance.gameObject.name,
                ExportCode = instance.ExportCode ?? string.Empty,
                NativeCode = instance.NativeCode ?? string.Empty,
                Position = roomTransform.InverseTransformPoint(transform.position),
                EulerAngles = (Quaternion.Inverse(roomTransform.rotation) * transform.rotation).eulerAngles,
                LocalScale = transform.localScale,
            };

            if (instance.ExportDefects != null)
            {
                source.Defects.AddRange(instance.ExportDefects);
            }

            return source;
        }

        // Placed furniture by the room it stands in. The scene search has no defined order, so furniture is sorted
        // by hierarchy and every export lists it the same way.
        private static Dictionary<Room, List<FurnitureInstance>> CollectFurnitureByRoom(IReadOnlyList<Room> rooms)
        {
            var furnitureByRoom = new Dictionary<Room, List<FurnitureInstance>>();
            for (int i = 0; i < rooms.Count; i++)
            {
                if (!furnitureByRoom.ContainsKey(rooms[i]))
                {
                    furnitureByRoom.Add(rooms[i], new List<FurnitureInstance>());
                }
            }

            FurnitureInstance[] furnitureInstances = Object.FindObjectsByType<FurnitureInstance>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            System.Array.Sort(furnitureInstances, CompareHierarchyOrder);
            for (int i = 0; i < furnitureInstances.Length; i++)
            {
                FurnitureInstance instance = furnitureInstances[i];
                if (instance == null || !instance.IsPlaced)
                {
                    continue;
                }

                Room resolvedRoom = FurnitureRoomResolver.Resolve(instance, rooms);
                if (resolvedRoom == null)
                {
                    continue;
                }

                if (!furnitureByRoom.TryGetValue(resolvedRoom, out List<FurnitureInstance> bucket))
                {
                    bucket = new List<FurnitureInstance>();
                    furnitureByRoom.Add(resolvedRoom, bucket);
                }

                bucket.Add(instance);
            }

            return furnitureByRoom;
        }

        private static int CompareHierarchyOrder(Component left, Component right)
        {
            List<int> leftPath = BuildSiblingIndexPath(left.transform);
            List<int> rightPath = BuildSiblingIndexPath(right.transform);
            int count = Mathf.Min(leftPath.Count, rightPath.Count);
            for (int i = 0; i < count; i++)
            {
                int comparison = leftPath[i].CompareTo(rightPath[i]);
                if (comparison != 0)
                {
                    return comparison;
                }
            }

            return leftPath.Count.CompareTo(rightPath.Count);
        }

        private static List<int> BuildSiblingIndexPath(Transform transform)
        {
            var path = new List<int>();
            for (Transform current = transform; current != null; current = current.parent)
            {
                path.Insert(0, current.GetSiblingIndex());
            }

            return path;
        }

        // Kept for LhSceneExportBuilderTests, which builds single windows through it.
        private static LhWindowDto BuildWindow(WallOpening opening, Vector3 rootPosition, Quaternion rootRotation, Vector3 rootScale, bool legacyExact)
        {
            return LhSceneExportAssembler.BuildWindow(
                ReadOpening(opening),
                rootPosition,
                UnityExportRotationMath.ToExport(rootRotation),
                rootScale,
                legacyExact,
                UnityExportRotationMath.Instance);
        }
    }
}
