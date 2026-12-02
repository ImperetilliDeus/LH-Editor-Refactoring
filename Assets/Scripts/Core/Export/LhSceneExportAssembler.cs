using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    // Builds the mobile-viewer export from a scene snapshot. The extended format carries model transforms and
    // catalog details; the legacy format reproduces the older 55A-style data the viewer was first built for.
    public static partial class LhSceneExportAssembler
    {
        private const int CurrentSchemaVersion = 1;
        private const float DefaultFloorWorldY = 0.1f;
        private const float LegacyFloorWorldY = 0.01f;
        private const float MinimumRoomWallReferenceLength = 0.05f;

        private sealed class BuildContext
        {
            public readonly Dictionary<int, int> wallIdsByRootIndex = new Dictionary<int, int>();
            public readonly Dictionary<string, int> wallIdsByDataId = new Dictionary<string, int>();
            public readonly Dictionary<string, WallData> wallDataById = new Dictionary<string, WallData>();
            public Dictionary<int, List<List<Vector3>>> surfaceRegionsByRoomIndex = new Dictionary<int, List<List<Vector3>>>();
            public LhExportTextureDefaults textureDefaults;
            public float defaultWallTopY;
            public ILhExportRotationMath rotations;
            public bool legacyExact;
            public LhExportBaseboardSettings baseboardSettings;
            public BaseboardWalls baseboardWalls;
            public List<LhExportRoomSource> rooms;
        }

        public static LhSceneDto Build(LhSceneExportSnapshot snapshot, ILhExportRotationMath rotations)
        {
            BuildContext context = CreateContext(snapshot, rotations, false);
            return new LhSceneDto
            {
                version = CurrentSchemaVersion,
                startPoint = LhVector3Dto.FromVector3(snapshot.StartPoint),
                wallData = BuildWalls(snapshot, context),
                roomData = BuildRooms(snapshot, context),
            };
        }

        public static LhLegacySceneDto BuildLegacy(LhSceneExportSnapshot snapshot, ILhExportRotationMath rotations)
        {
            BuildContext context = CreateContext(snapshot, rotations, true);
            List<LhWallDto> walls = BuildWalls(snapshot, context);
            var legacyWalls = new List<LhLegacyWallDto>(walls.Count);
            for (int i = 0; i < walls.Count; i++)
            {
                LhWallDto wall = walls[i];
                legacyWalls.Add(new LhLegacyWallDto
                {
                    name = wall.name,
                    id = wall.id,
                    position = wall.position,
                    angle = wall.angle,
                    scale = wall.scale,
                    texture = wall.texture,
                    segments = wall.segments,
                });
            }

            return new LhLegacySceneDto
            {
                startPoint = LhVector3Dto.FromVector3(snapshot.StartPoint),
                wallData = legacyWalls,
                roomData = BuildLegacyRooms(snapshot, context),
            };
        }

        public static List<string> CollectLegacyWarnings(LhSceneExportSnapshot snapshot)
        {
            var warnings = new List<string>();
            AssignLegacyWallIds(snapshot, warnings);
            return warnings;
        }

        // Legacy wall ids, one per export root, all different (the viewer links a room to the first wall with a
        // matching id). A root takes the number in its name unless an earlier root already took it; every other
        // root gets the lowest id that is still free, counting from 1.
        public static int[] AssignLegacyWallIds(LhSceneExportSnapshot snapshot, List<string> warnings)
        {
            int count = snapshot.Walls.Count;
            var ids = new int[count];
            var takenIds = new HashSet<int>();
            var parsedIds = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (TryParseWallNameId(snapshot.Walls[i].Name, out int parsedId))
                {
                    parsedIds[i] = parsedId;
                    if (takenIds.Add(parsedId))
                    {
                        ids[i] = parsedId;
                    }
                }
            }

            int nextId = 1;
            for (int i = 0; i < count; i++)
            {
                if (ids[i] > 0)
                {
                    continue;
                }

                while (takenIds.Contains(nextId))
                {
                    nextId++;
                }

                ids[i] = nextId;
                takenIds.Add(nextId);
                string name = snapshot.Walls[i].Name;
                warnings?.Add(parsedIds[i] > 0
                    ? $"Legacy export warning: wall root '{name}' repeats wall id {parsedIds[i]} of an earlier wall, so it was exported as wall id {nextId}."
                    : $"Legacy export warning: wall root '{name}' does not contain a numeric suffix, so fallback ids may differ from 55A-style data.");
            }

            return ids;
        }

        // The legacy wall id: the last run of digits in the root's name ("wall07" and "Wall (7)" give 7).
        public static bool TryParseWallNameId(string name, out int wallId)
        {
            wallId = 0;
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            int end = name.Length - 1;
            while (end >= 0 && !char.IsDigit(name[end]))
            {
                end--;
            }

            if (end < 0)
            {
                return false;
            }

            int start = end;
            while (start > 0 && char.IsDigit(name[start - 1]))
            {
                start--;
            }

            return int.TryParse(name.Substring(start, end - start + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out wallId) && wallId > 0;
        }

        private static BuildContext CreateContext(LhSceneExportSnapshot snapshot, ILhExportRotationMath rotations, bool legacyExact)
        {
            var roomVertices = new List<IReadOnlyList<Vector3>>(snapshot.Rooms.Count);
            for (int i = 0; i < snapshot.Rooms.Count; i++)
            {
                RoomData data = snapshot.Rooms[i].Data;
                roomVertices.Add(data != null ? data.BoundaryVertices : null);
            }

            return new BuildContext
            {
                surfaceRegionsByRoomIndex = RoomSurfaceOverlapUtility.BuildNonOverlappingAxisAlignedRegions(roomVertices),
                textureDefaults = snapshot.TextureDefaults,
                defaultWallTopY = snapshot.DefaultWallTopY,
                rotations = rotations ?? LhExportRotationMath.Instance,
                legacyExact = legacyExact,
                baseboardSettings = snapshot.Baseboard,
                baseboardWalls = CollectBaseboardWalls(snapshot),
                rooms = snapshot.Rooms,
            };
        }

        private static List<LhWallDto> BuildWalls(LhSceneExportSnapshot snapshot, BuildContext context)
        {
            var results = new List<LhWallDto>(snapshot.Walls.Count);
            int[] legacyIds = context.legacyExact ? AssignLegacyWallIds(snapshot, null) : null;
            for (int i = 0; i < snapshot.Walls.Count; i++)
            {
                LhExportWallSource wall = snapshot.Walls[i];
                int wallId = legacyIds != null ? legacyIds[i] : i + 1;
                context.wallIdsByRootIndex[i] = wallId;
                RegisterWallDataIds(wall, wallId, context);
                results.Add(BuildWall(wall, wallId, context));
            }

            return results;
        }

        private static void RegisterWallDataIds(LhExportWallSource wall, int wallId, BuildContext context)
        {
            if (wall.IsContainer && !string.IsNullOrWhiteSpace(wall.Container.PersistentWallId))
            {
                RegisterWallDataId(wall.Container.PersistentWallId, FirstReferenceableWall(wall.HierarchyWalls), wallId, context);
            }

            if (wall.RootWall != null)
            {
                RegisterWallDataId(wall.RootWall.id, wall.RootWall, wallId, context);
                return;
            }

            for (int i = 0; i < wall.HierarchyWalls.Count; i++)
            {
                WallData child = wall.HierarchyWalls[i];
                if (child != null)
                {
                    RegisterWallDataId(child.id, child, wallId, context);
                }
            }
        }

        private static WallData FirstReferenceableWall(IReadOnlyList<WallData> walls)
        {
            for (int i = 0; i < walls.Count; i++)
            {
                if (IsReferenceable(walls[i]))
                {
                    return walls[i];
                }
            }

            return null;
        }

        private static void RegisterWallDataId(string wallDataId, WallData wallData, int wallId, BuildContext context)
        {
            if (string.IsNullOrWhiteSpace(wallDataId))
            {
                return;
            }

            context.wallIdsByDataId[wallDataId] = wallId;
            if (wallData != null)
            {
                context.wallDataById[wallDataId] = wallData;
            }
        }

        // Rooms may only refer to walls at least MinimumRoomWallReferenceLength long.
        private static bool IsReferenceable(WallData wall)
        {
            return wall != null && wall.MeetsMinimumLength(MinimumRoomWallReferenceLength);
        }

        private static float SafeDivide(float numerator, float denominator)
        {
            return Mathf.Abs(denominator) > 0.000001f ? numerator / denominator : 0f;
        }

        private static string SanitizeIdToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "item";
            }

            var builder = new System.Text.StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char current = value[i];
                if (char.IsLetterOrDigit(current))
                {
                    builder.Append(char.ToLowerInvariant(current));
                    continue;
                }

                if (builder.Length == 0 || builder[builder.Length - 1] == '_')
                {
                    continue;
                }

                builder.Append('_');
            }

            return builder.Length > 0 ? builder.ToString().Trim('_') : "item";
        }
    }
}
