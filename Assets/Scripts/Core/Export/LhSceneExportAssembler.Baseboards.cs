using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public static partial class LhSceneExportAssembler
    {
        // The walls as the baseboard layout sees them, read once per export from the snapshot's wall roots.
        private sealed class BaseboardWalls
        {
            public readonly List<BaseboardWallInput> Inputs = new List<BaseboardWallInput>();

            // Every id a room may name in its exclusions (a root, a container or one of its segments) to the id
            // of the input that wall belongs to.
            public readonly Dictionary<string, string> LogicalIdsById = new Dictionary<string, string>();
        }

        private static BaseboardWalls CollectBaseboardWalls(LhSceneExportSnapshot snapshot)
        {
            LhExportBaseboardSettings settings = snapshot.Baseboard;
            if (settings == null)
            {
                return null;
            }

            var walls = new BaseboardWalls();
            for (int i = 0; i < snapshot.Walls.Count; i++)
            {
                LhExportWallSource source = snapshot.Walls[i];
                if (source.IsContainer)
                {
                    AddContainerBaseboardInput(source, settings, walls);
                }
                else if (source.RootWall != null)
                {
                    WallData wall = source.RootWall;
                    string id = wall.id ?? string.Empty;
                    walls.Inputs.Add(new BaseboardWallInput(
                        id,
                        wall.startPoint,
                        wall.endPoint,
                        wall.thickness,
                        wall.centerY - wall.height * 0.5f,
                        null,
                        null,
                        wall.centerY + wall.height * 0.5f));
                    AddBaseboardAliases(source, id, walls);
                }
            }

            return walls;
        }

        private static void AddContainerBaseboardInput(LhExportWallSource source, LhExportBaseboardSettings settings, BaseboardWalls walls)
        {
            OpeningContainerData container = source.Container;
            string id = container.PersistentWallId;
            if (string.IsNullOrEmpty(id))
            {
                id = source.RootWall != null && !string.IsNullOrEmpty(source.RootWall.id) ? source.RootWall.id : source.Name;
            }

            var cutSpans = new List<Vector2>();
            var openingSpans = new List<WallOpeningSpan>();
            for (int i = 0; i < source.Openings.Count; i++)
            {
                OpeningData opening = source.Openings[i].Data;
                bool isDoor = OpeningPlacementType.Door == opening.type;
                openingSpans.Add(WallOpeningSpan.FromCenter(opening.centerDistance, opening.width, opening.bottomY, opening.height, isDoor));

                if (BaseboardRules.ShouldCutOpening(isDoor, opening.bottomY, container.WallBottomY, settings.Height))
                {
                    cutSpans.Add(BaseboardRules.CutSpan(opening.centerDistance, opening.width, settings.DoorCutMargin));
                }
            }

            walls.Inputs.Add(new BaseboardWallInput(
                id,
                container.WallStart,
                container.WallEnd,
                container.WallThickness,
                container.WallBottomY,
                cutSpans,
                openingSpans,
                container.WallTopY));
            AddBaseboardAliases(source, id, walls);
        }

        private static void AddBaseboardAliases(LhExportWallSource source, string logicalId, BaseboardWalls walls)
        {
            walls.LogicalIdsById[logicalId] = logicalId;
            if (source.RootWall != null && !string.IsNullOrEmpty(source.RootWall.id))
            {
                walls.LogicalIdsById[source.RootWall.id] = logicalId;
            }

            for (int i = 0; i < source.HierarchyWalls.Count; i++)
            {
                WallData wall = source.HierarchyWalls[i];
                if (wall != null && !string.IsNullOrEmpty(wall.id))
                {
                    walls.LogicalIdsById[wall.id] = logicalId;
                }
            }
        }

        // The room's baseboards as a room-local mesh, standing on the exported floor. Rooms that get none, and
        // every room when the snapshot carries no baseboard rules, export an empty mesh.
        private static LhSurfaceDto BuildBaseboardSurface(LhExportRoomSource room, Vector3 roomPosition, float floorWorldY, BuildContext context)
        {
            LhDtoFactory.FillTransform(Vector3.zero, Vector3.zero, Vector3.one, out LhVector3Dto position, out LhVector3Dto angle, out LhVector3Dto scale);
            var surface = new LhSurfaceDto
            {
                position = position,
                angle = angle,
                scale = scale,
                meshType = 0,
                mesh = LhSurfaceMesh.Empty(),
                texture = string.Empty,
            };

            LhExportBaseboardSettings settings = context.baseboardSettings;
            RoomData roomData = room.Data;
            if (settings == null
                || context.baseboardWalls == null
                || roomData == null
                || !BaseboardRules.IsRoomEligible(roomData.BaseboardMode, roomData.RoomTypeKey, settings.ExcludedRoomTypeKeywords))
            {
                return surface;
            }

            var excludedIds = new HashSet<string>();
            IReadOnlyList<string> storedIds = roomData.BaseboardExcludedWallIds;
            for (int i = 0; i < storedIds.Count; i++)
            {
                string id = storedIds[i];
                if (!string.IsNullOrWhiteSpace(id))
                {
                    excludedIds.Add(context.baseboardWalls.LogicalIdsById.TryGetValue(id, out string logicalId) ? logicalId : id);
                }
            }

            var runs = new List<BaseboardRun>();
            BaseboardLayoutXZ.BuildRuns(roomData.BoundaryVertices, context.baseboardWalls.Inputs, excludedIds, settings.Thickness, runs);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            BaseboardMeshGeometry.AppendRuns(runs, settings.Height, settings.Thickness, floorWorldY, roomPosition, vertices, normals, uvs, triangles);
            if (vertices.Count == 0)
            {
                return surface;
            }

            surface.meshType = 1;
            for (int i = 0; i < vertices.Count; i++)
            {
                surface.mesh.vertices.Add(LhVector3Dto.FromVector3(vertices[i]));
                surface.mesh.normals.Add(LhVector3Dto.FromVector3(normals[i]));
                surface.mesh.uvs.Add(LhVector2Dto.FromVector2(uvs[i]));
            }

            surface.mesh.triangles.AddRange(triangles);
            return surface;
        }
    }
}
