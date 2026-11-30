using System;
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
