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
            public ILhExportRotationMath rotations;
            public bool legacyExact;
            public int nextWallId = 1;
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
            for (int i = 0; i < snapshot.Walls.Count; i++)
            {
                string name = snapshot.Walls[i].Name;
                if (!TryParseWallNameId(name, out _))
                {
                    warnings.Add($"Legacy export warning: wall root '{name}' does not contain a numeric suffix, so fallback ids may differ from 55A-style data.");
                }
            }

            return warnings;
        }

        // The legacy wall id: the number starting at the first digit of the root's name.
        public static bool TryParseWallNameId(string name, out int wallId)
        {
            wallId = 0;
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            int digitStart = -1;
            for (int i = 0; i < name.Length; i++)
            {
                if (char.IsDigit(name[i]))
                {
                    digitStart = i;
                    break;
                }
            }

            return digitStart >= 0 && int.TryParse(name.Substring(digitStart), out wallId) && wallId > 0;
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
                rotations = rotations ?? LhExportRotationMath.Instance,
                legacyExact = legacyExact,
            };
        }

        private static List<LhWallDto> BuildWalls(LhSceneExportSnapshot snapshot, BuildContext context)
        {
            var results = new List<LhWallDto>(snapshot.Walls.Count);
            for (int i = 0; i < snapshot.Walls.Count; i++)
            {
                LhExportWallSource wall = snapshot.Walls[i];
                int wallId = ResolveWallExportId(wall, context);
                context.wallIdsByRootIndex[i] = wallId;
                RegisterWallDataIds(wall, wallId, context);
                results.Add(BuildWall(wall, wallId, context));
            }

            return results;
        }

        private static int ResolveWallExportId(LhExportWallSource wall, BuildContext context)
        {
            if (context.legacyExact && TryParseWallNameId(wall.Name, out int parsedId))
            {
                return parsedId;
            }

            return context.nextWallId++;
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
