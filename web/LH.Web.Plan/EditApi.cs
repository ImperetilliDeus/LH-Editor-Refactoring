using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // What an editing command hands back to the page: the plan to draw, a snapped point, or saved text.
    public sealed class EditResult
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = string.Empty;
        public FloorPlan? Plan { get; set; }
        public PlanPoint? Point { get; set; }
        // What a drawing point snapped to, for the page to show.
        public PlanSnap? Snap { get; set; }
        // The thickness and height (mm) new walls get.
        public PlanNewWall? NewWall { get; set; }
        public string Text { get; set; } = string.Empty;
        // What a command did, for the page to show (straightening walls).
        public string Message { get; set; } = string.Empty;
        public List<PlanOpeningType>? OpeningTypes { get; set; }
        public List<string>? RoomTypes { get; set; }
        public List<PlanFurnitureItem>? FurnitureItems { get; set; }
        public List<PlanSurfaceTexture>? SurfaceTextures { get; set; }
        // The room finishes for the 3D view: ceilings, baseboards, threshold stones and door sills, wall finishes.
        public List<PlanFinish>? Finishes { get; set; }
        // DWG/DXF import: the drawing's layers with their default ticks, the CAD scale the dialog starts with, and
        // the parser's warnings after an import.
        public List<PlanCadLayer>? CadLayers { get; set; }
        public float CadScale { get; set; }
        public List<string>? Warnings { get; set; }
        // The drawing overlay: a solved calibration, or the panel's starting values.
        public PlanOverlaySolution? Overlay { get; set; }
        public PlanOverlayDefaults? OverlayDefaults { get; set; }
        // Wall recognition from the drawing picture: the preview walls, and the settings the dialog starts with.
        public List<PlanRasterWall>? RasterWalls { get; set; }
        public List<PlanRasterOpening>? RasterOpenings { get; set; }
        public PlanRasterSettings? RasterDefaults { get; set; }
        public List<PlanDefectOption>? DefectOptions { get; set; }
        public List<PlanRoomWallRow>? RoomWallRows { get; set; }
        // Why the selected room gets no baseboard: the room type keyword that keeps it off, or empty.
        public string BaseboardExcludingKeyword { get; set; } = string.Empty;
        public bool Valid { get; set; }
        public int Index { get; set; } = -1;
    }

    public sealed class PlanNewWall
    {
        public float ThicknessMm { get; set; }
        public float HeightMm { get; set; }
    }

    // What a drawing point snapped to: a WallDrawSnapKind name ("None", "Vertex", "Wall", "Align", "Axis", "Grid")
    // and the guide lines to draw from what it lined up with.
    public sealed class PlanSnap
    {
        public string Kind { get; set; } = string.Empty;
        public List<PlanSnapGuide> Guides { get; set; } = new List<PlanSnapGuide>();
    }

    public sealed class PlanSnapGuide
    {
        public PlanPoint From { get; set; } = new PlanPoint();
        public PlanPoint To { get; set; } = new PlanPoint();
    }

    // A catalog piece the furniture menu offers.
    public sealed class PlanFurnitureItem
    {
        public string Code { get; set; } = string.Empty;
        // The menu label: the display name, else the prefab name.
        public string DisplayName { get; set; } = string.Empty;
        // The location the menu starts at for it.
        public string Location { get; set; } = string.Empty;
        // The picture path below the page's public folder, or empty.
        public string Thumbnail { get; set; } = string.Empty;
    }

    // Where a calibrated drawing lies on the plan: world units per image pixel, the turn in degrees (counter-clockwise
    // seen from above, as DrawingOverlayCalibrationService computes it) and the world X and Z of the image centre.
    public sealed class PlanOverlaySolution
    {
        public float UnitPerPixel { get; set; }
        public float TotalRotationDeg { get; set; }
        public float CenterX { get; set; }
        public float CenterZ { get; set; }
    }

    // What the overlay calibration panel starts with (LhWebOverlayDefaults).
    public sealed class PlanOverlayDefaults
    {
        public float Opacity { get; set; }
        public float RealDistanceMeters { get; set; }
        public float FineRotationLimitDegrees { get; set; }
        public int PdfLongestSidePixels { get; set; }
    }

    // A wall, floor or ceiling material the material pickers offer, from the catalog.
    public sealed class PlanSurfaceTexture
    {
        // "Wall", "Floor" or "Ceiling".
        public string Category { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        // The picture path below the page's public folder, or empty.
        public string Image { get; set; } = string.Empty;
        // The 3D view's picture and how often it repeats over 100 world units (see LhWebSurfaceTexture).
        public string Texture { get; set; } = string.Empty;
        public float TilingX { get; set; } = 1f;
        public float TilingY { get; set; } = 1f;
        // The editor's default for its category: surfaces with no code show it.
        public bool IsDefault { get; set; }
    }

    // A door or window model the page offers, from the catalog.
    public sealed class PlanOpeningType
    {
        // "Door" or "Window".
        public string Type { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
    }

    // The editing commands the page calls, on the one session the page edits. Plan X is world X and plan Y is
    // world Z. Modifier bits: 1 grid (Alt), 2 axis lock (Shift), 4 vertex snap (Ctrl). Nothing here throws: a
    // failure comes back as { ok: false, error }.
    public static class EditApi
    {
        public const int GridBit = 1;
        public const int AxisBit = 2;
        public const int VertexBit = 4;

        private static EditSession? session;

        public static EditSession Session => session ??= new EditSession(SceneExporter.Catalog, SceneExporter.DefectCodes);

        public static string New()
        {
            return Run(() =>
            {
                Session.New();
                return WithPlan();
            });
        }

        public static string Open(string lhsceneText)
        {
            return Run(() =>
            {
                string error = Session.Open(lhsceneText);
                return error.Length > 0 ? Fail(error) : WithPlan();
            });
        }

        public static string Plan()
        {
            return Run(WithPlan);
        }

        // snapRadius is the snap reach in plan units (the page turns screen pixels into it).
        public static string SnapDrawPoint(double x, double y, bool hasAnchor, double anchorX, double anchorY, int modifiers, double snapRadius)
        {
            return Run(() =>
            {
                Vector3? anchor = hasAnchor ? ToWorld(anchorX, anchorY) : (Vector3?)null;
                WallDrawSnapResult snapped = Session.SnapDrawPoint(ToWorld(x, y), anchor, ToModifiers(modifiers), (float)snapRadius);
                return new EditResult { Ok = true, Point = FloorPlanBuilder.ToPoint(snapped.Point), Snap = ToPlanSnap(snapped) };
            });
        }

        private static PlanSnap ToPlanSnap(WallDrawSnapResult snapped)
        {
            var snap = new PlanSnap { Kind = snapped.Kind.ToString() };
            foreach (WallSnapGuide guide in snapped.Guides)
            {
                snap.Guides.Add(new PlanSnapGuide { From = FloorPlanBuilder.ToPoint(guide.From), To = FloorPlanBuilder.ToPoint(guide.To) });
            }

            return snap;
        }

        public static string NewWallSize()
        {
            return Run(() => new EditResult { Ok = true, NewWall = CurrentNewWall() });
        }

        // Millimetres; refused below 10 mm.
        public static string SetNewWallSize(double thicknessMm, double heightMm)
        {
            return Run(() => Session.SetNewWallSize((float)(thicknessMm / 100.0), (float)(heightMm / 100.0))
                ? new EditResult { Ok = true, NewWall = CurrentNewWall() }
                : Fail("새 벽의 두께와 높이는 10mm 이상이어야 합니다."));
        }

        private static PlanNewWall CurrentNewWall()
        {
            return new PlanNewWall { ThicknessMm = (float)Math.Round(Session.NewWallThickness * 100f, 3), HeightMm = (float)Math.Round(Session.NewWallHeight * 100f, 3) };
        }

        public static string AddWall(double startX, double startY, double endX, double endY)
        {
            return Run(() => Session.AddWall(ToWorld(startX, startY), ToWorld(endX, endY)) ? WithPlan() : Fail("벽이 너무 짧습니다."));
        }

        public static string Select(int wallIndex)
        {
            return Run(() =>
            {
                Session.Select(wallIndex);
                return WithPlan();
            });
        }

        public static string SplitWall(int wallIndex, double x, double y)
        {
            return Run(() =>
            {
                string error = Session.SplitWall(wallIndex, ToWorld(x, y));
                return error.Length > 0 ? Fail(error) : WithPlan();
            });
        }

        public static string DeleteSelected()
        {
            return Delete(Session.DeleteSelected, "선택한 벽이 없습니다.");
        }

        public static string BeginDrag(int vertexId)
        {
            return Run(() => Session.BeginDrag(vertexId) ? WithPlan() : Fail("이 점은 옮길 수 없습니다."));
        }

        // snapRadius is the snap reach in plan units (the page turns screen pixels into it); 0 snaps as the editor.
        public static string Drag(double x, double y, int modifiers, double snapRadius)
        {
            return Run(() =>
            {
                Vector3 point = Session.Drag(ToWorld(x, y), ToModifiers(modifiers), (float)snapRadius);
                EditResult result = WithPlan();
                result.Point = FloorPlanBuilder.ToPoint(point);
                result.Snap = ToPlanSnap(Session.LastDragSnap);
                return result;
            });
        }

        public static string EndDrag()
        {
            return Run(() =>
            {
                Session.EndDrag();
                return WithPlan();
            });
        }

        public static string SetLength(double millimetres, bool keepsStartFixed)
        {
            return Run(() => Session.SetLength((float)millimetres, keepsStartFixed)
                ? WithPlan()
                : Fail("길이를 바꿀 수 없습니다. 문·창이 벽 밖으로 나가는지 확인하세요."));
        }

        public static string SetHeight(double height)
        {
            return Run(() => Session.SetHeight((float)height) ? WithPlan() : Fail("높이를 바꿀 수 없습니다."));
        }

        public static string SetThickness(double thickness)
        {
            return Run(() => Session.SetThickness((float)thickness) ? WithPlan() : Fail("두께를 바꿀 수 없습니다."));
        }

        // The selected wall takes the material's code; walls drawn afterwards start with it.
        public static string SetWallTexture(string code)
        {
            return Run(() => Session.SetWallTexture(code) ? WithPlan() : Fail("벽 텍스처를 바꿀 수 없습니다."));
        }

        // Every wall, floor and ceiling material, in the editor's material panel order.
        public static string SurfaceTextures()
        {
            return Run(() =>
            {
                var textures = new List<PlanSurfaceTexture>();
                foreach (LhWebSurfaceTexture texture in Session.SurfaceTextures)
                {
                    if (texture != null && !string.IsNullOrEmpty(texture.code))
                    {
                        textures.Add(new PlanSurfaceTexture
                        {
                            Category = texture.category,
                            Code = texture.code,
                            Image = texture.image ?? string.Empty,
                            Texture = texture.texture ?? string.Empty,
                            TilingX = texture.tilingX,
                            TilingY = texture.tilingY,
                            IsDefault = string.Equals(texture.code, Session.DefaultTextureCode(texture.category), StringComparison.Ordinal),
                        });
                    }
                }

                return new EditResult { Ok = true, SurfaceTextures = textures };
            });
        }

        // Every door and window model in the catalog, in catalog order, as the editor's dropdowns list them.
        public static string OpeningTypes()
        {
            return Run(() =>
            {
                var types = new List<PlanOpeningType>();
                foreach (LhWebOpeningType entry in SceneExporter.Catalog.openingTypes)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.typeKey))
                    {
                        types.Add(new PlanOpeningType { Type = entry.Type.ToString(), Key = entry.typeKey, DisplayName = entry.displayName ?? string.Empty });
                    }
                }

                return new EditResult { Ok = true, OpeningTypes = types };
            });
        }

        public static string FurnitureItems()
        {
            return Run(() =>
            {
                var items = new List<PlanFurnitureItem>();
                foreach (LhWebFurnitureItem item in Session.FurnitureItems)
                {
                    if (item != null && !string.IsNullOrWhiteSpace(item.code))
                    {
                        items.Add(new PlanFurnitureItem
                        {
                            Code = item.code,
                            DisplayName = string.IsNullOrWhiteSpace(item.displayName) ? item.prefabName : item.displayName,
                            Location = Session.PendingLocation(item.code),
                            Thumbnail = item.thumbnail ?? string.Empty,
                        });
                    }
                }

                return new EditResult { Ok = true, FurnitureItems = items };
            });
        }

        // The defect entries for a catalog piece before placing (itemCode) or the selected piece (empty itemCode).
        public static string FurnitureDefects(string itemCode)
        {
            return Run(() => new EditResult { Ok = true, DefectOptions = Session.FurnitureDefectOptions(itemCode) });
        }

        public static string SetFurnitureDefect(string itemCode, string materialCode, bool selected)
        {
            return Run(() =>
            {
                if (!Session.SetFurnitureDefect(itemCode, materialCode, selected))
                {
                    return Fail("하자를 바꿀 수 없습니다.");
                }

                EditResult result = WithPlan();
                result.DefectOptions = Session.FurnitureDefectOptions(itemCode);
                return result;
            });
        }

        public static string SetPendingFurnitureLocation(string itemCode, string location)
        {
            return Run(() =>
            {
                if (!Session.SetPendingFurnitureLocation(itemCode, location))
                {
                    return Fail("카탈로그에 없는 가구입니다.");
                }

                return new EditResult { Ok = true, DefectOptions = Session.FurnitureDefectOptions(itemCode) };
            });
        }

        public static string BeginFurniturePlacement(string itemCode, string location)
        {
            return Run(() => Session.BeginFurniturePlacement(itemCode, location) ? WithPlan() : Fail("카탈로그에 없는 가구입니다."));
        }

        public static string PreviewFurniture(double x, double y)
        {
            return Run(() =>
            {
                bool valid = Session.PreviewFurniture(ToWorld(x, y));
                EditResult result = WithPlan();
                result.Valid = valid;
                return result;
            });
        }

        public static string CommitFurniture()
        {
            return Run(() => Session.CommitFurniture() ? WithPlan() : Fail("여기에는 놓을 수 없습니다. 방 안의 빈 곳에 놓으세요."));
        }

        public static string CancelFurniturePlacement()
        {
            return Run(() =>
            {
                Session.CancelFurniturePlacement();
                return WithPlan();
            });
        }

        public static string FurnitureAt(double x, double y)
        {
            return Run(() => new EditResult { Ok = true, Index = Session.FurnitureAt(ToWorld(x, y)) });
        }

        public static string SelectFurniture(int index)
        {
            return Run(() =>
            {
                Session.SelectFurniture(index);
                return WithPlan();
            });
        }

        public static string BeginFurnitureMove(int index, double x, double y)
        {
            return Run(() => Session.BeginFurnitureMove(index, ToWorld(x, y)) ? WithPlan() : Fail("이 가구는 옮길 수 없습니다."));
        }

        public static string MoveFurniture(double x, double y)
        {
            return Run(() =>
            {
                bool valid = Session.MoveFurniture(ToWorld(x, y));
                EditResult result = WithPlan();
                result.Valid = valid;
                return result;
            });
        }

        public static string EndFurnitureMove()
        {
            return Run(() =>
            {
                Session.EndFurnitureMove();
                return WithPlan();
            });
        }

        public static string RotateFurniture(int direction)
        {
            return Run(() => Session.RotateFurniture(direction) ? WithPlan() : Fail("돌릴 가구가 없습니다."));
        }

        public static string SetFurnitureLocation(string location)
        {
            return Run(() => Session.SetFurnitureLocation(location) ? WithPlan() : Fail("선택한 가구가 없습니다."));
        }

        public static string DeleteSelectedFurniture()
        {
            return Delete(Session.DeleteSelectedFurniture, "선택한 가구가 없습니다.");
        }

        // Room type names in catalog order, as the room panel's dropdown lists them.
        public static string RoomTypes()
        {
            return Run(() =>
            {
                var names = new List<string>();
                foreach (LhWebRoomType type in SceneExporter.Catalog.roomTypes)
                {
                    string name = (type?.name ?? string.Empty).Trim();
                    if (name.Length > 0 && !names.Contains(name))
                    {
                        names.Add(name);
                    }
                }

                return new EditResult { Ok = true, RoomTypes = names };
            });
        }

        // The room under the point in Index (-1 for none); nothing changes.
        public static string RoomAt(double x, double y)
        {
            return Run(() => new EditResult { Ok = true, Index = Session.RoomAt(ToWorld(x, y)) });
        }

        // snapRadius is the snap reach in plan units (the page turns screen pixels into it).
        public static string SnapRoomPoint(double x, double y, bool hasAnchor, double anchorX, double anchorY, string draftJson, int modifiers, double snapRadius)
        {
            return Run(() =>
            {
                Vector3? anchor = hasAnchor ? ToWorld(anchorX, anchorY) : (Vector3?)null;
                WallDrawSnapResult snapped = Session.SnapRoomDrawPoint(ToWorld(x, y), anchor, ParsePoints(draftJson), ToModifiers(modifiers), (float)snapRadius);
                return new EditResult { Ok = true, Point = FloorPlanBuilder.ToPoint(snapped.Point), Snap = ToPlanSnap(snapped) };
            });
        }

        // pointsJson is [x0, y0, x1, y1, ...] in plan coordinates.
        public static string AddRoom(string pointsJson)
        {
            return Run(() =>
            {
                string error = Session.AddRoom(ParsePoints(pointsJson));
                return error.Length > 0 ? Fail(error) : WithPlan();
            });
        }

        public static string SelectRoom(int roomIndex)
        {
            return Run(() =>
            {
                Session.SelectRoom(roomIndex);
                return WithPlan();
            });
        }

        public static string BeginRoomDrag(int roomIndex, double x, double y, int modifiers)
        {
            return Run(() => Session.BeginRoomDrag(roomIndex, ToWorld(x, y), ToModifiers(modifiers)) ? WithPlan() : Fail("이 방은 옮길 수 없습니다."));
        }

        public static string DragRoom(double x, double y, int modifiers)
        {
            return Run(() =>
            {
                Session.DragRoom(ToWorld(x, y), ToModifiers(modifiers));
                return WithPlan();
            });
        }

        public static string BeginRoomVertexDrag(int vertexIndex)
        {
            return Run(() => Session.BeginRoomVertexDrag(vertexIndex) ? WithPlan() : Fail("이 꼭짓점은 옮길 수 없습니다."));
        }

        public static string DragRoomVertex(double x, double y, int modifiers, double snapRadius)
        {
            return Run(() =>
            {
                Vector3 point = Session.DragRoomVertex(ToWorld(x, y), ToModifiers(modifiers), (float)snapRadius);
                EditResult result = WithPlan();
                result.Point = FloorPlanBuilder.ToPoint(point);
                result.Snap = ToPlanSnap(Session.LastRoomVertexSnap);
                return result;
            });
        }

        public static string EndRoomDrag()
        {
            return Run(() =>
            {
                Session.EndRoomDrag();
                return WithPlan();
            });
        }

        // A null-like empty argument keeps that value: pass the current value to keep it. Texture codes left blank
        // fall back to the defaults.
        public static string SetRoomMetadata(string name, string roomCode, string nativeCode, string floorTextureCode, string ceilingTextureCode)
        {
            return Run(() => Session.SetRoomMetadata(name, roomCode, nativeCode, floorTextureCode, ceilingTextureCode) ? WithPlan() : Fail("선택한 방이 없습니다."));
        }

        public static string SetRoomType(string typeKey)
        {
            return Run(() => Session.SetRoomType(typeKey) ? WithPlan() : Fail("선택한 방이 없습니다."));
        }

        public static string SetRoomBaseboardMode(int mode)
        {
            return Run(() => Session.SetRoomBaseboardMode(mode) ? WithPlan() : Fail("걸레받이 설정을 바꿀 수 없습니다."));
        }

        // The selected room's wall list rows.
        public static string RoomWallRows()
        {
            return Run(() => Session.SelectedRoom < 0 ? Fail("선택한 방이 없습니다.") : WithRoomWallRows());
        }

        public static string SetRoomWall(int wallIndex, bool inRoom)
        {
            return Run(() => Session.SetRoomWall(wallIndex, inRoom) ? WithRoomWallRows() : Fail("방 벽을 바꿀 수 없습니다."));
        }

        public static string FindRoomPerimeterWalls()
        {
            return Run(() =>
            {
                int found = Session.FindRoomPerimeterWalls();
                if (found < 0)
                {
                    return Fail("선택한 방이 없습니다.");
                }

                return found == 0 ? Fail("방 둘레를 따라가는 벽이 없습니다.") : WithRoomWallRows();
            });
        }

        public static string UseAutomaticRoomWalls()
        {
            return Run(() => Session.UseAutomaticRoomWalls() ? WithRoomWallRows() : Fail("선택한 방이 없습니다."));
        }

        public static string SetRoomWallBaseboard(int wallIndex, bool hasBaseboard)
        {
            return Run(() => Session.SetRoomWallBaseboard(wallIndex, hasBaseboard) ? WithRoomWallRows() : Fail("이 벽에는 방의 걸레받이가 지나가지 않습니다."));
        }

        public static string DeleteSelectedRoom()
        {
            return Delete(Session.DeleteSelectedRoom, "선택한 방이 없습니다.");
        }

        private static List<Vector3> ParsePoints(string pointsJson)
        {
            var points = new List<Vector3>();
            if (string.IsNullOrWhiteSpace(pointsJson))
            {
                return points;
            }

            string[] parts = pointsJson.Trim().TrimStart('[').TrimEnd(']').Split(',', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                points.Add(ToWorld(
                    double.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture),
                    double.Parse(parts[i + 1], System.Globalization.CultureInfo.InvariantCulture)));
            }

            return points;
        }

        public static string SelectOpening(int wallIndex, int openingIndex)
        {
            return Run(() =>
            {
                Session.SelectOpening(wallIndex, openingIndex);
                return WithPlan();
            });
        }

        // type is "Door" or "Window".
        public static string AddOpening(string type, string typeKey)
        {
            return Run(() =>
            {
                string error = Session.AddOpening(LhWorkStateOpenings.ResolveType(type), typeKey);
                return error.Length > 0 ? Fail(error) : WithPlan();
            });
        }

        public static string DeleteSelectedOpening()
        {
            return Delete(Session.DeleteSelectedOpening, "선택한 문·창이 없습니다.");
        }

        public static string SetOpeningWidth(double millimetres)
        {
            return Run(() => Session.SetOpeningWidth((float)millimetres) ? WithPlan() : Fail("폭을 바꿀 수 없습니다. 이웃 문·창이나 벽 끝에 닿았습니다."));
        }

        public static string SetOpeningHeight(double millimetres)
        {
            return Run(() => Session.SetOpeningHeight((float)millimetres) ? WithPlan() : Fail("높이를 바꿀 수 없습니다. 벽 위쪽에 닿았습니다."));
        }

        public static string SetOpeningDepth(double millimetres)
        {
            return Run(() => Session.SetOpeningDepth((float)millimetres) ? WithPlan() : Fail("깊이를 바꿀 수 없습니다."));
        }

        public static string SetOpeningBottomOffset(double millimetres)
        {
            return Run(() => Session.SetOpeningBottomOffset((float)millimetres) ? WithPlan() : Fail("하단 높이를 바꿀 수 없습니다."));
        }

        public static string SetOpeningModel(string typeKey)
        {
            return Run(() => Session.SetOpeningModel(typeKey) ? WithPlan() : Fail("모델을 바꿀 수 없습니다."));
        }

        public static string FlipOpening()
        {
            return Run(() => Session.FlipOpening() ? WithPlan() : Fail("선택한 문·창이 없습니다."));
        }

        public static string BeginOpeningDrag(int wallIndex, int openingIndex)
        {
            return Run(() => Session.BeginOpeningDrag(wallIndex, openingIndex) ? WithPlan() : Fail("이 문·창은 옮길 수 없습니다."));
        }

        public static string DragOpening(double x, double y)
        {
            return Run(() => Session.DragOpening(ToWorld(x, y)) ? WithPlan() : Fail("옮기는 문·창이 없습니다."));
        }

        public static string EndOpeningDrag()
        {
            return Run(() =>
            {
                Session.EndOpeningDrag();
                return WithPlan();
            });
        }

        // The drawing overlay is not part of the document (the editor does not save it either); the page keeps the
        // picture and its calibration and asks the core to solve it. Pixels count from the image's top left.
        public static string SolveOverlay(int pixelWidth, int pixelHeight, double ax, double ay, double bx, double by, double realDistanceMm, double manualRotationDeg)
        {
            return Run(() =>
            {
                DrawingOverlayDocument document = EditSession.OverlayDocument(pixelWidth, pixelHeight, ax, ay, bx, by, realDistanceMm, manualRotationDeg);
                if (pixelWidth <= 0 || pixelHeight <= 0 || !DrawingOverlayCalibrationService.TrySolve(document, out DrawingOverlayTransform solved))
                {
                    return Fail("두 기준점을 서로 떨어지게 찍고, 실제 거리를 0보다 크게 넣으세요.");
                }

                document.solved = solved;
                Vector2 center = DrawingOverlayCalibrationService.PixelToWorldXZ(DrawingOverlayCalibrationService.GetImageCenterPixel(document.source), document);
                return new EditResult
                {
                    Ok = true,
                    Overlay = new PlanOverlaySolution
                    {
                        UnitPerPixel = solved.unitPerPixel,
                        TotalRotationDeg = solved.totalRotationDeg,
                        CenterX = center.x,
                        CenterZ = center.y,
                    },
                };
            });
        }

        public static string OverlayDefaults()
        {
            return Run(() =>
            {
                LhWebOverlayDefaults defaults = SceneExporter.Catalog.overlayDefaults ?? new LhWebOverlayDefaults();
                return new EditResult
                {
                    Ok = true,
                    OverlayDefaults = new PlanOverlayDefaults
                    {
                        Opacity = defaults.opacity,
                        RealDistanceMeters = defaults.realDistanceMeters,
                        FineRotationLimitDegrees = defaults.fineRotationLimitDegrees,
                        PdfLongestSidePixels = defaults.pdfLongestSidePixels,
                    },
                };
            });
        }

        // Recognises walls in the calibrated drawing picture for a preview; requestJson is a PlanRasterRequest and
        // gray the picture's luminance, width x height bytes.
        public static string RecognizeWalls(byte[] gray, int width, int height, string requestJson)
        {
            return Run(() =>
            {
                PlanRasterRequest? request = string.IsNullOrWhiteSpace(requestJson)
                    ? null
                    : System.Text.Json.JsonSerializer.Deserialize(requestJson, FloorPlanJsonContext.Default.PlanRasterRequest);
                RasterRecognizeOutcome outcome = Session.RasterRecognize(gray, width, height, request!);
                if (!outcome.Ok)
                {
                    return Fail(outcome.Error);
                }

                return new EditResult
                {
                    Ok = true,
                    RasterWalls = outcome.Walls,
                    RasterOpenings = outcome.Openings,
                    Warnings = outcome.Warnings,
                    Message = outcome.Walls.Count > 0
                        ? $"벽 {outcome.Walls.Count}개, 문 {outcome.Openings.FindAll(opening => !opening.IsWindow).Count}개, 창 {outcome.Openings.FindAll(opening => opening.IsWindow).Count}개를 찾았습니다."
                        : "벽을 찾지 못했습니다. 설정을 바꿔 보세요.",
                };
            });
        }

        public static string ApplyRecognizedWalls(bool createRooms)
        {
            return Run(() =>
            {
                if (Session.IsInGesture)
                {
                    return Fail("끄는 동안에는 적용할 수 없습니다. 마우스를 놓은 뒤 적용하세요.");
                }

                RasterApplyOutcome outcome = Session.RasterApply(createRooms);
                if (!outcome.Ok)
                {
                    return Fail(outcome.Error);
                }

                EditResult done = WithPlan();
                string made = $"벽 {outcome.WallCount}개, 문 {outcome.DoorCount}개, 창 {outcome.WindowCount}개";
                done.Message = createRooms
                    ? $"도면 그림에서 {made}, 방 {outcome.RoomCount}개를 만들었습니다. 방 이름과 종류는 방을 골라 정하세요."
                    : $"도면 그림에서 {made}를 만들었습니다.";
                return done;
            });
        }

        public static string CloseRecognizedWalls()
        {
            return Run(() =>
            {
                Session.RasterClose();
                return new EditResult { Ok = true };
            });
        }

        // Adds a room for every area the walls close off that no room covers yet.
        public static string AutoCreateRooms()
        {
            return Run(() =>
            {
                if (Session.IsInGesture)
                {
                    return Fail("끄는 동안에는 방을 만들 수 없습니다. 마우스를 놓은 뒤 다시 누르세요.");
                }

                AutoRoomOutcome outcome = Session.AutoCreateRooms();
                EditResult done = WithPlan();
                var parts = new List<string>
                {
                    outcome.CreatedCount > 0
                        ? $"방 {outcome.CreatedCount}개를 만들었습니다. 방 이름과 종류는 방을 골라 정하세요."
                        : "새로 만들 방이 없습니다. 벽으로 닫힌 영역(2.4m 이하 문 자리는 닫힌 것으로 봄)이 없거나 이미 방이 있습니다.",
                };
                if (outcome.KeptCount > 0)
                {
                    parts.Add($"이미 방이 있는 영역 {outcome.KeptCount}개는 건너뛰었습니다.");
                }

                if (outcome.InvalidCount > 0)
                {
                    parts.Add($"모양이 올바르지 않은 영역 {outcome.InvalidCount}개는 건너뛰었습니다.");
                }

                done.Message = string.Join(" ", parts);
                return done;
            });
        }

        // The last applied recognition with the document as it is now as the person's answer, as .lhsample.json
        // text in Text.
        public static string ExportRecognitionSample(string name, string note)
        {
            return Run(() =>
            {
                RecognitionSample? sample = Session.ExportRecognitionSample(name, note, out string error);
                return sample == null
                    ? Fail(error)
                    : new EditResult { Ok = true, Text = sample.ToJson(), Message = "평가 자료를 내보냈습니다. RecognitionSamples 폴더에 모아 LH.Web.Bench로 채점합니다." };
            });
        }

        // What the recognition dialog starts with.
        public static string RasterDefaults()
        {
            return Run(() => new EditResult { Ok = true, RasterDefaults = new PlanRasterSettings() });
        }

        // Reads a DWG or DXF drawing (extension ".dwg" or ".dxf") and lists its layers; the drawing is kept for CadImport.
        public static string CadOpen(byte[] bytes, string extension)
        {
            return Run(() =>
            {
                using var stream = new System.IO.MemoryStream(bytes ?? Array.Empty<byte>(), false);
                List<PlanCadLayer> layers = Session.CadOpen(stream, extension, out string error);
                return error.Length > 0
                    ? Fail(error)
                    : new EditResult { Ok = true, CadLayers = layers, CadScale = Session.CadDefaults.cadUnitToWorldScale };
            });
        }

        // layersJson is a JSON array of the ticked layer names.
        public static string CadImport(double cadUnitToWorldScale, string layersJson)
        {
            return Run(() =>
            {
                var layers = new List<string>();
                using (System.Text.Json.JsonDocument parsed = System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(layersJson) ? "[]" : layersJson))
                {
                    foreach (System.Text.Json.JsonElement layer in parsed.RootElement.EnumerateArray())
                    {
                        layers.Add(layer.GetString() ?? string.Empty);
                    }
                }

                CadImportOutcome outcome = Session.CadImport((float)cadUnitToWorldScale, layers);
                if (!outcome.Ok)
                {
                    EditResult failed = Fail(outcome.Error);
                    failed.Warnings = outcome.Warnings;
                    return failed;
                }

                EditResult done = WithPlan();
                done.Warnings = outcome.Warnings;
                done.Message = outcome.SkippedCount > 0
                    ? $"도면에서 벽 {outcome.WallCount}개를 만들었습니다. 너무 짧은 선 {outcome.SkippedCount}개는 건너뛰었습니다."
                    : $"도면에서 벽 {outcome.WallCount}개를 만들었습니다.";
                return done;
            });
        }

        public static string CadClose()
        {
            return Run(() =>
            {
                Session.CadClose();
                return new EditResult { Ok = true };
            });
        }

        // Turns walls within a degree of an axis onto it; nothing changes when no wall leans or one would vanish.
        public static string StraightenWalls()
        {
            return Run(() =>
            {
                LhWallStraightenResult result = Session.StraightenWalls();
                if (!result.Success)
                {
                    return Fail("벽을 곧게 펴면 길이가 0이 되는 벽이 있어 아무것도 바꾸지 않았습니다.");
                }

                EditResult done = WithPlan();
                done.Message = result.ChangedWallCount == 0
                    ? "1° 안으로 기운 벽이 없어 바꾼 것이 없습니다."
                    : $"벽 {result.ChangedWallCount}개를 곧게 폈습니다. 가장 많이 움직인 끝은 {result.MaxMoveMillimeters:0.#} mm입니다.";
                return done;
            });
        }

        // Ceilings, baseboards, threshold stones and door sills, and wall finishes, as the export makes them now.
        public static string Finishes()
        {
            return Run(() =>
            {
                List<PlanFinish>? finishes = Session.Finishes(out string error);
                return finishes != null ? new EditResult { Ok = true, Finishes = finishes } : Fail("마감 면을 만들 수 없습니다: " + error);
            });
        }

        // The .lhscene text without the byte order mark; the page adds it when it writes the file.
        public static string Save()
        {
            return Run(() =>
            {
                string? text = Session.Save(out string error);
                return text != null ? new EditResult { Ok = true, Text = text } : Fail("저장할 수 없습니다: " + error);
            });
        }

        public static EditModifiers ToModifiers(int bits)
        {
            return new EditModifiers
            {
                Grid = (bits & GridBit) != 0,
                Axis = (bits & AxisBit) != 0,
                Vertex = (bits & VertexBit) != 0,
            };
        }

        private static Vector3 ToWorld(double x, double y)
        {
            return new Vector3((float)x, EditSession.PlaneY, (float)y);
        }

        private static EditResult WithPlan()
        {
            return new EditResult { Ok = true, Plan = Session.BuildPlan() };
        }

        private static EditResult WithRoomWallRows()
        {
            EditResult result = WithPlan();
            result.RoomWallRows = Session.RoomWallRows();
            result.BaseboardExcludingKeyword = Session.RoomBaseboardExcludingKeyword(Session.SelectedRoom);
            return result;
        }

        // A delete waits for the drag in progress to end.
        private static string Delete(Func<bool> delete, string nothingSelected)
        {
            return Run(() => Session.IsInGesture ? Fail("끄는 동안에는 지울 수 없습니다. 마우스를 놓은 뒤 지우세요.") : delete() ? WithPlan() : Fail(nothingSelected));
        }

        private static EditResult Fail(string error)
        {
            return new EditResult { Ok = false, Error = error };
        }

        private static string Run(Func<EditResult> command)
        {
            EditResult result;
            try
            {
                result = command();
            }
            catch (Exception exception)
            {
                result = Fail("편집 중 오류가 났습니다: " + exception.Message);
            }

            return FloorPlanJson.Serialize(result);
        }
    }
}
