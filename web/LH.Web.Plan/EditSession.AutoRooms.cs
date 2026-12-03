using System.Collections.Generic;
using UnityEngine;

namespace LH.Web.Plan
{
    // Rooms for the areas the walls close off (RoomAutoDetect), added like hand-drawn rooms: the editor's scene keeps
    // automatic rooms off, so every saved room is a manual one. Door openings up to AutoRoomClosureWidth are closed
    // for the outlines only. Rooms already there stay, and areas overlapping them are left alone.
    public sealed partial class EditSession
    {
        // 0.5 square metres; smaller closed areas are wall gaps or shafts rather than rooms.
        public const float AutoRoomMinimumArea = 50f;
        // 2.4 m: wide enough for doors and the openings between LH rooms.
        public const float AutoRoomClosureWidth = 24f;

        public AutoRoomOutcome AutoCreateRooms()
        {
            var outcome = new AutoRoomOutcome();
            var walls = new List<RoomAutoWall>(document.walls.Count);
            foreach (LhWorkWallDto wall in document.walls)
            {
                if (wall != null)
                {
                    walls.Add(new RoomAutoWall
                    {
                        Start = wall.start.ToVector3(),
                        End = wall.end.ToVector3(),
                        StartVertexId = wall.startVertexId,
                        EndVertexId = wall.endVertexId,
                    });
                }
            }

            List<IReadOnlyList<Vector3>> existing = RoomOutlines();
            foreach (List<Vector3> outline in RoomAutoDetect.FindEnclosedOutlines(walls, AutoRoomMinimumArea, AutoRoomClosureWidth))
            {
                if (!RoomEditRules.TryPreparePolygon(outline, catalog.roomDefaults.drawMinimumEdgeLength, existing, out List<Vector3> sanitized, out int equivalent))
                {
                    outcome.InvalidCount++;
                    continue;
                }

                if (equivalent >= 0 || OverlapsAny(sanitized, existing))
                {
                    outcome.KeptCount++;
                    continue;
                }

                AppendRoom(sanitized);
                outcome.CreatedCount++;
            }

            Select(-1);
            SelectRoom(-1);
            return outcome;
        }

        private static bool OverlapsAny(List<Vector3> outline, List<IReadOnlyList<Vector3>> others)
        {
            bool hasInside = RoomAutoDetect.TryGetInteriorPoint(outline, out Vector3 inside);
            foreach (IReadOnlyList<Vector3> other in others)
            {
                if (other == null || other.Count < 3)
                {
                    continue;
                }

                if ((hasInside && PolygonXZ.ContainsPoint(inside, other))
                    || (RoomAutoDetect.TryGetInteriorPoint(other, out Vector3 otherInside) && PolygonXZ.ContainsPoint(otherInside, outline)))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public sealed class AutoRoomOutcome
    {
        public int CreatedCount { get; set; }
        // Areas already covered by a room.
        public int KeptCount { get; set; }
        // Areas whose outline is not a valid room (crossing or too-short edges).
        public int InvalidCount { get; set; }
    }
}
