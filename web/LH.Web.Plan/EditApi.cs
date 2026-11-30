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
        public string Text { get; set; } = string.Empty;
        public List<PlanOpeningType>? OpeningTypes { get; set; }
        public List<string>? RoomTypes { get; set; }
        public int Index { get; set; } = -1;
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

        public static EditSession Session => session ??= new EditSession(SceneExporter.Catalog);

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

        public static string SnapDrawPoint(double x, double y, bool hasAnchor, double anchorX, double anchorY, int modifiers)
        {
            return Run(() =>
            {
                Vector3? anchor = hasAnchor ? ToWorld(anchorX, anchorY) : (Vector3?)null;
                Vector3 point = Session.SnapDrawPoint(ToWorld(x, y), anchor, ToModifiers(modifiers));
                return new EditResult { Ok = true, Point = FloorPlanBuilder.ToPoint(point) };
            });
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
            return Run(() => Session.DeleteSelected() ? WithPlan() : Fail("선택한 벽이 없습니다."));
        }

        public static string BeginDrag(int vertexId)
        {
            return Run(() => Session.BeginDrag(vertexId) ? WithPlan() : Fail("이 점은 옮길 수 없습니다."));
        }

        public static string Drag(double x, double y, int modifiers)
        {
            return Run(() =>
            {
                Vector3 point = Session.Drag(ToWorld(x, y), ToModifiers(modifiers));
                EditResult result = WithPlan();
                result.Point = FloorPlanBuilder.ToPoint(point);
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

        public static string SnapRoomPoint(double x, double y, bool hasAnchor, double anchorX, double anchorY, string draftJson, int modifiers)
        {
            return Run(() =>
            {
                Vector3? anchor = hasAnchor ? ToWorld(anchorX, anchorY) : (Vector3?)null;
                Vector3 point = Session.SnapRoomPoint(ToWorld(x, y), anchor, ParsePoints(draftJson), ToModifiers(modifiers));
                return new EditResult { Ok = true, Point = FloorPlanBuilder.ToPoint(point) };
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

        public static string DragRoomVertex(double x, double y, int modifiers)
        {
            return Run(() =>
            {
                Vector3 point = Session.DragRoomVertex(ToWorld(x, y), ToModifiers(modifiers));
                EditResult result = WithPlan();
                result.Point = FloorPlanBuilder.ToPoint(point);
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

        public static string DeleteSelectedRoom()
        {
            return Run(() => Session.DeleteSelectedRoom() ? WithPlan() : Fail("선택한 방이 없습니다."));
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
            return Run(() => Session.DeleteSelectedOpening() ? WithPlan() : Fail("선택한 문·창이 없습니다."));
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
