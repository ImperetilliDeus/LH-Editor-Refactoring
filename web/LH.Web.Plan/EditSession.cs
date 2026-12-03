using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // Modifier keys as the editor reads them: Alt grid, Shift axis lock, Ctrl vertex snap.
    public struct EditModifiers
    {
        public bool Grid;
        public bool Axis;
        public bool Vertex;
    }

    // One open document and what the user is doing to it. Walls are kept as saved (a wall with openings is one
    // wall, its openings sorted along it), and every decision goes through the core rules the editor uses:
    // WallSnapRules, WallVertexGraph, LinearSplitChainPlanner, OpeningContainerEndpointDrag, OpeningSpanChange,
    // WallPropertyRules, OpeningEditRules and OpeningLayoutService.
    public sealed partial class EditSession
    {
        public const float WallThickness = 1.5f;
        public const float WallHeight = 22f;
        public const float WallSurfaceOffset = 0.01f;
        public const float PlaneY = 0f;
        public const float EndpointMergeThreshold = 0.12f;
        private const float MinimumWallLength = GeometryTolerance.MinimumWallLength;
        private const float MillimetersPerUnit = 100f;

        public static readonly WallSnapSettings SnapSettings = new WallSnapSettings
        {
            GridSize = 10f,
            HandleDragGridSize = 10f,
            HandleSnapDistance = 10f,
            WallSegmentSnapDistance = 5f,
            EnableHandleSnap = true,
            EnableWallSegmentSnap = true,
            PreferWallSegmentSnap = true,
        };

        private readonly LhWebCatalogData catalog;
        private readonly LhDefectMaterialCodeList defectCodes;

        // What the furniture menu remembers per catalog piece before it is placed: its defects and install location
        // (FurnitureDefectPanelController.selectedDefectsByItemKey / selectedLocationByItemKey).
        private readonly Dictionary<string, List<FurnitureDefectCatalogEntry>> pendingDefects = new Dictionary<string, List<FurnitureDefectCatalogEntry>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> pendingLocations = new Dictionary<string, string>(StringComparer.Ordinal);
        private LhWorkStateDto document = LhWorkStateDto.CreateEmpty();
        private int nextVertexId = 1;

        private int draggingVertexId;
        private bool draggingSplitPoint;
        private bool draggingOpening;
        private Vector3 dragAnchor;
        private List<LhWorkWallDto>? dragBaseline;

        public EditSession(LhWebCatalogData catalog, LhDefectMaterialCodeList? defectCodes = null)
        {
            this.catalog = catalog ?? new LhWebCatalogData();
            this.defectCodes = defectCodes ?? new LhDefectMaterialCodeList();
        }

        public LhWorkStateDto Document => document;

        // Index into the document's walls, or -1.
        public int SelectedWall { get; private set; } = -1;

        // Index into the selected wall's openings, or -1 when the wall itself is selected.
        public int SelectedOpening { get; private set; } = -1;

        // Index into the document's rooms, or -1. A room and a wall are never selected together.
        public int SelectedRoom { get; private set; } = -1;

        // Index into the document's furniture, or -1; never together with a wall or a room.
        public int SelectedFurniture { get; private set; } = -1;

        // The piece being placed and where its preview stands, or null.
        private LhWebFurnitureItem? placingItem;
        private string placingLocation = string.Empty;
        private float placingYaw;
        private Vector3 placingPointer;
        private FurniturePlacement? placement;

        // The selected piece being dragged: its state before the drag and the pointer-to-pivot offset.
        private LhWorkFurnitureDto? furnitureMoveBaseline;
        private Vector3 furnitureMoveGrip;

        private List<Vector3>? roomDragBaseline;
        private Vector3 roomDragStart;
        private int roomDragVertex = -1;

        public bool IsDragging => draggingVertexId > 0;

        // A pointer drag is under way: a wall end, an opening, a piece of furniture, a room or a room corner. The drag
        // baselines pair with the document by index, so nothing may be deleted until it ends.
        public bool IsInGesture => IsDragging || draggingOpening || furnitureMoveBaseline != null || roomDragBaseline != null;

        public void New()
        {
            document = LhWorkStateDto.CreateEmpty();
            ResetState();
        }

        // An empty string, or why the editor would not load the file (the document is then left as it was).
        public string Open(string lhsceneText)
        {
            LhWorkStateDto? state;
            try
            {
                state = LhWorkStateJson.FromJson((lhsceneText ?? string.Empty).TrimStart('﻿'));
            }
            catch (Exception exception)
            {
                return "작업 파일을 읽지 못했습니다: " + exception.Message;
            }

            if (state == null)
            {
                return "작업 파일을 읽지 못했습니다.";
            }

            LhWorkStateSaveResult check = LhWorkStateSaveSnapshotBuilder.Build(state, catalog, true);
            if (!check.Ok)
            {
                return "편집기가 불러올 수 없는 작업 파일입니다: " + check.Error;
            }

            // What the editor's load does to the data: normalisation, then HandleManager gives every visible wall
            // end without an id the id of a group close enough, or a new one.
            LhWorkStateNormalizer.Normalize(state);
            document = state;
            ResetState();
            for (int i = 0; i < document.walls.Count; i++)
            {
                AssignVertexIds(document.walls[i]);
                WriteOpenings(document.walls[i], ReadOpenings(document.walls[i]), -1);
            }

            return string.Empty;
        }

        // The .lhscene text the editor would write after loading the document, or null with the reason.
        public string? Save(out string error)
        {
            return LhWorkStateSaveSnapshotBuilder.Save(document, catalog, true, out error);
        }

        // Where a click while drawing walls lands. Unlike the editor, snapping needs no modifier key (WallDrawSnap):
        // wall ends, wall lines, level or plumb with the line start and lining up with wall ends, within radius world
        // units, which the page sizes from screen pixels. The Alt grid wins outright and Shift keeps the line level
        // or plumb, as in the editor; the first click of a line snaps too.
        public WallDrawSnapResult SnapDrawPoint(Vector3 raw, Vector3? anchor, EditModifiers modifiers, float radius)
        {
            raw.y = PlaneY;
            if (modifiers.Grid)
            {
                Vector3 gridded = WallSnapRules.BasePoint(raw, anchor ?? raw, modifiers.Axis && anchor.HasValue, true, SnapSettings.GridSize);
                return new WallDrawSnapResult { Point = gridded, Kind = WallDrawSnapKind.Grid };
            }

            return WallDrawSnap.Snap(raw, anchor, CollectVertexPoints(0), CollectSnapSegments(-1), Mathf.Max(0f, radius), modifiers.Axis && anchor.HasValue);
        }

        // A new wall from start to end, as one click of the polyline tool confirms it. False when it is too short.
        public bool AddWall(Vector3 start, Vector3 end)
        {
            return AddWall(start, end, newWallThickness);
        }

        private bool AddWall(Vector3 start, Vector3 end, float thickness)
        {
            start.y = PlaneY;
            end.y = PlaneY;
            if (FlatLength(start, end) < MinimumWallLength)
            {
                return false;
            }

            var wall = new LhWorkWallDto
            {
                id = Guid.NewGuid().ToString("N"),
                name = string.Empty,
                start = LhWorkVector3Dto.FromVector3(start),
                end = LhWorkVector3Dto.FromVector3(end),
                thickness = thickness,
                height = newWallHeight,
                centerY = PlaneY + newWallHeight * 0.5f + WallSurfaceOffset,
                textureCode = newWallTextureCode,
                openings = new List<LhWorkOpeningDto>(),
            };
            AssignVertexIds(wall);
            document.walls.Add(wall);
            return true;
        }

        public void Select(int wallIndex)
        {
            SelectedWall = wallIndex >= 0 && wallIndex < document.walls.Count ? wallIndex : -1;
            SelectedOpening = -1;
            SelectedRoom = -1;
            SelectedFurniture = -1;
        }

        // The selected wall goes, with its openings, and so does every room built from it.
        public bool DeleteSelected()
        {
            if (SelectedWall < 0 || IsInGesture)
            {
                return false;
            }

            LhWorkWallDto wall = document.walls[SelectedWall];
            document.walls.RemoveAt(SelectedWall);
            SelectedWall = -1;
            SelectedOpening = -1;
            SelectedRoom = -1;
            if (!string.IsNullOrWhiteSpace(wall.id))
            {
                document.rooms.RemoveAll(room => room?.wallIds != null && room.wallIds.Contains(wall.id));
                ForgetRemovedRooms();
            }

            return true;
        }

        // Length in millimetres (editor units are mm / 100). The end that moves takes the walls sharing it along.
        // False when nothing changes: no selection, a wall without direction, or an opening that would stick out.
        public bool SetLength(float millimetres, bool keepsStartFixed, float minimumSideWall = 0f)
        {
            if (SelectedWall < 0)
            {
                return false;
            }

            LhWorkWallDto wall = document.walls[SelectedWall];
            float target = millimetres / 100f;
            Vector3 newStart;
            Vector3 newEnd;
            if (HasOpenings(wall))
            {
                OpeningContainerData container = ToContainer(wall);
                List<OpeningData> openings = ToOpeningData(wall);
                if (!WallPropertyRules.TryResolveContainerLength(container, openings, target, keepsStartFixed, minimumSideWall, out newStart, out newEnd, out float shift))
                {
                    return false;
                }

                for (int i = 0; i < wall.openings.Count; i++)
                {
                    if (wall.openings[i] != null)
                    {
                        wall.openings[i].centerDistance += shift;
                    }
                }
            }
            else if (!WallPropertyRules.TryResolveLength(wall.start.ToVector3(), wall.end.ToVector3(), target, keepsStartFixed, out newStart, out newEnd))
            {
                return false;
            }

            int movedVertexId = keepsStartFixed ? wall.endVertexId : wall.startVertexId;
            Vector3 movedPoint = keepsStartFixed ? newEnd : newStart;
            wall.start = LhWorkVector3Dto.FromVector3(newStart);
            wall.end = LhWorkVector3Dto.FromVector3(newEnd);
            if (movedVertexId > 0)
            {
                for (int i = 0; i < document.walls.Count; i++)
                {
                    if (i != SelectedWall)
                    {
                        MoveVertex(document.walls[i], movedVertexId, movedPoint);
                    }
                }
            }

            return true;
        }

        public bool SetHeight(float height)
        {
            if (SelectedWall < 0 || height <= 0f)
            {
                return false;
            }

            LhWorkWallDto wall = document.walls[SelectedWall];
            wall.centerY = WallPropertyRules.CenterYKeepingBottom(wall.centerY, wall.height, height);
            wall.height = height;
            return true;
        }

        public bool SetThickness(float thickness)
        {
            if (SelectedWall < 0 || thickness <= 0f)
            {
                return false;
            }

            document.walls[SelectedWall].thickness = thickness;
            return true;
        }

        public void SelectOpening(int wallIndex, int openingIndex)
        {
            Select(wallIndex);
            if (SelectedWall >= 0 && openingIndex >= 0 && openingIndex < document.walls[SelectedWall].openings.Count)
            {
                SelectedOpening = openingIndex;
            }
        }

        // A door or window of the given model on the selected wall, put where the editor's Add button puts it, and
        // selected. An empty string, or why nothing was added.
        public string AddOpening(OpeningPlacementType type, string typeKey)
        {
            if (SelectedWall < 0)
            {
                return "벽을 먼저 선택하세요.";
            }

            LhWorkWallDto wall = document.walls[SelectedWall];
            List<OpeningData> openings = SortedOpenings(wall);
            if (!OpeningEditRules.TryCreate(
                    ToContainer(wall),
                    openings,
                    type,
                    typeKey ?? string.Empty,
                    SizeDefinition(type, typeKey),
                    catalog.openingDefaults.ToEditDefaults(),
                    out OpeningData opening))
            {
                return "이 벽에는 문·창을 넣을 자리가 없습니다.";
            }

            openings.Add(opening);
            SelectedOpening = WriteOpenings(wall, openings, openings.Count - 1);
            return string.Empty;
        }

        // The selected opening goes; its wall stays, with its id, and is selected.
        public bool DeleteSelectedOpening()
        {
            if (IsInGesture || !TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out _))
            {
                return false;
            }

            openings.RemoveAt(SelectedOpening);
            WriteOpenings(wall, openings, -1);
            SelectedOpening = -1;
            return true;
        }

        // Typed width in millimetres, kept clear of the neighbours around the fixed center. False when refused.
        public bool SetOpeningWidth(float millimetres)
        {
            if (millimetres <= 0f || !TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            if (!OpeningEditRules.TryResolveWidth(
                    ToContainer(wall),
                    openings,
                    SelectedOpening,
                    opening.centerDistance,
                    millimetres / MillimetersPerUnit,
                    catalog.openingDefaults.MinimumSideWall,
                    MinimumWallLength,
                    SizeLimits(opening),
                    out float width))
            {
                return false;
            }

            opening.width = width;
            return ReplaceSelectedOpening(wall, openings, opening);
        }

        public bool SetOpeningHeight(float millimetres)
        {
            if (millimetres <= 0f || !TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            if (!OpeningEditRules.TryResolveHeight(ToContainer(wall), millimetres / MillimetersPerUnit, opening.bottomY, MinimumWallLength, SizeLimits(opening), out float height))
            {
                return false;
            }

            opening.height = height;
            return ReplaceSelectedOpening(wall, openings, opening);
        }

        public bool SetOpeningDepth(float millimetres)
        {
            if (millimetres <= 0f || !TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            opening.depth = OpeningEditRules.ResolveDepth(wall.thickness, millimetres / MillimetersPerUnit, SizeLimits(opening));
            return ReplaceSelectedOpening(wall, openings, opening);
        }

        // Height of the opening's bottom above the wall bottom, in millimetres.
        public bool SetOpeningBottomOffset(float millimetres)
        {
            if (!TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            OpeningEditRules.ResolveBottomOffset(
                ToContainer(wall),
                opening.height,
                millimetres / MillimetersPerUnit,
                MinimumWallLength,
                SizeLimits(opening),
                out opening.bottomY,
                out opening.height);
            return ReplaceSelectedOpening(wall, openings, opening);
        }

        public bool SetOpeningModel(string typeKey)
        {
            if (!TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            opening = OpeningEditRules.ChangeModel(
                ToContainer(wall),
                openings,
                SelectedOpening,
                opening,
                typeKey ?? string.Empty,
                SizeDefinition(opening.type, typeKey),
                catalog.openingDefaults.MinimumSideWall,
                MinimumWallLength);
            return ReplaceSelectedOpening(wall, openings, opening);
        }

        // Turns the front to the other side of the wall from where it shows now.
        public bool FlipOpening()
        {
            if (!TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            bool flipped = OpeningFacing.ResolveFlipped(ToContainer(wall), opening.facingMode, opening.centerDistance, FloorPlanBuilder.RoomPolygons(document));
            opening.facingMode = OpeningEditRules.FlippedMode(flipped);
            return ReplaceSelectedOpening(wall, openings, opening);
        }

        public bool BeginOpeningDrag(int wallIndex, int openingIndex)
        {
            EndDragWithoutMerge();
            SelectOpening(wallIndex, openingIndex);
            draggingOpening = SelectedOpening >= 0;
            return draggingOpening;
        }

        // Slides the dragged opening along its wall to where the point falls, kept on the wall and clear of the
        // other openings, which it may jump over. The order along the wall is settled on release.
        public bool DragOpening(Vector3 point)
        {
            if (!draggingOpening || !TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening))
            {
                return false;
            }

            OpeningContainerData container = ToContainer(wall);
            opening.centerDistance = OpeningLayoutService.ClampCenterDistance(
                container,
                openings,
                SelectedOpening,
                opening.width,
                OpeningEditRules.ProjectCenterDistance(container, point),
                catalog.openingDefaults.MinimumSideWall);
            wall.openings[SelectedOpening] = LhWorkStateOpenings.ToDto(opening);
            return true;
        }

        public void EndOpeningDrag()
        {
            if (draggingOpening && TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out _))
            {
                SelectedOpening = WriteOpenings(wall, openings, SelectedOpening);
            }

            draggingOpening = false;
        }

        private bool TryGetSelectedOpening(out LhWorkWallDto wall, out List<OpeningData> openings, out OpeningData opening)
        {
            wall = null!;
            openings = null!;
            opening = default;
            if (SelectedWall < 0 || SelectedOpening < 0)
            {
                return false;
            }

            wall = document.walls[SelectedWall];
            openings = ReadOpenings(wall);
            if (SelectedOpening >= openings.Count)
            {
                return false;
            }

            opening = openings[SelectedOpening];
            return true;
        }

        private bool ReplaceSelectedOpening(LhWorkWallDto wall, List<OpeningData> openings, OpeningData opening)
        {
            openings[SelectedOpening] = opening;
            SelectedOpening = WriteOpenings(wall, openings, SelectedOpening);
            return true;
        }

        private OpeningSizeDefinition? SizeDefinition(OpeningPlacementType type, string? typeKey)
        {
            return catalog.TryFindOpeningType(type, typeKey ?? string.Empty, out LhWebOpeningType entry)
                ? entry.SizeDefinition
                : (OpeningSizeDefinition?)null;
        }

        private OpeningSizeLimits? SizeLimits(OpeningData opening)
        {
            OpeningSizeDefinition? definition = SizeDefinition(opening.type, LhWorkStateAssembler.OpeningPrefabKey(opening));
            return definition.HasValue ? definition.Value.sizeLimits : (OpeningSizeLimits?)null;
        }

        // Where a click while drawing a room lands: the wall drawing snap, with the room corners and the outline drawn
        // so far as extra vertices (RoomCreateManager). Without an anchor the point is its own anchor.
        public Vector3 SnapRoomPoint(Vector3 raw, Vector3? anchor, IReadOnlyList<Vector3>? draft, EditModifiers modifiers, int ignoredRoom = -1)
        {
            raw.y = PlaneY;
            return WallSnapRules.SnapWallDrawPoint(
                raw,
                anchor ?? raw,
                ToSnapModifiers(modifiers),
                SnapSettings,
                RoomSnapVertices(ignoredRoom, draft),
                CollectSnapSegments(-1)).Point;
        }

        // Where a click while drawing a room lands on the web: as wall drawing snaps (WallDrawSnap, no modifier keys,
        // radius in world units sized from screen pixels), onto wall ends, room corners and the outline drawn so far,
        // and wall centre lines, where room outlines lie. The Alt grid wins and Shift keeps the edge level or plumb.
        public WallDrawSnapResult SnapRoomDrawPoint(Vector3 raw, Vector3? anchor, IReadOnlyList<Vector3>? draft, EditModifiers modifiers, float radius)
        {
            raw.y = PlaneY;
            if (modifiers.Grid)
            {
                Vector3 gridded = WallSnapRules.BasePoint(raw, anchor ?? raw, modifiers.Axis && anchor.HasValue, true, SnapSettings.GridSize);
                return new WallDrawSnapResult { Point = gridded, Kind = WallDrawSnapKind.Grid };
            }

            return WallDrawSnap.Snap(raw, anchor, RoomSnapVertices(-1, draft), CollectSnapSegments(-1), Mathf.Max(0f, radius), modifiers.Axis && anchor.HasValue);
        }

        // Wall ends, the corners of every room but ignoredRoom, and the draft outline's points.
        private List<Vector3> RoomSnapVertices(int ignoredRoom, IReadOnlyList<Vector3>? draft)
        {
            List<Vector3> vertices = CollectVertexPoints(0);
            for (int i = 0; i < document.rooms.Count; i++)
            {
                if (i != ignoredRoom && document.rooms[i]?.boundaryVertices != null)
                {
                    foreach (LhWorkVector3Dto vertex in document.rooms[i].boundaryVertices)
                    {
                        vertices.Add(vertex.ToVector3());
                    }
                }
            }

            if (draft != null)
            {
                vertices.AddRange(draft);
            }

            return vertices;
        }

        // A hand-drawn room from the clicked outline (RoomManager.CreateRoomFromPolygon): cleaned up, checked, and
        // added with the editor's defaults, or the existing room with the same outline. The room is selected. An
        // empty string, or why there is no room.
        public string AddRoom(IReadOnlyList<Vector3> outline)
        {
            if (!RoomEditRules.TryPreparePolygon(outline, catalog.roomDefaults.drawMinimumEdgeLength, RoomOutlines(), out List<Vector3> sanitized, out int equivalent))
            {
                return "방 모양이 올바르지 않습니다. 변이 너무 짧거나 서로 교차합니다.";
            }

            if (equivalent >= 0)
            {
                SelectRoom(equivalent);
                return string.Empty;
            }

            AppendRoom(sanitized);
            SelectRoom(document.rooms.Count - 1);
            return string.Empty;
        }

        // A room on a prepared outline, with the editor's defaults for a hand-drawn room.
        private void AppendRoom(List<Vector3> sanitized)
        {
            document.rooms.Add(new LhWorkRoomDto
            {
                name = UnusedRoomName(),
                floorTextureCode = RoomTextureCodes.Effective(null, catalog.defaultFloorTextureCode),
                ceilingTextureCode = RoomTextureCodes.Effective(null, catalog.defaultCeilingTextureCode),
                isManualRoom = true,
                placementOffset = catalog.roomDefaults.placementOffset,
                boundaryVertices = ToDtos(sanitized),
            });
        }

        public void SelectRoom(int roomIndex)
        {
            SelectedWall = -1;
            SelectedOpening = -1;
            SelectedFurniture = -1;
            SelectedRoom = roomIndex >= 0 && roomIndex < document.rooms.Count ? roomIndex : -1;
        }

        // Every catalog piece, as the furniture menu lists it.
        public IReadOnlyList<LhWebFurnitureItem> FurnitureItems => catalog.furniture ?? new List<LhWebFurnitureItem>();

        // Starts placing a catalog piece at the given install location (FurniturePlacementManager.BeginPlacement);
        // nothing is selected meanwhile. False for an unknown code.
        public bool BeginFurniturePlacement(string itemCode, string location)
        {
            LhWebFurnitureItem? item = catalog.FindFurniture(itemCode);
            if (item == null)
            {
                return false;
            }

            Select(-1);
            placingItem = item;
            if (!string.IsNullOrWhiteSpace(location))
            {
                SetPendingFurnitureLocation(item.code, location);
            }

            placingLocation = PendingLocation(item.code);
            placingYaw = 0f;
            placement = null;
            return true;
        }

        // Moves the preview to the pointer; true when it may be placed there.
        public bool PreviewFurniture(Vector3 pointer)
        {
            if (placingItem == null)
            {
                return false;
            }

            placingPointer = pointer;
            Vector3 scale = FurniturePlacementRules.ScaleForNewPiece(placingItem.rootScale.ToVector3(), placingItem.scaleMultiplier);
            placement = Place(placingItem, pointer, placingYaw, scale, null, -1);
            return placement.Valid;
        }

        // Places the piece where the preview is (FurniturePlacementManager.TryCommitPlacement) and selects it. False
        // when the preview is not on a free spot in a room.
        public bool CommitFurniture()
        {
            if (placingItem == null || placement == null || !placement.Valid)
            {
                return false;
            }

            LhWorkRoomDto? room = FurniturePlacementRules.CommitRoom(MembershipRoom(null, placement.Bounds, placement.Position), placement.Room);
            List<FurnitureDefectCatalogEntry> defects = FurnitureDefects.Clone(PendingDefects(placingItem));
            var piece = new LhWorkFurnitureDto
            {
                catalogCode = placingItem.code ?? string.Empty,
                exportCode = FurnitureCatalogRules.ResolveExportCode(placingItem.exportCode, placingItem.code),
                nativeCode = placingItem.nativeCode ?? string.Empty,
                name = placingItem.prefabName ?? string.Empty,
                furnishLocationCode = placingLocation,
                position = LhWorkVector3Dto.FromVector3(placement.Position),
                eulerAngles = LhWorkVector3Dto.FromVector3(placement.EulerAngles),
                localScale = LhWorkVector3Dto.FromVector3(placement.Scale),
                isPlaced = true,
            };
            SetFurnitureRoom(piece, room, defects);
            document.furniture.Add(piece);
            CancelFurniturePlacement();
            SelectFurniture(document.furniture.Count - 1);
            return true;
        }

        // The install location a catalog piece is placed at: what the menu last chose for it, else its first default
        // defect's location, else the wall.
        public string PendingLocation(string itemCode)
        {
            LhWebFurnitureItem? item = catalog.FindFurniture(itemCode);
            if (item == null)
            {
                return FurniturePlacementRules.InitialLocation(string.Empty);
            }

            return pendingLocations.TryGetValue(item.code, out string? location) ? location : FurnitureDefectRules.PendingLocation(item.defects);
        }

        public bool SetPendingFurnitureLocation(string itemCode, string location)
        {
            LhWebFurnitureItem? item = catalog.FindFurniture(itemCode);
            if (item == null)
            {
                return false;
            }

            pendingLocations[item.code] = FurniturePlacementRules.InitialLocation(location);
            if (placingItem == item)
            {
                placingLocation = pendingLocations[item.code];
            }

            return true;
        }

        // The defect entries offered for the install location of a catalog piece before placing (itemCode), or of the
        // selected piece (empty itemCode), each with whether it is ticked.
        public List<PlanDefectOption> FurnitureDefectOptions(string itemCode)
        {
            var options = new List<PlanDefectOption>();
            if (!TryGetDefectTarget(itemCode, out List<FurnitureDefectCatalogEntry> defects, out string location, out _))
            {
                return options;
            }

            foreach (LhDefectMaterialCode option in FurnitureDefectRules.Options(defectCodes, location))
            {
                options.Add(new PlanDefectOption
                {
                    MaterialCode = option.mblMtrlCd,
                    Name = FurnitureDefectRules.Label(option),
                    Selected = FurnitureDefectRules.IsSelected(defects, option),
                });
            }

            return options;
        }

        // Ticks or unticks an entry (FurnitureDefectPanelController.HandleDefectToggleChanged). A placed piece takes
        // its room's code as the maintenance code and the install location the list was shown for.
        public bool SetFurnitureDefect(string itemCode, string materialCode, bool selected)
        {
            if (!TryGetDefectTarget(itemCode, out List<FurnitureDefectCatalogEntry> defects, out string location, out LhWorkFurnitureDto? piece))
            {
                return false;
            }

            LhDefectMaterialCode? option = FurnitureDefectRules.Options(defectCodes, location).Find(candidate => string.Equals(candidate.mblMtrlCd, materialCode, StringComparison.Ordinal));
            if (option == null)
            {
                return false;
            }

            if (piece == null)
            {
                FurnitureDefects.Toggle(defects, FurnitureDefectRules.EntryFor(option, location, null), selected);
                LhWebFurnitureItem item = catalog.FindFurniture(itemCode)!;
                pendingLocations[item.code] = location;
                return true;
            }

            LhWorkRoomDto? room = RoomNamed(piece.roomName);
            string roomCode = room != null ? LhWorkStateLoadReplay.ResolveRoomCode(room.roomCode, room.roomTypeKey, catalog) : string.Empty;
            FurnitureDefects.Toggle(defects, FurnitureDefectRules.EntryFor(option, location, roomCode), selected);
            piece.furnishLocationCode = location;
            piece.defects = ToDefectDtos(defects);
            return true;
        }

        private bool TryGetDefectTarget(string itemCode, out List<FurnitureDefectCatalogEntry> defects, out string location, out LhWorkFurnitureDto? piece)
        {
            piece = null;
            if (string.IsNullOrEmpty(itemCode))
            {
                if (SelectedFurniture < 0)
                {
                    defects = new List<FurnitureDefectCatalogEntry>();
                    location = string.Empty;
                    return false;
                }

                piece = document.furniture[SelectedFurniture];
                defects = ToEntries(piece.defects);
                location = piece.furnishLocationCode ?? string.Empty;
                return true;
            }

            LhWebFurnitureItem? item = catalog.FindFurniture(itemCode);
            if (item == null)
            {
                defects = new List<FurnitureDefectCatalogEntry>();
                location = string.Empty;
                return false;
            }

            defects = PendingDefects(item);
            location = PendingLocation(item.code);
            return true;
        }

        private List<FurnitureDefectCatalogEntry> PendingDefects(LhWebFurnitureItem item)
        {
            if (!pendingDefects.TryGetValue(item.code, out List<FurnitureDefectCatalogEntry>? defects))
            {
                defects = FurnitureDefects.Clone(item.defects);
                pendingDefects[item.code] = defects;
            }

            return defects;
        }

        private static List<LhWorkFurnitureDefectDto> ToDefectDtos(IEnumerable<FurnitureDefectCatalogEntry> defects)
        {
            var dtos = new List<LhWorkFurnitureDefectDto>();
            foreach (FurnitureDefectCatalogEntry defect in defects)
            {
                if (defect != null)
                {
                    dtos.Add(new LhWorkFurnitureDefectDto { mntnCd = defect.mntnCd ?? string.Empty, locCd = defect.locCd ?? string.Empty, mtrlCd = defect.mtrlCd ?? string.Empty });
                }
            }

            return dtos;
        }

        public void CancelFurniturePlacement()
        {
            placingItem = null;
            placement = null;
        }

        public void SelectFurniture(int index)
        {
            Select(-1);
            SelectedFurniture = index >= 0 && index < document.furniture.Count ? index : -1;
        }

        // The last placed piece whose floor outline holds the point, or -1.
        public int FurnitureAt(Vector3 point)
        {
            for (int i = document.furniture.Count - 1; i >= 0; i--)
            {
                LhWorkFurnitureDto? piece = document.furniture[i];
                LhWebFurnitureItem? item = piece != null ? LhWorkStateLoadReplay.FindFurniture(catalog, piece) : null;
                if (piece != null && piece.isPlaced && item != null &&
                    PolygonXZ.ContainsPoint(point, LhWebFurnitureGeometry.Footprint(item, piece.position.ToVector3(), piece.eulerAngles.ToVector3(), piece.localScale.ToVector3())))
                {
                    return i;
                }
            }

            return -1;
        }

        // Dragging the selected piece keeps the spot it was gripped at under the pointer.
        public bool BeginFurnitureMove(int index, Vector3 pointer)
        {
            SelectFurniture(index);
            LhWorkFurnitureDto? piece = SelectedFurniture >= 0 ? document.furniture[SelectedFurniture] : null;
            LhWebFurnitureItem? item = piece != null ? LhWorkStateLoadReplay.FindFurniture(catalog, piece) : null;
            if (piece == null || item == null)
            {
                return false;
            }

            furnitureMoveBaseline = CopyFurniture(piece);
            Vector3 pivotPointer = piece.position.ToVector3() - item.placementOffset.ToVector3();
            furnitureMoveGrip = pivotPointer - pointer;
            furnitureMoveGrip.y = 0f;
            return true;
        }

        // Moves the dragged piece; true when it may stay there.
        public bool MoveFurniture(Vector3 pointer)
        {
            if (furnitureMoveBaseline == null || SelectedFurniture < 0)
            {
                return false;
            }

            LhWorkFurnitureDto piece = document.furniture[SelectedFurniture];
            LhWebFurnitureItem item = LhWorkStateLoadReplay.FindFurniture(catalog, piece)!;
            placement = Place(item, pointer + furnitureMoveGrip, piece.eulerAngles.y, piece.localScale.ToVector3(), RoomNamed(furnitureMoveBaseline.roomName), SelectedFurniture);
            piece.position = LhWorkVector3Dto.FromVector3(placement.Position);
            piece.eulerAngles = LhWorkVector3Dto.FromVector3(placement.EulerAngles);
            return placement.Valid;
        }

        // Released on a free spot in a room the piece stays and takes that room; anywhere else it goes back.
        public void EndFurnitureMove()
        {
            if (furnitureMoveBaseline != null && SelectedFurniture >= 0)
            {
                LhWorkFurnitureDto piece = document.furniture[SelectedFurniture];
                if (placement != null && placement.Valid)
                {
                    LhWorkRoomDto? room = FurniturePlacementRules.CommitRoom(MembershipRoom(RoomNamed(furnitureMoveBaseline.roomName), placement.Bounds, placement.Position), placement.Room);
                    SetFurnitureRoom(piece, room, ToEntries(piece.defects));
                }
                else
                {
                    document.furniture[SelectedFurniture] = furnitureMoveBaseline;
                }
            }

            furnitureMoveBaseline = null;
            placement = null;
        }

        // Q (-1) and E (+1) turn the piece being placed, or the selected piece, by the tool's step. A placed piece
        // turns where it stands, with no new check and no new room, as the editor turns it.
        public bool RotateFurniture(int direction)
        {
            float step = catalog.furnitureDefaults.rotationStepDegrees * Math.Sign(direction);
            if (placingItem != null)
            {
                placingYaw += step;
                PreviewFurniture(placingPointer);
                return true;
            }

            if (SelectedFurniture < 0)
            {
                return false;
            }

            LhWorkFurnitureDto piece = document.furniture[SelectedFurniture];
            LhWebFurnitureItem? item = LhWorkStateLoadReplay.FindFurniture(catalog, piece);
            Vector3 defaultEuler = item != null ? item.defaultEulerAngles.ToVector3() : piece.eulerAngles.ToVector3();
            piece.eulerAngles = LhWorkVector3Dto.FromVector3(FurniturePlacementMath.PlacementEuler(defaultEuler, piece.eulerAngles.y + step));
            return true;
        }

        public bool SetFurnitureLocation(string location)
        {
            if (SelectedFurniture < 0)
            {
                return false;
            }

            document.furniture[SelectedFurniture].furnishLocationCode = FurniturePlacementRules.InitialLocation(location);
            return true;
        }

        public bool DeleteSelectedFurniture()
        {
            if (SelectedFurniture < 0 || IsInGesture)
            {
                return false;
            }

            document.furniture.RemoveAt(SelectedFurniture);
            SelectedFurniture = -1;
            return true;
        }

        // FurniturePlacementManager.ApplyPreviewTransform and UpdatePlacementValidity for a pointer on the plan.
        private FurniturePlacement Place(LhWebFurnitureItem item, Vector3 pointer, float yaw, Vector3 scale, LhWorkRoomDto? currentRoom, int ignoredPiece)
        {
            LhWorkRoomDto? pointerRoom = RoomContaining(pointer);
            float floorY = PlaneY + (pointerRoom != null ? pointerRoom.placementOffset.y : 0f);
            Vector3 offset = item.placementOffset.ToVector3();
            FurnitureDefaultsOf(out float yOffset, out bool snap, out float gridSize, out float padding);
            Vector3 position = FurniturePlacementRules.PlacementPosition(new Vector3(pointer.x, floorY, pointer.z), offset, snap, gridSize);
            Vector3 euler = FurniturePlacementMath.PlacementEuler(item.defaultEulerAngles.ToVector3(), yaw);
            Bounds bounds = LhWebFurnitureGeometry.WorldBounds(item, position, euler, scale);
            position.y = FurniturePlacementMath.RestOnSurfaceY(position.y, bounds.min.y, FurniturePlacementRules.SurfaceY(floorY, yOffset, offset));
            bounds = LhWebFurnitureGeometry.WorldBounds(item, position, euler, scale);

            LhWorkRoomDto? room = FurniturePlacementRules.PlacementRoom(pointerRoom, MembershipRoom(currentRoom, bounds, position));
            bool overlaps = LhWebFurnitureGeometry.Overlaps(bounds, OtherFurnitureBounds(ignoredPiece), padding);
            return new FurniturePlacement
            {
                Item = item,
                Position = position,
                EulerAngles = euler,
                Scale = scale,
                Bounds = bounds,
                Room = room,
                Valid = FurniturePlacementRules.IsValidPlacement(true, room != null, overlaps),
            };
        }

        private void FurnitureDefaultsOf(out float yOffset, out bool snap, out float gridSize, out float padding)
        {
            LhWebFurnitureDefaults defaults = catalog.furnitureDefaults ?? new LhWebFurnitureDefaults();
            yOffset = defaults.placementYOffset;
            snap = defaults.snapToGrid;
            gridSize = defaults.gridSize;
            padding = defaults.overlapPadding;
        }

        // FurnitureRoomResolver: the current room while the piece is still inside it, else the first room holding it.
        private LhWorkRoomDto? MembershipRoom(LhWorkRoomDto? current, Bounds bounds, Vector3 position)
        {
            if (current != null && FurnitureRoomMembership.ContainsFurniture(RoomOutline(document.rooms.IndexOf(current)), bounds, position))
            {
                return current;
            }

            for (int i = 0; i < document.rooms.Count; i++)
            {
                if (document.rooms[i] != null && FurnitureRoomMembership.ContainsFurniture(RoomOutline(i), bounds, position))
                {
                    return document.rooms[i];
                }
            }

            return null;
        }

        // The room whose floor is under the pointer: the first outline holding the point.
        private LhWorkRoomDto? RoomContaining(Vector3 point)
        {
            for (int i = 0; i < document.rooms.Count; i++)
            {
                List<Vector3> outline = RoomOutline(i);
                if (outline.Count >= 3 && PolygonXZ.ContainsPoint(point, outline))
                {
                    return document.rooms[i];
                }
            }

            return null;
        }

        private LhWorkRoomDto? RoomNamed(string? name)
        {
            return string.IsNullOrWhiteSpace(name) ? null : document.rooms.Find(room => room != null && string.Equals(room.name, name, StringComparison.Ordinal));
        }

        private List<Bounds> OtherFurnitureBounds(int ignoredPiece)
        {
            var bounds = new List<Bounds>();
            for (int i = 0; i < document.furniture.Count; i++)
            {
                LhWorkFurnitureDto? piece = document.furniture[i];
                LhWebFurnitureItem? item = piece != null ? LhWorkStateLoadReplay.FindFurniture(catalog, piece) : null;
                if (i != ignoredPiece && piece != null && piece.isPlaced && item != null)
                {
                    bounds.Add(LhWebFurnitureGeometry.WorldBounds(item, piece.position.ToVector3(), piece.eulerAngles.ToVector3(), piece.localScale.ToVector3()));
                }
            }

            return bounds;
        }

        // The piece's room and the room code on its defects (FurniturePlacementManager.ApplyRoomCodeToDefects).
        private void SetFurnitureRoom(LhWorkFurnitureDto piece, LhWorkRoomDto? room, List<FurnitureDefectCatalogEntry> defects)
        {
            piece.roomName = room?.name ?? string.Empty;
            string roomCode = room != null ? LhWorkStateLoadReplay.ResolveRoomCode(room.roomCode, room.roomTypeKey, catalog) : string.Empty;
            List<FurnitureDefectCatalogEntry> coded = FurniturePlacementRules.DefectsForRoom(defects, roomCode) ?? defects;
            piece.defects = ToDefectDtos(coded);
        }

        private static List<FurnitureDefectCatalogEntry> ToEntries(List<LhWorkFurnitureDefectDto>? defects)
        {
            var entries = new List<FurnitureDefectCatalogEntry>();
            if (defects != null)
            {
                foreach (LhWorkFurnitureDefectDto defect in defects)
                {
                    if (defect != null)
                    {
                        entries.Add(FurnitureDefects.Create(defect.mntnCd, defect.locCd, defect.mtrlCd));
                    }
                }
            }

            return entries;
        }

        private static LhWorkFurnitureDto CopyFurniture(LhWorkFurnitureDto source)
        {
            return new LhWorkFurnitureDto
            {
                catalogCode = source.catalogCode,
                exportCode = source.exportCode,
                nativeCode = source.nativeCode,
                name = source.name,
                furnishLocationCode = source.furnishLocationCode,
                position = source.position,
                eulerAngles = source.eulerAngles,
                localScale = source.localScale,
                isPlaced = source.isPlaced,
                roomName = source.roomName,
                defects = source.defects != null
                    ? source.defects.ConvertAll(defect => defect == null ? null! : new LhWorkFurnitureDefectDto { mntnCd = defect.mntnCd, locCd = defect.locCd, mtrlCd = defect.mtrlCd })
                    : new List<LhWorkFurnitureDefectDto>(),
            };
        }

        // The smallest room holding the point, or -1.
        public int RoomAt(Vector3 point)
        {
            return RoomEditRules.PickRoom(point, RoomOutlines());
        }

        // Moving a whole room: every corner follows the snapped pointer from where the drag started.
        public bool BeginRoomDrag(int roomIndex, Vector3 start, EditModifiers modifiers)
        {
            SelectRoom(roomIndex);
            if (SelectedRoom < 0 || RoomOutline(SelectedRoom).Count < 3)
            {
                return false;
            }

            roomDragBaseline = RoomOutline(SelectedRoom);
            roomDragStart = SnapRoomPoint(start, null, null, modifiers, SelectedRoom);
            roomDragVertex = -1;
            return true;
        }

        public bool DragRoom(Vector3 point, EditModifiers modifiers)
        {
            if (roomDragBaseline == null || roomDragVertex >= 0 || SelectedRoom < 0)
            {
                return false;
            }

            Vector3 snapped = SnapRoomPoint(point, roomDragStart, null, modifiers, SelectedRoom);
            List<Vector3> moved = RoomEditRules.Translate(roomDragBaseline, roomDragStart, snapped);
            if (!RoomPolygonValidationUtility.IsValidPolygon(moved))
            {
                return false;
            }

            SetRoomOutline(SelectedRoom, moved);
            return true;
        }

        // Moving one corner of the selected room (RoomHandleManager): Alt snaps to the grid (Shift also locks the
        // axis), Shift alone to the closest wall face. A frame that would spoil the outline is skipped.
        public bool BeginRoomVertexDrag(int vertexIndex)
        {
            if (SelectedRoom < 0)
            {
                return false;
            }

            List<Vector3> outline = RoomOutline(SelectedRoom);
            if (outline.Count < 3 || vertexIndex < 0 || vertexIndex >= outline.Count)
            {
                return false;
            }

            roomDragBaseline = outline;
            roomDragVertex = vertexIndex;
            return true;
        }

        // What the last room corner drag frame snapped to, for the page to show.
        public WallDrawSnapResult LastRoomVertexSnap { get; private set; } = new WallDrawSnapResult();

        // With a snap radius (the web), a corner with no modifier snaps as wall drawing does, from where the drag
        // started; it lines up with the room's other corners but never lands on one (or on a wall end there).
        public Vector3 DragRoomVertex(Vector3 raw, EditModifiers modifiers, float snapRadius = 0f)
        {
            raw.y = PlaneY;
            LastRoomVertexSnap = new WallDrawSnapResult { Point = raw };
            if (roomDragBaseline == null || roomDragVertex < 0 || SelectedRoom < 0)
            {
                return raw;
            }

            Vector3 point = raw;
            List<Vector3> current = RoomOutline(SelectedRoom);
            Vector3 anchor = current[roomDragVertex];
            if (modifiers.Grid)
            {
                point = WallSnapRules.BasePoint(raw, anchor, modifiers.Axis, true, SnapSettings.GridSize);
                LastRoomVertexSnap = new WallDrawSnapResult { Point = point, Kind = WallDrawSnapKind.Grid };
            }
            else if (modifiers.Axis && RoomEditRules.TryClosestWallFacePoint(raw, WallFaceSegments(), catalog.roomDefaults.wallFaceSnapDistance, out Vector3 face))
            {
                point.x = face.x;
                point.z = face.z;
                LastRoomVertexSnap = new WallDrawSnapResult { Point = point, Kind = WallDrawSnapKind.Wall };
            }
            else if (!modifiers.Axis && snapRadius > 0f)
            {
                var ownCorners = new List<Vector3>();
                for (int i = 0; i < roomDragBaseline.Count; i++)
                {
                    if (i != roomDragVertex)
                    {
                        ownCorners.Add(roomDragBaseline[i]);
                    }
                }

                List<Vector3> vertices = RoomSnapVertices(SelectedRoom, null);
                vertices.RemoveAll(vertex => ownCorners.Exists(corner => FlatLength(corner, vertex) <= EndpointMergeThreshold));
                LastRoomVertexSnap = WallDrawSnap.Snap(raw, roomDragBaseline[roomDragVertex], vertices, CollectSnapSegments(-1), snapRadius, false, ownCorners);
                point = LastRoomVertexSnap.Point;
            }

            if (RoomEditRules.TryMoveVertex(roomDragBaseline, roomDragVertex, point, catalog.roomDefaults.cornerMinimumEdgeLength, out List<Vector3> moved))
            {
                SetRoomOutline(SelectedRoom, moved);
            }

            return point;
        }

        // Ends either room drag; an outline left invalid goes back to how the drag found it.
        public void EndRoomDrag()
        {
            if (roomDragBaseline != null && SelectedRoom >= 0)
            {
                List<Vector3> final = PolygonUtility.CreateSanitizedPolygonCopy(RoomOutline(SelectedRoom));
                float minimumEdge = roomDragVertex >= 0 ? catalog.roomDefaults.cornerMinimumEdgeLength : RoomPolygonValidationUtility.DefaultMinimumEdgeLength;
                if (!RoomPolygonValidationUtility.IsValidPolygon(final, minimumEdge, RoomEditRules.MinimumArea))
                {
                    SetRoomOutline(SelectedRoom, roomDragBaseline);
                }
            }

            roomDragBaseline = null;
            roomDragVertex = -1;
        }

        // RoomManager.UpdateRoomMetadata for the selected room; a null value keeps the current one.
        public bool SetRoomMetadata(string? name, string? roomCode, string? nativeCode, string? floorTextureCode, string? ceilingTextureCode)
        {
            if (SelectedRoom < 0)
            {
                return false;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            string oldName = room.name ?? string.Empty;
            ApplyMetadata(room, name ?? room.name, room.roomTypeKey, roomCode, nativeCode, floorTextureCode, ceilingTextureCode);
            RenameFurnitureRoom(room, oldName);
            return true;
        }

        // Choosing a type writes that type's code over the room code (RoomAuthoringPanelManager.ApplySelectedRoomType).
        public bool SetRoomType(string typeKey)
        {
            if (SelectedRoom < 0)
            {
                return false;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            bool found = TryGetRoomTypeCode(typeKey, out int code);
            ApplyMetadata(room, room.name, typeKey ?? string.Empty, RoomEditRules.CodeAfterTypeChange(room.roomCode, found, code), null, null, null);
            return true;
        }

        public bool SetRoomBaseboardMode(int mode)
        {
            if (SelectedRoom < 0 || mode < (int)BaseboardMode.Auto || mode > (int)BaseboardMode.ForceOff)
            {
                return false;
            }

            document.rooms[SelectedRoom].baseboardMode = mode;
            return true;
        }

        // The web can delete a room; the editor removes rooms only with their walls.
        public bool DeleteSelectedRoom()
        {
            if (SelectedRoom < 0 || IsInGesture)
            {
                return false;
            }

            document.rooms.RemoveAt(SelectedRoom);
            SelectedRoom = -1;
            ForgetRemovedRooms();
            return true;
        }

        // Furniture finds its room by name, so a new room never takes a name a room or a piece still holds.
        private string UnusedRoomName()
        {
            for (int index = document.rooms.Count; ; index++)
            {
                string name = WallNames.RoomObjectName(index);
                if (RoomNamed(name) == null && !document.furniture.Exists(piece => piece != null && string.Equals(piece.roomName, name, StringComparison.Ordinal)))
                {
                    return name;
                }
            }
        }

        // Pieces whose room is gone have no room, as the editor's pieces lose a destroyed room.
        private void ForgetRemovedRooms()
        {
            foreach (LhWorkFurnitureDto? piece in document.furniture)
            {
                if (piece != null && !string.IsNullOrEmpty(piece.roomName) && RoomNamed(piece.roomName) == null)
                {
                    piece.roomName = string.Empty;
                }
            }
        }

        // Pieces in a renamed room follow it, unless another room still has the old name.
        private void RenameFurnitureRoom(LhWorkRoomDto room, string oldName)
        {
            string newName = room.name ?? string.Empty;
            if (string.IsNullOrEmpty(oldName) || string.Equals(oldName, newName, StringComparison.Ordinal) || RoomNamed(oldName) != null)
            {
                return;
            }

            foreach (LhWorkFurnitureDto? piece in document.furniture)
            {
                if (piece != null && string.Equals(piece.roomName, oldName, StringComparison.Ordinal))
                {
                    piece.roomName = newName;
                }
            }
        }

        private void ApplyMetadata(LhWorkRoomDto room, string? name, string? typeKey, string? roomCode, string? nativeCode, string? floor, string? ceiling)
        {
            RoomMetadata resolved = RoomEditRules.ResolveMetadata(
                new RoomMetadata
                {
                    RoomCode = room.roomCode,
                    NativeCode = room.roomNativeCode,
                    FloorTextureCode = room.floorTextureCode,
                    CeilingTextureCode = room.ceilingTextureCode,
                },
                name,
                typeKey,
                roomCode,
                nativeCode,
                floor,
                ceiling,
                catalog.defaultFloorTextureCode,
                catalog.defaultCeilingTextureCode);
            room.name = resolved.Name;
            room.roomTypeKey = resolved.TypeKey;
            room.roomCode = resolved.RoomCode;
            room.roomNativeCode = resolved.NativeCode;
            room.floorTextureCode = resolved.FloorTextureCode;
            room.ceilingTextureCode = resolved.CeilingTextureCode;
        }

        private bool TryGetRoomTypeCode(string? typeKey, out int code)
        {
            code = 0;
            if (string.IsNullOrWhiteSpace(typeKey) || catalog.roomTypes == null)
            {
                return false;
            }

            foreach (LhWebRoomType type in catalog.roomTypes)
            {
                if (type != null && string.Equals((type.name ?? string.Empty).Trim(), typeKey.Trim(), StringComparison.Ordinal))
                {
                    code = type.code;
                    return true;
                }
            }

            return false;
        }

        private List<IReadOnlyList<Vector3>> RoomOutlines()
        {
            var outlines = new List<IReadOnlyList<Vector3>>(document.rooms.Count);
            for (int i = 0; i < document.rooms.Count; i++)
            {
                outlines.Add(RoomOutline(i));
            }

            return outlines;
        }

        private List<Vector3> RoomOutline(int roomIndex)
        {
            var outline = new List<Vector3>();
            LhWorkRoomDto? room = document.rooms[roomIndex];
            if (room?.boundaryVertices != null)
            {
                foreach (LhWorkVector3Dto vertex in room.boundaryVertices)
                {
                    outline.Add(vertex.ToVector3());
                }
            }

            return outline;
        }

        // A reshaped room is a hand-drawn room again (Room.SetManualBoundaryVertices).
        private void SetRoomOutline(int roomIndex, IReadOnlyList<Vector3> outline)
        {
            LhWorkRoomDto room = document.rooms[roomIndex];
            room.boundaryVertices = ToDtos(outline);
            room.isManualRoom = true;
        }

        private static List<PlanPoint> ToPlanPoints(IReadOnlyList<Vector3> points)
        {
            var planPoints = new List<PlanPoint>(points.Count);
            foreach (Vector3 point in points)
            {
                planPoints.Add(FloorPlanBuilder.ToPoint(point));
            }

            return planPoints;
        }

        private static List<LhWorkVector3Dto> ToDtos(IReadOnlyList<Vector3> points)
        {
            var dtos = new List<LhWorkVector3Dto>(points.Count);
            foreach (Vector3 point in points)
            {
                dtos.Add(LhWorkVector3Dto.FromVector3(point));
            }

            return dtos;
        }

        // Both faces of every wall line, for the Shift corner snap.
        private List<WallSnapSegment> WallFaceSegments()
        {
            var segments = new List<WallSnapSegment>();
            foreach (LhWorkWallDto wall in document.walls)
            {
                Vector3 start = wall.start.ToVector3();
                Vector3 end = wall.end.ToVector3();
                if (FlatLength(start, end) < catalog.roomDefaults.cornerMinimumEdgeLength)
                {
                    continue;
                }

                Vector3 right = WallSideXZ.RightNormal((end - start).normalized);
                RoomEditRules.AddWallFaceSegments(new WallSnapSegment { start = start, end = end }, Mathf.Max(0f, wall.thickness * 0.5f), right, segments);
            }

            return segments;
        }

        // The plan to draw: walls named as the save will name them, with the handles and the selection.
        public FloorPlan BuildPlan()
        {
            return draggingSplitPoint ? BuildPlanAsReleased() : BuildCurrentPlan();
        }

        // While a split point is dragged, the plan shows what releasing it now gives: openings the point passed stay
        // where they are, on the neighbour's side, instead of being squeezed into the shrinking wall (the editor
        // shows them squeezed until release). The document itself only changes on release.
        private FloorPlan BuildPlanAsReleased()
        {
            List<LhWorkWallDto> walls = CloneWalls(document.walls);
            var roomIds = new List<(List<string> WallIds, List<string> ManualIds, List<string> ExcludedIds)>();
            foreach (LhWorkRoomDto room in document.rooms)
            {
                roomIds.Add((CopyIds(room?.wallIds), CopyIds(room?.manualWallIds), CopyIds(room?.baseboardExcludedWallIds)));
            }

            int selectedWall = SelectedWall;
            int selectedOpening = SelectedOpening;
            int vertexIdCounter = nextVertexId;
            try
            {
                RepartitionAt(draggingVertexId);
                return BuildCurrentPlan();
            }
            finally
            {
                document.walls = walls;
                for (int i = 0; i < document.rooms.Count; i++)
                {
                    if (document.rooms[i] != null)
                    {
                        document.rooms[i].wallIds = roomIds[i].WallIds;
                        document.rooms[i].manualWallIds = roomIds[i].ManualIds;
                        document.rooms[i].baseboardExcludedWallIds = roomIds[i].ExcludedIds;
                    }
                }

                SelectedWall = selectedWall;
                SelectedOpening = selectedOpening;
                nextVertexId = vertexIdCounter;
            }
        }

        private static List<string> CopyIds(List<string>? ids)
        {
            return ids != null ? new List<string>(ids) : new List<string>();
        }

        private FloorPlan BuildCurrentPlan()
        {
            FloorPlan plan = FloorPlanBuilder.Build(document);
            for (int i = 0; i < plan.Walls.Count && i < document.walls.Count; i++)
            {
                plan.Walls[i].Name = WallNames.RootName(i, document.walls.Count);
            }

            foreach (EditHandle handle in CollectHandles())
            {
                plan.Handles.Add(new PlanHandle { VertexId = handle.VertexId, Point = FloorPlanBuilder.ToPoint(handle.Point), IsSplitPoint = handle.IsSplitPoint });
            }

            plan.SelectedWall = SelectedWall;
            plan.SelectedOpening = SelectedOpening;
            plan.SelectedRoom = SelectedRoom;
            plan.SelectedFurniture = SelectedFurniture;
            AddRoomWallLists(plan);
            foreach (PlanFurniture planPiece in plan.Furniture)
            {
                LhWorkFurnitureDto? piece = planPiece.Index >= 0 && planPiece.Index < document.furniture.Count ? document.furniture[planPiece.Index] : null;
                LhWebFurnitureItem? item = piece != null ? LhWorkStateLoadReplay.FindFurniture(catalog, piece) : null;
                if (piece != null)
                {
                    planPiece.DefectCount = piece.defects?.Count ?? 0;
                }

                if (piece != null && item != null)
                {
                    planPiece.DisplayName = string.IsNullOrWhiteSpace(item.displayName) ? item.prefabName : item.displayName;
                    planPiece.Footprint = ToPlanPoints(LhWebFurnitureGeometry.Footprint(item, piece.position.ToVector3(), piece.eulerAngles.ToVector3(), piece.localScale.ToVector3()));
                    Bounds bounds = LhWebFurnitureGeometry.WorldBounds(item, piece.position.ToVector3(), piece.eulerAngles.ToVector3(), piece.localScale.ToVector3());
                    planPiece.BottomY = bounds.min.y;
                    planPiece.TopY = bounds.max.y;
                    planPiece.Model = item.model ?? string.Empty;
                    planPiece.WorldPosition = PlanVector3.From(piece.position.ToVector3());
                    planPiece.EulerAngles = PlanVector3.From(piece.eulerAngles.ToVector3());
                    planPiece.Scale = PlanVector3.From(piece.localScale.ToVector3());
                }
            }

            if (placingItem != null && placement != null)
            {
                plan.FurniturePreview = new PlanFurniturePreview
                {
                    Footprint = ToPlanPoints(LhWebFurnitureGeometry.Footprint(placement.Item, placement.Position, placement.EulerAngles, placement.Scale)),
                    Valid = placement.Valid,
                };
            }

            return plan;
        }

        // Vertex groups: wall ends with the same id, at their average. Ends with a hidden handle are left out.
        public List<EditHandle> CollectHandles()
        {
            var handles = new List<EditHandle>();
            var byId = new Dictionary<int, EditHandle>();
            var points = new Dictionary<int, List<Vector3>>();
            for (int i = 0; i < document.walls.Count; i++)
            {
                LhWorkWallDto wall = document.walls[i];
                AddEndpoint(wall.startVertexId, wall.suppressStartHandle, wall.startSplitPoint, wall.start.ToVector3());
                AddEndpoint(wall.endVertexId, wall.suppressEndHandle, wall.endSplitPoint, wall.end.ToVector3());
            }

            foreach (EditHandle handle in handles)
            {
                WallVertexGraph.TryAveragePoint(points[handle.VertexId], PlaneY, out Vector3 average);
                handle.Point = average;
            }

            return handles;

            void AddEndpoint(int vertexId, bool suppressed, bool splitPoint, Vector3 point)
            {
                if (vertexId <= 0 || suppressed)
                {
                    return;
                }

                if (!byId.TryGetValue(vertexId, out EditHandle? handle))
                {
                    handle = new EditHandle { VertexId = vertexId };
                    byId[vertexId] = handle;
                    handles.Add(handle);
                    points[vertexId] = new List<Vector3>();
                }

                handle.IsSplitPoint |= splitPoint;
                points[vertexId].Add(point);
            }
        }

        // Split points slide along their wall line; any other group moves freely.
        public bool BeginDrag(int vertexId)
        {
            EndDragWithoutMerge();
            EditHandle? handle = CollectHandles().Find(candidate => candidate.VertexId == vertexId);
            if (handle == null)
            {
                return false;
            }

            draggingVertexId = vertexId;
            draggingSplitPoint = handle.IsSplitPoint;
            dragAnchor = handle.Point;
            dragBaseline = CloneWalls(document.walls);
            return true;
        }

        // What the last handle drag frame snapped to (WallDrawSnap), for the page to show.
        public WallDrawSnapResult LastDragSnap { get; private set; } = new WallDrawSnapResult();

        // Moves the dragged group to the snapped point and returns that point. Every frame starts again from the
        // drag-start walls, as the editor measures walls with openings from the drag-start layout. With a snap radius
        // (world units; the page sizes it from screen pixels) the point snaps without modifier keys as wall drawing
        // does, measured from the drag start, and never onto the far end of a wall on the dragged corner; without
        // one it snaps as the editor's handle drag does (Ctrl for vertices). Alt's grid wins either way.
        public Vector3 Drag(Vector3 raw, EditModifiers modifiers, float snapRadius = 0f)
        {
            LastDragSnap = new WallDrawSnapResult { Point = raw };
            if (!IsDragging || dragBaseline == null)
            {
                return raw;
            }

            raw.y = PlaneY;
            if (draggingSplitPoint)
            {
                return DragSplitPoint(raw);
            }

            RestoreBaseline();
            Vector3 snapped;
            if (snapRadius > 0f && !modifiers.Grid)
            {
                List<Vector3> farEnds = FarEndsOf(draggingVertexId);
                List<Vector3> vertices = CollectVertexPoints(draggingVertexId);
                vertices.RemoveAll(vertex => farEnds.Exists(end => FlatLength(end, vertex) <= EndpointMergeThreshold));
                LastDragSnap = WallDrawSnap.Snap(raw, dragAnchor, vertices, CollectSnapSegments(draggingVertexId), snapRadius, modifiers.Axis, farEnds);
                snapped = LastDragSnap.Point;
            }
            else
            {
                snapped = WallSnapRules.SnapHandleDragPoint(
                    raw,
                    dragAnchor,
                    ToSnapModifiers(modifiers),
                    SnapSettings,
                    CollectVertexPoints(draggingVertexId),
                    CollectSnapSegments(draggingVertexId)).Point;
                LastDragSnap = new WallDrawSnapResult { Point = snapped, Kind = modifiers.Grid ? WallDrawSnapKind.Grid : WallDrawSnapKind.None };
            }

            ApplyVertexDrag(draggingVertexId, snapped);
            return snapped;
        }

        // The other ends of the walls that meet at the vertex.
        private List<Vector3> FarEndsOf(int vertexId)
        {
            var ends = new List<Vector3>();
            foreach (LhWorkWallDto wall in document.walls)
            {
                if (wall.startVertexId == vertexId && wall.endVertexId != vertexId)
                {
                    ends.Add(wall.end.ToVector3());
                }
                else if (wall.endVertexId == vertexId && wall.startVertexId != vertexId)
                {
                    ends.Add(wall.start.ToVector3());
                }
            }

            return ends;
        }

        // Released near another group (within 0.12), the dragged ends land on that group's first end and take its id.
        public void EndDrag()
        {
            if (!IsDragging)
            {
                return;
            }

            int vertexId = draggingVertexId;
            List<EditHandle> handles = CollectHandles();
            EditHandle? source = handles.Find(candidate => candidate.VertexId == vertexId);
            EditHandle? target = source != null && !draggingSplitPoint
                ? WallVertexGraph.FindClosest(handles, handle => handle.Point, source.Point, EndpointMergeThreshold * EndpointMergeThreshold, source)
                : null;
            if (target != null && TryGetFirstEndpoint(target.VertexId, out Vector3 targetPoint))
            {
                RestoreBaseline();
                ApplyVertexDrag(vertexId, targetPoint);
                for (int i = 0; i < document.walls.Count; i++)
                {
                    LhWorkWallDto wall = document.walls[i];
                    int startId = wall.startVertexId;
                    int endId = wall.endVertexId;
                    WallVertexGraph.Relabel(ref startId, ref endId, vertexId, target.VertexId);
                    wall.startVertexId = startId;
                    wall.endVertexId = endId;
                }

                vertexId = target.VertexId;
            }

            RepartitionAt(vertexId);
            EndDragWithoutMerge();
        }

        // Splits the wall at the point closest to where it was clicked, as the editor's split point tool does: two
        // walls with new ids replace it, the split ends are split points, and the openings go to the side they are
        // on. The first new wall is selected. An empty string, or why the wall was not split.
        public string SplitWall(int wallIndex, Vector3 point)
        {
            if (wallIndex < 0 || wallIndex >= document.walls.Count)
            {
                return "나눌 벽을 찾을 수 없습니다.";
            }

            LhWorkWallDto wall = document.walls[wallIndex];
            OpeningContainerData line = ToContainer(wall);
            var leftOpenings = new List<OpeningData>();
            var rightOpenings = new List<OpeningData>();
            Vector3 splitPoint;
            if (HasOpenings(wall))
            {
                if (!OpeningContainerSplitPlanner.TryGetSplitDistance(line, point, MinimumWallLength, out float splitDistance))
                {
                    return "벽 끝에 너무 가깝습니다.";
                }

                List<OpeningData> openings = SortedOpenings(wall);
                if (OpeningContainerSplitPlanner.SplitDistanceOverlapsOpeningSpan(openings, splitDistance))
                {
                    return "문·창 위에는 분할점을 둘 수 없습니다.";
                }

                OpeningContainerSplitPlanner.PartitionOpeningsForSplit(openings, splitDistance, leftOpenings, rightOpenings);
                splitPoint = line.WallStart + line.WallDirection * splitDistance;
            }
            else if (!SegmentXZ.TryProjectInteriorPoint(wall.start.ToVector3(), wall.end.ToVector3(), point, MinimumWallLength, out splitPoint))
            {
                return "벽 끝에 너무 가깝습니다.";
            }

            OpeningContainerSplitPlanner.PlanSplit(line, splitPoint, leftOpenings, rightOpenings, out WallSplitSide left, out WallSplitSide right);
            int first = ReplaceWalls(new List<LhWorkWallDto> { wall }, new[] { left, right }, wall);
            Select(first);
            return string.Empty;
        }

        // HandleManager split point drag: the point slides along the straight walls that meet at it, stays out of
        // the openings of the walls that hold them, and a frame that would leave a wall too short is skipped,
        // leaving the walls where the last taken frame put them.
        private Vector3 DragSplitPoint(Vector3 raw)
        {
            List<int> connected = WallsAtVertex(draggingVertexId);
            var lineData = new List<LinearChainElementData>(connected.Count);
            var elements = new List<SplitDragElement>(connected.Count);
            for (int i = 0; i < connected.Count; i++)
            {
                int index = connected[i];
                LinearChainElementData data = ElementData(index);
                lineData.Add(data);
                LhWorkWallDto baseline = dragBaseline![index];
                elements.Add(new SplitDragElement
                {
                    data = data,
                    isContainer = data.isContainer,
                    hasBaseline = data.isContainer,
                    baseline = ToContainer(baseline),
                    baselineOpenings = SortedOpenings(baseline),
                });
            }

            Vector3 point = raw;
            if (LinearSplitChainPlanner.TryGetSplitPointDragSegment(draggingVertexId, lineData, MinimumWallLength, PlaneY, out Vector3 segmentStart, out Vector3 segmentEnd))
            {
                point = SegmentXZ.ConstrainToInterior(raw, segmentStart, segmentEnd, MinimumWallLength, PlaneY);
            }

            point = SplitPointDragRules.Constrain(draggingVertexId, elements, point, MinimumWallLength, PlaneY);
            if (!SplitPointDragRules.CanApply(draggingVertexId, elements, point, MinimumWallLength, PlaneY))
            {
                return CollectHandles().Find(handle => handle.VertexId == draggingVertexId)?.Point ?? point;
            }

            RestoreBaseline();
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < connected.Count; i++)
                {
                    int index = connected[i];
                    bool isContainer = HasOpenings(document.walls[index]);
                    if (isContainer != (pass == 1))
                    {
                        continue;
                    }

                    LinearSplitChainPlanner.MoveVertex(ElementData(index), draggingVertexId, point, out Vector3 start, out Vector3 end);
                    start.y = PlaneY;
                    end.y = PlaneY;
                    if (isContainer)
                    {
                        ApplyContainerSpan(index, start, end);
                    }
                    else
                    {
                        SetEnds(document.walls[index], start, end);
                    }
                }
            }

            return point;
        }

        // HandleManager.FinalizeDraggedOpeningContainers: a wall that held openings when the drag started and meets a
        // plain wall at the released group hands the openings that passed the group over to that wall's side; both
        // are replaced by new walls.
        private void RepartitionAt(int vertexId)
        {
            if (dragBaseline == null || vertexId <= 0)
            {
                return;
            }

            var baselineOf = new Dictionary<LhWorkWallDto, LhWorkWallDto>();
            for (int i = 0; i < document.walls.Count && i < dragBaseline.Count; i++)
            {
                baselineOf[document.walls[i]] = dragBaseline[i];
            }

            var containers = new List<LhWorkWallDto>();
            foreach (int index in WallsAtVertex(vertexId))
            {
                if (HasOpenings(document.walls[index]))
                {
                    containers.Add(document.walls[index]);
                }
            }

            foreach (LhWorkWallDto container in containers)
            {
                if (!document.walls.Contains(container) || !baselineOf.TryGetValue(container, out LhWorkWallDto? baseline) || !HasOpenings(baseline))
                {
                    continue;
                }

                LhWorkWallDto? adjacent = null;
                foreach (int index in WallsAtVertex(vertexId))
                {
                    if (!HasOpenings(document.walls[index]))
                    {
                        adjacent = document.walls[index];
                        break;
                    }
                }

                if (adjacent == null || !TryGetFarEnd(adjacent, vertexId, out WallEndInfo farEnd))
                {
                    continue;
                }

                Vector3 splitPoint = CollectHandles().Find(handle => handle.VertexId == vertexId)?.Point ?? farEnd.point;
                if (OpeningContainerSplitPlanner.TryPlanRepartition(
                        ToContainer(container),
                        ToContainer(baseline),
                        SortedOpenings(baseline),
                        farEnd,
                        vertexId,
                        splitPoint,
                        MinimumWallLength,
                        out WallSplitSide left,
                        out WallSplitSide right))
                {
                    ReplaceWalls(new List<LhWorkWallDto> { container, adjacent }, new[] { left, right }, baseline);
                    SelectedWall = -1;
                    SelectedOpening = -1;
                }
            }
        }

        private static bool TryGetFarEnd(LhWorkWallDto wall, int vertexId, out WallEndInfo farEnd)
        {
            if (wall.startVertexId == vertexId)
            {
                farEnd = new WallEndInfo { point = wall.end.ToVector3(), vertexId = wall.endVertexId, suppressHandle = wall.suppressEndHandle, splitPoint = wall.endSplitPoint };
                return true;
            }

            if (wall.endVertexId == vertexId)
            {
                farEnd = new WallEndInfo { point = wall.start.ToVector3(), vertexId = wall.startVertexId, suppressHandle = wall.suppressStartHandle, splitPoint = wall.startSplitPoint };
                return true;
            }

            farEnd = default;
            return false;
        }

        // Removes the walls and appends a new wall for every side long enough, as the editor builds the new walls
        // after the existing ones. The new walls copy the template's size and texture, get new ids, and take the
        // rooms' references to the removed walls. Returns the index of the first new wall, or -1.
        private int ReplaceWalls(List<LhWorkWallDto> removed, IReadOnlyList<WallSplitSide> sides, LhWorkWallDto template)
        {
            var removedIds = new List<string>();
            foreach (LhWorkWallDto wall in removed)
            {
                if (!string.IsNullOrWhiteSpace(wall.id))
                {
                    removedIds.Add(wall.id);
                }

                document.walls.Remove(wall);
            }

            int first = -1;
            var addedIds = new List<string>();
            var added = new List<LhWorkWallDto>();
            foreach (WallSplitSide side in sides)
            {
                if (!side.IsKept(MinimumWallLength))
                {
                    continue;
                }

                var wall = new LhWorkWallDto
                {
                    id = Guid.NewGuid().ToString("N"),
                    name = string.Empty,
                    start = LhWorkVector3Dto.FromVector3(side.start),
                    end = LhWorkVector3Dto.FromVector3(side.end),
                    thickness = template.thickness,
                    height = template.height,
                    centerY = template.centerY,
                    textureCode = template.textureCode ?? string.Empty,
                    startVertexId = side.startVertexId,
                    endVertexId = side.endVertexId,
                    suppressStartHandle = side.suppressStartHandle,
                    suppressEndHandle = side.suppressEndHandle,
                    startSplitPoint = side.startSplitPoint,
                    endSplitPoint = side.endSplitPoint,
                    openings = new List<LhWorkOpeningDto>(),
                };
                WriteOpenings(wall, side.openings ?? new List<OpeningData>(), -1);
                document.walls.Add(wall);
                added.Add(wall);
                addedIds.Add(wall.id);
                if (first < 0)
                {
                    first = document.walls.Count - 1;
                }
            }

            // Ids are given once every new wall is in, as the editor does after building them, so a new end never takes
            // an id another new wall still holds.
            foreach (LhWorkWallDto wall in added)
            {
                AssignVertexIds(wall);
            }

            LhWorkStateRoomWallIds.Replace(document.rooms, removedIds, addedIds);
            return first;
        }

        private void EndDragWithoutMerge()
        {
            draggingVertexId = 0;
            draggingSplitPoint = false;
            dragBaseline = null;
        }

        private void ResetState()
        {
            SelectedWall = -1;
            SelectedOpening = -1;
            SelectedRoom = -1;
            SelectedFurniture = -1;
            placingItem = null;
            placement = null;
            furnitureMoveBaseline = null;
            roomDragBaseline = null;
            roomDragVertex = -1;
            draggingOpening = false;
            EndDragWithoutMerge();
            nextVertexId = 1;
            appliedRecognition = null;
        }

        private void RestoreBaseline()
        {
            if (dragBaseline == null)
            {
                return;
            }

            for (int i = 0; i < dragBaseline.Count && i < document.walls.Count; i++)
            {
                CopyWall(dragBaseline[i], document.walls[i]);
            }
        }

        // HandleManager.ApplyVertexDrag for a group that is not a split point.
        private void ApplyVertexDrag(int vertexId, Vector3 point)
        {
            point.y = PlaneY;
            if (TryApplyContainerEndpointDrag(vertexId, point))
            {
                return;
            }

            List<int> connected = WallsAtVertex(vertexId);
            if (!TryApplySplitChainEndpointDrag(vertexId, connected, point))
            {
                for (int i = 0; i < connected.Count; i++)
                {
                    MoveVertex(document.walls[connected[i]], vertexId, point);
                }
            }
        }

        // HandleManager.TryApplyOpeningContainerEndpointDrag: the first wall with openings whose end is the group.
        private bool TryApplyContainerEndpointDrag(int vertexId, Vector3 point)
        {
            List<int> connected = WallsAtVertex(vertexId);
            int found = connected.FindIndex(index => HasOpenings(document.walls[index]));
            if (found < 0)
            {
                return false;
            }

            int containerIndex = connected[found];
            LhWorkWallDto baseline = dragBaseline![containerIndex];
            bool isDraggingStart = vertexId == baseline.startVertexId;
            if (TryApplyChainFrom(containerIndex, vertexId, point, out List<int> chain, requireOppositeSplit: true))
            {
                // The other walls at the group follow the chain's new end, so the corner stays joined.
                LhWorkWallDto moved = document.walls[containerIndex];
                Vector3 chainEnd = isDraggingStart ? moved.start.ToVector3() : moved.end.ToVector3();
                var followers = connected.FindAll(index => !chain.Contains(index));
                MoveWallsAtVertex(followers, vertexId, chainEnd);
                return true;
            }

            if (!OpeningContainerEndpointDrag.TryGetSpan(baseline.start.ToVector3(), baseline.end.ToVector3(), PlaneY, MinimumWallLength, out Vector3 oldStart, out Vector3 oldEnd, out _))
            {
                return false;
            }

            float minimumContainerLength = OpeningContainerEndpointDrag.MinimumLengthForOpenings(
                SortedOpenings(baseline),
                Vector3.Distance(oldStart, oldEnd),
                isDraggingStart,
                MinimumWallLength);
            if (!OpeningContainerEndpointDrag.TryResolveDraggedSpan(oldStart, oldEnd, isDraggingStart, point, MinimumWallLength, minimumContainerLength, out Vector3 newStart, out Vector3 newEnd))
            {
                return false;
            }

            ApplyContainerSpan(containerIndex, newStart, newEnd);
            Vector3 appliedPoint = isDraggingStart ? newStart : newEnd;
            MoveWallsAtVertex(connected.FindAll(index => index != containerIndex), vertexId, appliedPoint);
            return true;
        }

        // The other walls at a group whose wall with openings moved its end to appliedPoint: walls with openings
        // take the point from their drag-start span, plain walls follow (rescaling a split chain they lead into).
        private void MoveWallsAtVertex(List<int> walls, int vertexId, Vector3 appliedPoint)
        {
            var plainWalls = new List<int>();
            for (int i = 0; i < walls.Count; i++)
            {
                int index = walls[i];
                LhWorkWallDto other = dragBaseline![index];
                if (HasOpenings(other))
                {
                    Vector3 nextStart = other.startVertexId == vertexId ? appliedPoint : other.start.ToVector3();
                    Vector3 nextEnd = other.endVertexId == vertexId ? appliedPoint : other.end.ToVector3();
                    nextStart.y = PlaneY;
                    nextEnd.y = PlaneY;
                    ApplyContainerSpan(index, nextStart, nextEnd);
                }
                else
                {
                    plainWalls.Add(index);
                }
            }

            if (plainWalls.Count > 0 && !TryApplySplitChainEndpointDrag(vertexId, plainWalls, appliedPoint))
            {
                for (int i = 0; i < plainWalls.Count; i++)
                {
                    MoveVertex(document.walls[plainWalls[i]], vertexId, appliedPoint);
                }
            }
        }

        // HandleManager.TryApplySplitPointChainEndpointDrag: walls whose far end is a split point rescale their whole
        // straight chain; the other walls at the group just move their end.
        private bool TryApplySplitChainEndpointDrag(int vertexId, List<int> connected, Vector3 point)
        {
            var chainWalls = new HashSet<int>();
            bool applied = false;
            for (int i = 0; i < connected.Count; i++)
            {
                if (TryApplyChainFrom(connected[i], vertexId, point, out List<int> chain, requireOppositeSplit: true))
                {
                    applied = true;
                    chainWalls.UnionWith(chain);
                }
            }

            if (!applied)
            {
                return false;
            }

            for (int i = 0; i < connected.Count; i++)
            {
                if (!chainWalls.Contains(connected[i]))
                {
                    MoveVertex(document.walls[connected[i]], vertexId, point);
                }
            }

            return true;
        }

        private bool TryApplyChainFrom(int wallIndex, int vertexId, Vector3 point, out List<int> chain, bool requireOppositeSplit)
        {
            var refs = new List<ChainRef>(document.walls.Count);
            for (int i = 0; i < document.walls.Count; i++)
            {
                refs.Add(new ChainRef(i));
            }

            var chainRefs = new List<ChainRef>();
            var elements = new List<int>();
            var ids = new List<int>();
            var points = new List<Vector3>();
            chain = elements;
            LinearChainElementData start = ElementData(wallIndex);
            if (!start.ContainsVertexId(vertexId))
            {
                return false;
            }

            int opposite = start.GetOppositeVertexId(vertexId);
            if (requireOppositeSplit && (opposite <= 0 || !start.IsSplitPointVertex(opposite)))
            {
                return false;
            }

            if (!LinearSplitChainPlanner.TryBuildChain(
                    vertexId,
                    refs[wallIndex],
                    element => ElementData(element.Index),
                    element => element.Index,
                    (id, ignored) => ConnectedElements(id, ignored != null ? ignored.Index : -1).ConvertAll(index => refs[index]),
                    chainRefs,
                    ids,
                    points))
            {
                return false;
            }

            chainRefs.ForEach(element => elements.Add(element.Index));

            var lengths = new List<float>();
            if (!PolylineXZ.TryRescaleKeepingEnd(points, point, MinimumWallLength, PlaneY, lengths))
            {
                return false;
            }

            // Plain walls first, then walls with openings, as the editor applies them.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < elements.Count; i++)
                {
                    int index = elements[i];
                    bool isContainer = HasOpenings(document.walls[index]);
                    if (isContainer != (pass == 1))
                    {
                        continue;
                    }

                    if (!LinearSplitChainPlanner.TryResolveSpan(ElementData(index), ids[i], ids[i + 1], points[i], points[i + 1], out Vector3 spanStart, out Vector3 spanEnd))
                    {
                        return false;
                    }

                    spanStart.y = PlaneY;
                    spanEnd.y = PlaneY;
                    if (isContainer)
                    {
                        ApplyContainerSpan(index, spanStart, spanEnd, keepsSpan: true);
                    }
                    else
                    {
                        SetEnds(document.walls[index], spanStart, spanEnd);
                    }
                }
            }

            return true;
        }

        private List<int> ConnectedElements(int vertexId, int ignored)
        {
            var results = new List<int>();
            for (int i = 0; i < document.walls.Count; i++)
            {
                if (i != ignored && ElementData(i).ContainsVertexId(vertexId))
                {
                    results.Add(i);
                }
            }

            return results;
        }

        // WallOpeningPlacementManager.ApplyContainerSpanFromExternalDrag against the drag-start wall. keepsSpan takes
        // the span as given: a rescaled split chain places every wall itself, and pulling a moved split end back onto
        // the drag-start line would tear the chain apart at the split point.
        private void ApplyContainerSpan(int wallIndex, Vector3 newStart, Vector3 newEnd, bool keepsSpan = false)
        {
            LhWorkWallDto baseline = dragBaseline != null ? dragBaseline[wallIndex] : document.walls[wallIndex];
            LhWorkWallDto wall = document.walls[wallIndex];
            List<OpeningData> baselineSorted = SortedOpenings(baseline);
            if (!OpeningSpanChange.TryPlanSpan(ToContainer(baseline), baselineSorted, newStart, newEnd, MinimumWallLength, out OpeningSpanPlan plan, !keepsSpan))
            {
                return;
            }

            SetEnds(wall, plan.Start, plan.End);
            List<OpeningData> openings = ToOpeningData(wall);
            OpeningSpanChange.Reposition(ToContainer(wall), openings, baselineSorted, plan.OldLength, plan.NewLength, plan.MovedStart, plan.MovedEnd, plan.Translated, OpeningSpanChange.SideWall(catalog.openingDefaults.MinimumSideWall));
            int next = 0;
            for (int i = 0; i < wall.openings.Count; i++)
            {
                if (wall.openings[i] != null)
                {
                    wall.openings[i].centerDistance = openings[next++].centerDistance;
                }
            }
        }

        private LinearChainElementData ElementData(int wallIndex)
        {
            LhWorkWallDto wall = document.walls[wallIndex];
            return new LinearChainElementData
            {
                startVertexId = wall.startVertexId,
                endVertexId = wall.endVertexId,
                startPoint = wall.start.ToVector3(),
                endPoint = wall.end.ToVector3(),
                isContainer = HasOpenings(wall),
                startSplitPoint = wall.startSplitPoint,
                endSplitPoint = wall.endSplitPoint,
            };
        }

        private List<int> WallsAtVertex(int vertexId)
        {
            var results = new List<int>();
            for (int i = 0; i < document.walls.Count; i++)
            {
                LhWorkWallDto wall = document.walls[i];
                if (wall.startVertexId == vertexId || wall.endVertexId == vertexId)
                {
                    results.Add(i);
                }
            }

            return results;
        }

        private bool TryGetFirstEndpoint(int vertexId, out Vector3 point)
        {
            for (int i = 0; i < document.walls.Count; i++)
            {
                LhWorkWallDto wall = document.walls[i];
                if (wall.startVertexId == vertexId && !wall.suppressStartHandle)
                {
                    point = wall.start.ToVector3();
                    return true;
                }

                if (wall.endVertexId == vertexId && !wall.suppressEndHandle)
                {
                    point = wall.end.ToVector3();
                    return true;
                }
            }

            point = Vector3.zero;
            return false;
        }

        // HandleManager.EnsureWallVertexIds for one wall.
        private void AssignVertexIds(LhWorkWallDto wall)
        {
            WallVertexGraph.ResolveEndpointIds(
                wall.startVertexId,
                wall.endVertexId,
                wall.suppressStartHandle,
                wall.suppressEndHandle,
                () => NearestVertexId(wall.start.ToVector3()),
                () => NearestVertexId(wall.end.ToVector3()),
                () => WallVertexGraph.AllocateId(IsVertexIdUsed, ref nextVertexId),
                out int startId,
                out int endId);
            wall.startVertexId = startId;
            wall.endVertexId = endId;
        }

        private int NearestVertexId(Vector3 point)
        {
            List<EditHandle> handles = CollectHandles();
            EditHandle? nearest = WallVertexGraph.FindClosest<EditHandle>(handles, handle => handle.Point, point, EndpointMergeThreshold * EndpointMergeThreshold, null!);
            return nearest != null ? nearest.VertexId : 0;
        }

        private bool IsVertexIdUsed(int vertexId)
        {
            for (int i = 0; i < document.walls.Count; i++)
            {
                if (document.walls[i].startVertexId == vertexId || document.walls[i].endVertexId == vertexId)
                {
                    return true;
                }
            }

            return false;
        }

        private List<Vector3> CollectVertexPoints(int excludedVertexId)
        {
            var points = new List<Vector3>();
            foreach (EditHandle handle in CollectHandles())
            {
                if (handle.VertexId != excludedVertexId)
                {
                    points.Add(handle.Point);
                }
            }

            return points;
        }

        // Wall lines to snap onto, leaving out the walls attached to the dragged group.
        private List<WallSnapSegment> CollectSnapSegments(int excludedVertexId)
        {
            var segments = new List<WallSnapSegment>();
            for (int i = 0; i < document.walls.Count; i++)
            {
                LhWorkWallDto wall = document.walls[i];
                if (excludedVertexId > 0 && (wall.startVertexId == excludedVertexId || wall.endVertexId == excludedVertexId))
                {
                    continue;
                }

                Vector3 start = wall.start.ToVector3();
                Vector3 end = wall.end.ToVector3();
                if (FlatLength(start, end) >= MinimumWallLength)
                {
                    start.y = PlaneY;
                    end.y = PlaneY;
                    segments.Add(new WallSnapSegment { start = start, end = end });
                }
            }

            return segments;
        }

        private static WallSnapModifiers ToSnapModifiers(EditModifiers modifiers)
        {
            return new WallSnapModifiers
            {
                Grid = modifiers.Grid,
                HandleDragGrid = modifiers.Grid,
                Axis = modifiers.Axis,
                Handle = modifiers.Vertex,
            };
        }

        private static void MoveVertex(LhWorkWallDto wall, int vertexId, Vector3 point)
        {
            Vector3 start = wall.start.ToVector3();
            Vector3 end = wall.end.ToVector3();
            if (wall.startVertexId == vertexId)
            {
                start = point;
            }

            if (wall.endVertexId == vertexId)
            {
                end = point;
            }

            SetEnds(wall, start, end);
        }

        private static void SetEnds(LhWorkWallDto wall, Vector3 start, Vector3 end)
        {
            wall.start = LhWorkVector3Dto.FromVector3(start);
            wall.end = LhWorkVector3Dto.FromVector3(end);
        }

        private static bool HasOpenings(LhWorkWallDto wall)
        {
            return LhWorkStateNormalizer.HasOpenings(wall);
        }

        private static OpeningContainerData ToContainer(LhWorkWallDto wall)
        {
            OpeningContainerData container = default;
            container.Initialize(
                wall.start.ToVector3(),
                wall.end.ToVector3(),
                wall.thickness,
                wall.height,
                wall.centerY,
                wall.startVertexId,
                wall.endVertexId,
                wall.suppressStartHandle,
                wall.suppressEndHandle,
                wall.startSplitPoint,
                wall.endSplitPoint);
            return container;
        }

        // The wall's openings in stored order, as the editor loads them, skipping missing entries.
        private static List<OpeningData> ToOpeningData(LhWorkWallDto wall)
        {
            var openings = new List<OpeningData>();
            if (wall.openings == null)
            {
                return openings;
            }

            for (int i = 0; i < wall.openings.Count; i++)
            {
                LhWorkOpeningDto? opening = wall.openings[i];
                if (opening != null)
                {
                    openings.Add(LhWorkStateOpenings.ToOpeningData(opening));
                }
            }

            return openings;
        }

        private static List<OpeningData> ReadOpenings(LhWorkWallDto wall)
        {
            return ToOpeningData(wall);
        }

        private static List<OpeningData> SortedOpenings(LhWorkWallDto wall)
        {
            List<OpeningData> openings = ToOpeningData(wall);
            openings.Sort((left, right) => left.centerDistance.CompareTo(right.centerDistance));
            return openings;
        }

        // Stores the openings sorted along the wall, as the editor saves them, and returns where the one at
        // trackedIndex ended up (-1 when none is tracked).
        private static int WriteOpenings(LhWorkWallDto wall, List<OpeningData> openings, int trackedIndex)
        {
            var order = new List<int>(openings.Count);
            for (int i = 0; i < openings.Count; i++)
            {
                order.Add(i);
            }

            order.Sort((left, right) => openings[left].centerDistance.CompareTo(openings[right].centerDistance));
            wall.openings = new List<LhWorkOpeningDto>(openings.Count);
            int trackedAt = -1;
            for (int i = 0; i < order.Count; i++)
            {
                if (order[i] == trackedIndex)
                {
                    trackedAt = i;
                }

                wall.openings.Add(LhWorkStateOpenings.ToDto(openings[order[i]]));
            }

            return trackedAt;
        }

        private static float FlatLength(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            delta.y = 0f;
            return delta.magnitude;
        }

        private static List<LhWorkWallDto> CloneWalls(List<LhWorkWallDto> walls)
        {
            var copies = new List<LhWorkWallDto>(walls.Count);
            for (int i = 0; i < walls.Count; i++)
            {
                var copy = new LhWorkWallDto { openings = new List<LhWorkOpeningDto>() };
                CopyWall(walls[i], copy);
                copies.Add(copy);
            }

            return copies;
        }

        private static void CopyWall(LhWorkWallDto source, LhWorkWallDto target)
        {
            target.id = source.id;
            target.name = source.name;
            target.start = source.start;
            target.end = source.end;
            target.thickness = source.thickness;
            target.height = source.height;
            target.centerY = source.centerY;
            target.textureCode = source.textureCode;
            target.startVertexId = source.startVertexId;
            target.endVertexId = source.endVertexId;
            target.suppressStartHandle = source.suppressStartHandle;
            target.suppressEndHandle = source.suppressEndHandle;
            target.startSplitPoint = source.startSplitPoint;
            target.endSplitPoint = source.endSplitPoint;
            target.openings = new List<LhWorkOpeningDto>();
            if (source.openings == null)
            {
                return;
            }

            foreach (LhWorkOpeningDto? opening in source.openings)
            {
                target.openings.Add(opening == null ? null! : new LhWorkOpeningDto
                {
                    type = opening.type,
                    doorTypeKey = opening.doorTypeKey,
                    windowTypeKey = opening.windowTypeKey,
                    prefabKey = opening.prefabKey,
                    doorOpensRight = opening.doorOpensRight,
                    doorVerticalFlip = opening.doorVerticalFlip,
                    facingMode = opening.facingMode,
                    centerDistance = opening.centerDistance,
                    width = opening.width,
                    height = opening.height,
                    depth = opening.depth,
                    bottomY = opening.bottomY,
                });
            }
        }
    }

    // A defect entry offered for an install location, and whether the piece has it.
    public sealed class PlanDefectOption
    {
        public string MaterialCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Selected { get; set; }
    }

    // A piece standing where a pointer put it, and whether it may stay there.
    internal sealed class FurniturePlacement
    {
        public LhWebFurnitureItem Item { get; set; } = null!;
        public Vector3 Position { get; set; }
        public Vector3 EulerAngles { get; set; }
        public Vector3 Scale { get; set; }
        public Bounds Bounds { get; set; }
        public LhWorkRoomDto? Room { get; set; }
        public bool Valid { get; set; }
    }

    // TryBuildChain keys elements by reference; a wall is known by its index in the document.
    internal sealed class ChainRef
    {
        public ChainRef(int index)
        {
            Index = index;
        }

        public int Index { get; }
    }

    public sealed class EditHandle
    {
        public int VertexId { get; set; }
        public Vector3 Point { get; set; }
        public bool IsSplitPoint { get; set; }
    }
}
