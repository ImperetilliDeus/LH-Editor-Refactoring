using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // Reads a work state the way the editor's loader does and lays it out flat for drawing. A wall with openings is
    // split by the same OpeningSegmentPlanner the editor uses to rebuild it.
    public static class FloorPlanBuilder
    {
        public static PlanLoadResult Load(string lhsceneText)
        {
            if (string.IsNullOrWhiteSpace(lhsceneText))
            {
                return Fail("파일이 비어 있습니다.");
            }

            LhWorkStateDto? state;
            try
            {
                // A browser may hand over the text with the byte order mark the editor writes.
                state = LhWorkStateJson.FromJson(lhsceneText.TrimStart('﻿'));
            }
            catch (Exception exception)
            {
                return Fail("작업 파일을 읽지 못했습니다: " + exception.Message);
            }

            if (state == null)
            {
                return Fail("작업 파일을 읽지 못했습니다.");
            }

            if (!LhWorkStateDto.IsSupportedVersion(state.version))
            {
                return Fail("지원하지 않는 작업 파일 버전입니다: " + state.version);
            }

            return new PlanLoadResult { Ok = true, Plan = Build(state) };
        }

        public static FloorPlan Build(LhWorkStateDto state)
        {
            var plan = new FloorPlan { Version = state.version };
            List<IReadOnlyList<Vector3>> roomPolygons = RoomPolygons(state);
            if (state.walls != null)
            {
                for (int i = 0; i < state.walls.Count; i++)
                {
                    if (state.walls[i] != null)
                    {
                        plan.Walls.Add(BuildWall(state.walls[i], roomPolygons, plan.Warnings));
                    }
                }
            }

            if (state.rooms != null)
            {
                for (int i = 0; i < state.rooms.Count; i++)
                {
                    if (state.rooms[i] != null)
                    {
                        plan.Rooms.Add(BuildRoom(state.rooms[i]));
                    }
                }
            }

            if (state.furniture != null)
            {
                for (int i = 0; i < state.furniture.Count; i++)
                {
                    if (state.furniture[i] != null)
                    {
                        PlanFurniture piece = BuildFurniture(state.furniture[i]);
                        piece.Index = i;
                        plan.Furniture.Add(piece);
                    }
                }
            }

            plan.Bounds = ComputeBounds(plan);
            return plan;
        }

        // The room outlines an opening's Auto facing is decided by: every room with at least three corners.
        public static List<IReadOnlyList<Vector3>> RoomPolygons(LhWorkStateDto state)
        {
            var polygons = new List<IReadOnlyList<Vector3>>();
            if (state.rooms == null)
            {
                return polygons;
            }

            for (int i = 0; i < state.rooms.Count; i++)
            {
                LhWorkRoomDto? room = state.rooms[i];
                if (room?.boundaryVertices == null || room.boundaryVertices.Count < 3)
                {
                    continue;
                }

                var outline = new List<Vector3>(room.boundaryVertices.Count);
                for (int j = 0; j < room.boundaryVertices.Count; j++)
                {
                    outline.Add(room.boundaryVertices[j].ToVector3());
                }

                polygons.Add(outline);
            }

            return polygons;
        }

        private static PlanWall BuildWall(LhWorkWallDto wallDto, IReadOnlyList<IReadOnlyList<Vector3>> roomPolygons, List<string> warnings)
        {
            var wall = new PlanWall
            {
                Id = wallDto.id ?? string.Empty,
                Name = wallDto.name ?? string.Empty,
                Thickness = wallDto.thickness,
                Height = wallDto.height,
                BottomY = wallDto.centerY - wallDto.height * 0.5f,
                Length = FlatLength(wallDto.start.ToVector3(), wallDto.end.ToVector3()),
                TextureCode = wallDto.textureCode ?? string.Empty,
            };

            Vector3 start = wallDto.start.ToVector3();
            Vector3 end = wallDto.end.ToVector3();
            if (wallDto.openings == null || wallDto.openings.Count == 0)
            {
                wall.Segments.Add(new PlanSegment { Start = ToPoint(start), End = ToPoint(end) });
                return wall;
            }

            OpeningContainerData container = default;
            container.Initialize(
                start,
                end,
                wallDto.thickness,
                wallDto.height,
                wallDto.centerY,
                wallDto.startVertexId,
                wallDto.endVertexId,
                wallDto.suppressStartHandle,
                wallDto.suppressEndHandle,
                wallDto.startSplitPoint,
                wallDto.endSplitPoint);

            var openings = new List<OpeningData>();
            for (int i = 0; i < wallDto.openings.Count; i++)
            {
                LhWorkOpeningDto? openingDto = wallDto.openings[i];
                if (openingDto != null)
                {
                    openings.Add(LhWorkStateOpenings.ToOpeningData(openingDto));
                }
            }

            openings.Sort((a, b) => a.centerDistance.CompareTo(b.centerDistance));
            for (int i = 0; i < openings.Count; i++)
            {
                OpeningData opening = openings[i];
                if (opening.centerDistance - opening.width * 0.5f < 0f ||
                    opening.centerDistance + opening.width * 0.5f > container.WallLength)
                {
                    warnings.Add($"벽 '{wall.Name}'의 문·창이 벽 밖으로 나가 있습니다.");
                }

                bool flipped = OpeningFacing.ResolveFlipped(container, opening.facingMode, opening.centerDistance, roomPolygons);
                // Normal keeps the front on the right of the drawing direction.
                Vector3 right = WallSideXZ.RightNormal(container.WallDirection);
                Vector3 front = flipped ? -right : right;
                var planOpening = new PlanOpening
                {
                    Type = opening.type.ToString(),
                    TypeKey = opening.type == OpeningPlacementType.Door ? opening.doorTypeKey : opening.windowTypeKey,
                    CenterDistance = opening.centerDistance,
                    Width = opening.width,
                    Height = opening.height,
                    Depth = opening.depth,
                    BottomY = opening.bottomY,
                    Center = ToPoint(container.WallStart + container.WallDirection * opening.centerDistance),
                    FacingMode = opening.facingMode.ToString(),
                    IsFlipped = flipped,
                    Front = ToPoint(front),
                };
                string modelKey = opening.type == OpeningPlacementType.Door ? opening.doorTypeKey : opening.windowTypeKey;
                if (SceneExporter.Catalog.TryFindOpeningType(opening.type, modelKey ?? string.Empty, out LhWebOpeningType modelType))
                {
                    Vector3 center = container.WallStart + container.WallDirection * opening.centerDistance;
                    center.y = opening.bottomY + opening.height * 0.5f;
                    OpeningModelPose.TryBuild(modelType, container.WallDirection, center, opening.width, opening.height, opening.depth, flipped, planOpening);
                }

                wall.Openings.Add(planOpening);
            }

            var segments = new List<OpeningWallSegmentPlan>();
            OpeningSegmentPlanner.PlanRebuild(container, openings, segments);
            for (int i = 0; i < segments.Count; i++)
            {
                wall.Segments.Add(new PlanSegment
                {
                    Start = ToPoint(segments[i].start),
                    End = ToPoint(segments[i].end),
                    IsOpeningSpan = segments[i].isOpeningSpan,
                    OpeningIndex = segments[i].isOpeningSpan ? segments[i].openingIndex : -1,
                });
            }

            return wall;
        }

        private static PlanRoom BuildRoom(LhWorkRoomDto roomDto)
        {
            var room = new PlanRoom
            {
                Name = roomDto.name ?? string.Empty,
                RoomTypeKey = roomDto.roomTypeKey ?? string.Empty,
                RoomCode = roomDto.roomCode ?? string.Empty,
                NativeCode = roomDto.roomNativeCode ?? string.Empty,
                FloorTextureCode = roomDto.floorTextureCode ?? string.Empty,
                CeilingTextureCode = roomDto.ceilingTextureCode ?? string.Empty,
                IsManual = roomDto.isManualRoom,
                BaseboardMode = roomDto.baseboardMode,
            };

            if (roomDto.boundaryVertices != null)
            {
                var vertices = new List<Vector3>(roomDto.boundaryVertices.Count);
                for (int i = 0; i < roomDto.boundaryVertices.Count; i++)
                {
                    vertices.Add(roomDto.boundaryVertices[i].ToVector3());
                    room.Outline.Add(ToPoint(vertices[i]));
                }

                // RoomAuthoringPanelManager shows Geometry.Area * 0.01 (units are 100 mm).
                room.Area = vertices.Count >= 3 ? PolygonUtility.CalculateGeometry(vertices).Area * 0.01f : 0f;
            }

            return room;
        }

        private static PlanFurniture BuildFurniture(LhWorkFurnitureDto furnitureDto)
        {
            return new PlanFurniture
            {
                Name = furnitureDto.name ?? string.Empty,
                LocationCode = furnitureDto.furnishLocationCode ?? string.Empty,
                CatalogCode = furnitureDto.catalogCode ?? string.Empty,
                ExportCode = furnitureDto.exportCode ?? string.Empty,
                Position = ToPoint(furnitureDto.position.ToVector3()),
                RotationY = furnitureDto.eulerAngles.y,
                IsPlaced = furnitureDto.isPlaced,
                RoomName = furnitureDto.roomName ?? string.Empty,
            };
        }

        private static PlanBounds ComputeBounds(FloorPlan plan)
        {
            var bounds = new PlanBounds();
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                for (int j = 0; j < plan.Walls[i].Segments.Count; j++)
                {
                    Include(bounds, plan.Walls[i].Segments[j].Start);
                    Include(bounds, plan.Walls[i].Segments[j].End);
                }
            }

            for (int i = 0; i < plan.Rooms.Count; i++)
            {
                for (int j = 0; j < plan.Rooms[i].Outline.Count; j++)
                {
                    Include(bounds, plan.Rooms[i].Outline[j]);
                }
            }

            for (int i = 0; i < plan.Furniture.Count; i++)
            {
                Include(bounds, plan.Furniture[i].Position);
            }

            return bounds;
        }

        private static void Include(PlanBounds bounds, PlanPoint point)
        {
            if (bounds.IsEmpty)
            {
                bounds.IsEmpty = false;
                bounds.MinX = bounds.MaxX = point.X;
                bounds.MinY = bounds.MaxY = point.Y;
                return;
            }

            bounds.MinX = Math.Min(bounds.MinX, point.X);
            bounds.MinY = Math.Min(bounds.MinY, point.Y);
            bounds.MaxX = Math.Max(bounds.MaxX, point.X);
            bounds.MaxY = Math.Max(bounds.MaxY, point.Y);
        }

        private static float FlatLength(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            delta.y = 0f;
            return delta.magnitude;
        }

        public static PlanPoint ToPoint(Vector3 world)
        {
            return new PlanPoint { X = world.x, Y = world.z };
        }

        private static PlanLoadResult Fail(string error)
        {
            return new PlanLoadResult { Ok = false, Error = error };
        }
    }
}
