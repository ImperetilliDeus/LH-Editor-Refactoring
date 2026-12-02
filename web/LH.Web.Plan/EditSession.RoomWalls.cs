using System;
using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // The selected room's wall lists, as the editor's room wall authoring panel edits them
    // (RoomWallAuthoringPanelController): the walls the room is made of, chosen by hand, and the walls along the
    // room whose baseboard is switched off. A saved wall with openings is one wall here, so a row holds one id.
    public sealed partial class EditSession
    {
        // One row per wall, sorted by name as the editor's list is.
        public List<PlanRoomWallRow> RoomWallRows()
        {
            var rows = new List<PlanRoomWallRow>();
            if (SelectedRoom < 0)
            {
                return rows;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            List<string> roomIds = EffectiveWallIds(room);
            List<string> candidates = BaseboardCandidateIds(SelectedRoom);
            var otherRooms = new List<IReadOnlyList<string>>();
            for (int i = 0; i < document.rooms.Count; i++)
            {
                if (i != SelectedRoom && document.rooms[i] != null)
                {
                    otherRooms.Add(EffectiveWallIds(document.rooms[i]));
                }
            }

            for (int i = 0; i < document.walls.Count; i++)
            {
                LhWorkWallDto wall = document.walls[i];
                List<string> rowIds = RowIds(i);
                Vector3 start = wall.start.ToVector3();
                Vector3 end = wall.end.ToVector3();
                rows.Add(new PlanRoomWallRow
                {
                    WallIndex = i,
                    Name = WallNames.RootName(i, document.walls.Count),
                    Length = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z)),
                    OpeningCount = wall.openings?.Count ?? 0,
                    OtherRoomCount = RoomWallListRules.CountRoomsHolding(otherRooms, rowIds),
                    InRoom = RoomWallListRules.IsMember(roomIds, rowIds),
                    BaseboardCandidate = RoomWallListRules.IsMember(candidates, rowIds),
                    HasBaseboard = RoomWallListRules.HasBaseboard(room.baseboardExcludedWallIds ?? new List<string>(), rowIds),
                });
            }

            rows.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
            return rows;
        }

        // Ticking or unticking a wall saves the whole list as the room's hand-picked walls, starting from what the
        // room uses now (HandleWallToggleChanged).
        public bool SetRoomWall(int wallIndex, bool inRoom)
        {
            if (SelectedRoom < 0 || wallIndex < 0 || wallIndex >= document.walls.Count)
            {
                return false;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            var ids = new List<string>();
            RoomWallListRules.ToggleMember(ids, EffectiveWallIds(room), true);
            RoomWallListRules.ToggleMember(ids, RowIds(wallIndex), inRoom);
            UseManualWalls(room, ids);
            return true;
        }

        // Web only: picks every wall the room's outline runs along, the same walls its baseboard can follow. The
        // number of walls found, or -1 without a selected room; nothing changes when none is found.
        public int FindRoomPerimeterWalls()
        {
            if (SelectedRoom < 0)
            {
                return -1;
            }

            List<string> candidates = BaseboardCandidateIds(SelectedRoom);
            if (candidates.Count > 0)
            {
                UseManualWalls(document.rooms[SelectedRoom], candidates);
            }

            return candidates.Count;
        }

        // Back to the room's automatic walls (the editor's Reset).
        public bool UseAutomaticRoomWalls()
        {
            if (SelectedRoom < 0)
            {
                return false;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            room.manualWallSelectionEnabled = false;
            room.manualWallIds = new List<string>();
            return true;
        }

        // Only walls the room's baseboard can follow can be switched (HandleBaseboardToggleChanged).
        public bool SetRoomWallBaseboard(int wallIndex, bool hasBaseboard)
        {
            if (SelectedRoom < 0 || wallIndex < 0 || wallIndex >= document.walls.Count)
            {
                return false;
            }

            List<string> rowIds = RowIds(wallIndex);
            if (!RoomWallListRules.IsMember(BaseboardCandidateIds(SelectedRoom), rowIds))
            {
                return false;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            room.baseboardExcludedWallIds = RoomWallListRules.ToggledExclusions(room.baseboardExcludedWallIds, rowIds, hasBaseboard);
            return true;
        }

        // Whether the room gets baseboards at all, by its mode and type (BaseboardSettings.IsRoomEligible).
        public bool IsRoomBaseboardEligible(int roomIndex)
        {
            if (roomIndex < 0 || roomIndex >= document.rooms.Count || document.rooms[roomIndex] == null)
            {
                return false;
            }

            LhWorkRoomDto room = document.rooms[roomIndex];
            return BaseboardRules.IsRoomEligible(ToBaseboardMode(room.baseboardMode), room.roomTypeKey, catalog.baseboardDefaults?.excludedRoomTypeKeywords);
        }

        // The keyword of the room type that keeps baseboards off, or empty.
        public string RoomBaseboardExcludingKeyword(int roomIndex)
        {
            if (roomIndex < 0 || roomIndex >= document.rooms.Count || document.rooms[roomIndex] == null)
            {
                return string.Empty;
            }

            return BaseboardRules.FindExcludingKeyword(document.rooms[roomIndex].roomTypeKey, catalog.baseboardDefaults?.excludedRoomTypeKeywords) ?? string.Empty;
        }

        private void AddRoomWallLists(FloorPlan plan)
        {
            for (int i = 0; i < plan.Rooms.Count && i < document.rooms.Count; i++)
            {
                plan.Rooms[i].ManualWallSelection = document.rooms[i]?.manualWallSelectionEnabled ?? false;
            }

            if (SelectedRoom < 0)
            {
                return;
            }

            LhWorkRoomDto room = document.rooms[SelectedRoom];
            List<string> roomIds = EffectiveWallIds(room);
            List<string> candidates = BaseboardCandidateIds(SelectedRoom);
            List<string> excluded = room.baseboardExcludedWallIds ?? new List<string>();
            for (int i = 0; i < document.walls.Count; i++)
            {
                List<string> rowIds = RowIds(i);
                if (RoomWallListRules.IsMember(roomIds, rowIds))
                {
                    plan.RoomWallIndices.Add(i);
                }

                if (RoomWallListRules.IsMember(candidates, rowIds))
                {
                    plan.RoomBaseboardCandidateIndices.Add(i);
                    if (RoomWallListRules.HasBaseboard(excluded, rowIds))
                    {
                        plan.RoomBaseboardWallIndices.Add(i);
                    }
                }
            }

            plan.RoomBaseboardEligible = IsRoomBaseboardEligible(SelectedRoom);
        }

        // The ids of the walls whose face toward the room can carry a baseboard (BaseboardManager.CollectCandidateWallIds).
        private List<string> BaseboardCandidateIds(int roomIndex)
        {
            var polygon = new List<Vector3>();
            PolygonUtility.CopySanitizedVertices(RoomOutline(roomIndex), polygon);
            var candidates = new List<string>();
            BaseboardLayoutXZ.CollectCandidateWallIds(polygon, BaseboardWallInputs(), Baseboard.thickness, candidates);
            return candidates;
        }

        // The walls as BaseboardInputCollector sees them: doors and low windows leave the baseboard bare.
        private List<BaseboardWallInput> BaseboardWallInputs()
        {
            var inputs = new List<BaseboardWallInput>(document.walls.Count);
            foreach (LhWorkWallDto wall in document.walls)
            {
                float bottomY = wall.centerY - wall.height * 0.5f;
                var cutSpans = new List<Vector2>();
                if (wall.openings != null)
                {
                    foreach (LhWorkOpeningDto opening in wall.openings)
                    {
                        bool isDoor = OpeningPlacementType.Door == LhWorkStateOpenings.ResolveType(opening.type);
                        if (BaseboardRules.ShouldCutOpening(isDoor, opening.bottomY, bottomY, Baseboard.height))
                        {
                            cutSpans.Add(BaseboardRules.CutSpan(opening.centerDistance, opening.width, Baseboard.doorCutMargin));
                        }
                    }
                }

                inputs.Add(new BaseboardWallInput(wall.id, wall.start.ToVector3(), wall.end.ToVector3(), wall.thickness, bottomY, cutSpans));
            }

            return inputs;
        }

        private LhWebBaseboardDefaults Baseboard => catalog.baseboardDefaults ?? new LhWebBaseboardDefaults();

        private List<string> RowIds(int wallIndex)
        {
            string id = document.walls[wallIndex].id;
            return string.IsNullOrWhiteSpace(id) ? new List<string>() : new List<string> { id };
        }

        // RoomData.EffectiveWallIds.
        private static List<string> EffectiveWallIds(LhWorkRoomDto room)
        {
            List<string>? ids = room.manualWallSelectionEnabled ? room.manualWallIds : room.wallIds;
            return ids ?? new List<string>();
        }

        // RoomData.SetManualWallIds: blank ids are dropped and the hand-picked list is switched on.
        private static void UseManualWalls(LhWorkRoomDto room, List<string> ids)
        {
            ids.RemoveAll(string.IsNullOrWhiteSpace);
            room.manualWallIds = ids;
            room.manualWallSelectionEnabled = true;
        }

        private static BaseboardMode ToBaseboardMode(int value)
        {
            return Enum.IsDefined(typeof(BaseboardMode), value) ? (BaseboardMode)value : BaseboardMode.Auto;
        }
    }

    // A wall in the selected room's wall list.
    public sealed class PlanRoomWallRow
    {
        public int WallIndex { get; set; }
        public string Name { get; set; } = string.Empty;
        public float Length { get; set; }
        public int OpeningCount { get; set; }
        // How many other rooms use this wall.
        public int OtherRoomCount { get; set; }
        public bool InRoom { get; set; }
        // Whether the room's baseboard can follow this wall, and whether it does (not excluded).
        public bool BaseboardCandidate { get; set; }
        public bool HasBaseboard { get; set; }
    }
}
