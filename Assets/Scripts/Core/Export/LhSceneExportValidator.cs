using System.Collections.Generic;
using LH.Schema;
using UnityEngine;

namespace LH.Export
{
    public sealed class LhSceneExportValidationResult
    {
        public LhSceneExportValidationResult(List<string> errors, List<string> warnings = null)
        {
            Errors = errors ?? new List<string>();
            Warnings = warnings ?? new List<string>();
        }

        public bool IsValid => Errors.Count == 0;
        public List<string> Errors { get; }
        public List<string> Warnings { get; }
    }

    public static class LhSceneExportValidator
    {
        public static LhSceneExportValidationResult ValidateLegacy(LhLegacySceneDto scene)
        {
            List<string> errors = new List<string>();
            List<string> warnings = new List<string>();

            ValidateLegacyWalls(scene.wallData, errors);
            ValidateUniqueWallIds(scene.wallData, errors);
            HashSet<int> wallIds = CollectWallIds(scene.wallData);
            HashSet<int> referencedWallIds = ValidateLegacyRooms(scene.roomData, wallIds, errors);
            ValidateReferencedLegacyWalls(scene.wallData, referencedWallIds, warnings);
            WarnAboutViewerWallSnapping(scene.wallData, warnings);

            return new LhSceneExportValidationResult(errors, warnings);
        }

        // The viewer links a room to the first wall with a matching id, so a repeated id leaves a wall unlinked.
        private static void ValidateUniqueWallIds(List<LhLegacyWallDto> walls, List<string> errors)
        {
            if (walls == null)
            {
                return;
            }

            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < walls.Count; i++)
            {
                if (!seen.Add(walls[i].id))
                {
                    errors.Add($"wallData[{i}] '{walls[i].name}' repeats wall id {walls[i].id}.");
                }
            }
        }

        private static HashSet<int> CollectWallIds(List<LhLegacyWallDto> walls)
        {
            HashSet<int> ids = new HashSet<int>();
            if (walls == null)
            {
                return ids;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                if (walls[i].id > 0)
                {
                    ids.Add(walls[i].id);
                }
            }

            return ids;
        }

        private static void ValidateLegacyWalls(List<LhLegacyWallDto> walls, List<string> errors)
        {
            if (walls == null || walls.Count == 0)
            {
                errors.Add("wallData is empty.");
                return;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                LhLegacyWallDto wall = walls[i];
                string path = $"wallData[{i}]";
                if (wall.id <= 0)
                {
                    errors.Add($"{path} '{wall.name}' has invalid id.");
                }

                if (wall.segments == null || wall.segments.Count == 0)
                {
                    errors.Add($"{path} '{wall.name}' has no segments.");
                    continue;
                }

                for (int segmentIndex = 0; segmentIndex < wall.segments.Count; segmentIndex++)
                {
                    ValidateWallSegment(wall.segments[segmentIndex], $"{path}.segments[{segmentIndex}]", errors);
                }
            }
        }

        private static void ValidateWallSegment(LhWallSegmentDto segment, string path, List<string> errors)
        {
            ValidateNonZeroVector(segment.scale, $"{path}.scale", errors);

            bool hasDoor = segment.door != null && segment.door.isExist;
            bool hasWindow = segment.window != null && segment.window.isExist;
            if (segment.hasInterior && !hasDoor && !hasWindow)
            {
                errors.Add($"{path} hasInterior is true but has no existing door or window.");
            }

            if (hasDoor)
            {
                ValidateOpening(segment.door, $"{path}.door", errors);
            }

            if (hasWindow)
            {
                ValidateOpening(segment.window, $"{path}.window", errors);
            }
        }

        private static void ValidateOpening(LhDoorDto opening, string path, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(opening.code))
            {
                errors.Add($"{path} is missing code.");
            }

            ValidateNonZeroVector(opening.scale, $"{path}.scale", errors);
        }

        private static void ValidateOpening(LhWindowDto opening, string path, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(opening.code))
            {
                errors.Add($"{path} is missing code.");
            }

            ValidateNonZeroVector(opening.scale, $"{path}.scale", errors);
        }

        private static HashSet<int> ValidateLegacyRooms(List<LhLegacyRoomDto> rooms, HashSet<int> wallIds, List<string> errors)
        {
            if (rooms == null || rooms.Count == 0)
            {
                errors.Add("roomData is empty.");
                return new HashSet<int>();
            }

            HashSet<int> referencedWallIds = new HashSet<int>();
            for (int i = 0; i < rooms.Count; i++)
            {
                LhLegacyRoomDto room = rooms[i];
                string path = $"roomData[{i}]";
                string roomLabel = string.IsNullOrWhiteSpace(room.name) ? "(unnamed)" : room.name;

                if (string.IsNullOrWhiteSpace(room.code))
                {
                    errors.Add($"{path} '{roomLabel}' is missing code.");
                }

                if (room.walls == null || room.walls.Count == 0)
                {
                    errors.Add($"{path} '{roomLabel}' has no wall references.");
                }
                else
                {
                    for (int wallIndex = 0; wallIndex < room.walls.Count; wallIndex++)
                    {
                        int wallId = room.walls[wallIndex];
                        referencedWallIds.Add(wallId);
                        if (wallIds == null || !wallIds.Contains(wallId))
                        {
                            errors.Add($"{path}.walls[{wallIndex}] references missing wall id {wallId}.");
                        }
                    }
                }

                ValidateSurface(room.floor, $"{path}.floor", errors);
                ValidateSurface(room.ceil, $"{path}.ceil", errors);

                // A room without baseboards exports an empty one, which is valid; only a built mesh is checked.
                if (room.baseboard.meshType != 0)
                {
                    ValidateSurface(room.baseboard, $"{path}.baseboard", errors);
                }
                ValidateLegacyFurniture(room.furnish, path, errors);
            }

            return referencedWallIds;
        }

        private static void ValidateReferencedLegacyWalls(List<LhLegacyWallDto> walls, HashSet<int> referencedWallIds, List<string> warnings)
        {
            if (walls == null)
            {
                return;
            }

            for (int i = 0; i < walls.Count; i++)
            {
                LhLegacyWallDto wall = walls[i];
                if (wall.id <= 0)
                {
                    continue;
                }

                if (referencedWallIds == null || !referencedWallIds.Contains(wall.id))
                {
                    string wallLabel = string.IsNullOrWhiteSpace(wall.name) ? wall.id.ToString() : wall.name;
                    warnings.Add($"wallData[{i}] '{wallLabel}' is not referenced by any roomData walls entry.");
                }
            }
        }
        private static void ValidateSurface(LhSurfaceDto surface, string path, List<string> errors)
        {
            ValidateNonZeroVector(surface.scale, $"{path}.scale", errors);

            if (surface.meshType == 0)
            {
                return;
            }

            if (surface.mesh.vertices == null)
            {
                errors.Add($"{path} custom mesh has no vertices list.");
            }

            if (surface.mesh.triangles == null)
            {
                errors.Add($"{path} custom mesh has no triangles list.");
            }

            if (surface.mesh.normals == null)
            {
                errors.Add($"{path} custom mesh has no normals list.");
            }

            if (surface.mesh.uvs == null)
            {
                errors.Add($"{path} custom mesh has no uvs list.");
            }

            if (surface.mesh.triangles != null && surface.mesh.triangles.Count % 3 != 0)
            {
                errors.Add($"{path} custom mesh triangle list length is not divisible by 3.");
            }

            if (surface.mesh.vertices != null && surface.mesh.normals != null && surface.mesh.normals.Count != 0 && surface.mesh.normals.Count != surface.mesh.vertices.Count)
            {
                errors.Add($"{path} custom mesh normals count does not match vertices count.");
            }

            if (surface.mesh.vertices != null && surface.mesh.uvs != null && surface.mesh.uvs.Count != 0 && surface.mesh.uvs.Count != surface.mesh.vertices.Count)
            {
                errors.Add($"{path} custom mesh uvs count does not match vertices count.");
            }
        }

        private static void ValidateLegacyFurniture(List<LhLegacyFurnitureDto> furniture, string roomPath, List<string> errors)
        {
            if (furniture == null)
            {
                errors.Add($"{roomPath}.furnish is missing.");
                return;
            }

            for (int i = 0; i < furniture.Count; i++)
            {
                LhLegacyFurnitureDto item = furniture[i];
                string path = $"{roomPath}.furnish[{i}]";
                if (string.IsNullOrWhiteSpace(item.code))
                {
                    errors.Add($"{path} is missing code.");
                }

                ValidateNonZeroVector(item.scale, $"{path}.scale", errors);

                if (item.defects == null)
                {
                    errors.Add($"{path}.defects is missing.");
                    continue;
                }

                for (int defectIndex = 0; defectIndex < item.defects.Count; defectIndex++)
                {
                    LhFurnitureDefectDto defect = item.defects[defectIndex];
                    string defectPath = $"{path}.defects[{defectIndex}]";
                    if (string.IsNullOrWhiteSpace(defect.mntnCd))
                    {
                        errors.Add($"{defectPath} is missing mntnCd.");
                    }

                    if (string.IsNullOrWhiteSpace(defect.locCd))
                    {
                        errors.Add($"{defectPath} is missing locCd.");
                    }

                    if (string.IsNullOrWhiteSpace(defect.mtrlCd))
                    {
                        errors.Add($"{defectPath} is missing mtrlCd.");
                    }
                }
            }
        }

        // The mobile viewer (WallApplicator, WallTest.SnapNearCardinalEuler) turns walls within a degree of an axis
        // onto it and merges wall ends that lie within 55% of the thinnest wall of each other, except ends that
        // stand on another wall's body (viewer builds from 2026-12 on; older ones merge those too). An end it moves
        // further than ViewerSnapWarningDistance leaves the wall away from the baseboards and floors that are
        // exported where the editor drew them.
        private const float ViewerCornerSnapMinimumTolerance = 0.05f;
        private const float ViewerCornerSnapDepthRatio = 0.55f;
        private const float ViewerCardinalSnapDegrees = 1f;
        // 5 mm: below that the gap is a sliver of the 12 mm board and hard to see on a phone screen.
        private const float ViewerSnapWarningDistance = 0.05f;
        private const float MillimetersPerUnit = 100f;

        private static void WarnAboutViewerWallSnapping(List<LhLegacyWallDto> walls, List<string> warnings)
        {
            if (walls == null || walls.Count == 0)
            {
                return;
            }

            float referenceDepth = 0f;
            for (int i = 0; i < walls.Count; i++)
            {
                float depth = Mathf.Abs(walls[i].scale.z);
                if (depth > 0.0001f)
                {
                    referenceDepth = referenceDepth <= 0f ? depth : Mathf.Min(referenceDepth, depth);
                }
            }

            float tolerance = Mathf.Max(ViewerCornerSnapMinimumTolerance, referenceDepth * ViewerCornerSnapDepthRatio);
            int count = walls.Count * 2;
            var drawn = new Vector3[count];
            var placed = new Vector3[count];
            for (int i = 0; i < walls.Count; i++)
            {
                Vector3 center = new Vector3(walls[i].position.x, walls[i].position.y, walls[i].position.z);
                float halfLength = walls[i].scale.x * 0.5f;
                Vector3 drawnHalf = YawDirection(walls[i].angle.y) * halfLength;
                Vector3 placedHalf = YawDirection(SnapNearCardinalAngle(walls[i].angle.y)) * halfLength;
                drawn[i * 2] = center - drawnHalf;
                drawn[i * 2 + 1] = center + drawnHalf;
                placed[i * 2] = center - placedHalf;
                placed[i * 2 + 1] = center + placedHalf;
            }

            MergeViewerEndGroups(placed, tolerance, FindEndsStandingOnWallBodies(placed, walls));
            for (int i = 0; i < walls.Count; i++)
            {
                float moved = Mathf.Max(PlanarDistance(drawn[i * 2], placed[i * 2]), PlanarDistance(drawn[i * 2 + 1], placed[i * 2 + 1]));
                if (moved > ViewerSnapWarningDistance)
                {
                    string wallLabel = string.IsNullOrWhiteSpace(walls[i].name) ? walls[i].id.ToString() : walls[i].name;
                    warnings.Add(
                        $"wallData[{i}] '{wallLabel}': the viewer moves an end of this wall by {moved * MillimetersPerUnit:0.#} mm "
                        + "when it joins wall corners, so baseboards and floors may not meet it there. Join the wall ends in the editor, or straighten walls "
                        + "that lean less than a degree (Straighten walls).");
                }
            }
        }

        // An end standing on another wall's body (a T joint) is left where it is by the viewer: within that
        // wall's thickness and more than the smallest corner tolerance from both of its ends.
        private static bool[] FindEndsStandingOnWallBodies(Vector3[] ends, List<LhLegacyWallDto> walls)
        {
            var result = new bool[ends.Length];
            for (int i = 0; i < ends.Length; i++)
            {
                for (int w = 0; w < walls.Count; w++)
                {
                    if (w == i / 2)
                    {
                        continue;
                    }

                    Vector3 a = ends[w * 2];
                    float axisX = ends[w * 2 + 1].x - a.x;
                    float axisZ = ends[w * 2 + 1].z - a.z;
                    float length = PlanarDistance(a, ends[w * 2 + 1]);
                    if (length <= ViewerCornerSnapMinimumTolerance * 2f)
                    {
                        continue;
                    }

                    axisX /= length;
                    axisZ /= length;
                    float offsetX = ends[i].x - a.x;
                    float offsetZ = ends[i].z - a.z;
                    float along = offsetX * axisX + offsetZ * axisZ;
                    float across = Mathf.Abs(axisX * offsetZ - axisZ * offsetX);
                    if (across <= Mathf.Abs(walls[w].scale.z) * 0.5f &&
                        along >= ViewerCornerSnapMinimumTolerance &&
                        along <= length - ViewerCornerSnapMinimumTolerance)
                    {
                        result[i] = true;
                        break;
                    }
                }
            }

            return result;
        }

        // Ends reachable from each other through steps within tolerance (never between a wall's own two ends,
        // never through a T joint end) move to their average, as the viewer does.
        private static void MergeViewerEndGroups(Vector3[] ends, float tolerance, bool[] standsOnWallBody)
        {
            var visited = new bool[ends.Length];
            var group = new List<int>();
            var queue = new Queue<int>();
            for (int i = 0; i < ends.Length; i++)
            {
                if (visited[i])
                {
                    continue;
                }

                group.Clear();
                visited[i] = true;
                if (standsOnWallBody[i])
                {
                    continue;
                }

                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    group.Add(current);
                    for (int j = 0; j < ends.Length; j++)
                    {
                        if (!visited[j] && !standsOnWallBody[j] && j / 2 != current / 2 && PlanarDistance(ends[current], ends[j]) <= tolerance)
                        {
                            visited[j] = true;
                            queue.Enqueue(j);
                        }
                    }
                }

                if (group.Count <= 1)
                {
                    continue;
                }

                Vector3 sum = Vector3.zero;
                for (int g = 0; g < group.Count; g++)
                {
                    sum += ends[group[g]];
                }

                Vector3 average = sum / group.Count;
                for (int g = 0; g < group.Count; g++)
                {
                    ends[group[g]] = average;
                }
            }
        }

        // Where Unity's Quaternion.Euler(0, degrees, 0) turns the +X axis.
        private static Vector3 YawDirection(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(radians), 0f, -Mathf.Sin(radians));
        }

        private static float SnapNearCardinalAngle(float angle)
        {
            float normalized = Repeat(angle, 360f);
            float snapped = Repeat(Mathf.Round(normalized / 90f) * 90f, 360f);
            float delta = Repeat(snapped - normalized, 360f);
            if (delta > 180f)
            {
                delta -= 360f;
            }

            return Mathf.Abs(delta) <= ViewerCardinalSnapDegrees ? snapped : angle;
        }

        // Mathf.Repeat, which the shared core shim does not provide.
        private static float Repeat(float value, float length)
        {
            return Mathf.Clamp(value - (float)System.Math.Floor(value / length) * length, 0f, length);
        }

        private static float PlanarDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (float)System.Math.Sqrt(dx * dx + dz * dz);
        }

        private static void ValidateNonZeroVector(LhVector3Dto value, string path, List<string> errors)
        {
            if (float.IsNaN(value.x) || float.IsNaN(value.y) || float.IsNaN(value.z))
            {
                errors.Add($"{path} contains NaN.");
                return;
            }

            if (Mathf.Approximately(value.x, 0f) ||
                Mathf.Approximately(value.y, 0f) ||
                Mathf.Approximately(value.z, 0f))
            {
                errors.Add($"{path} contains zero.");
            }
        }
    }
}
