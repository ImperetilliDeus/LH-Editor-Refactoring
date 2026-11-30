using System.Collections.Generic;
using UnityEngine;

// What loading a work state does to its walls before anything is built from them: a shorter wall with openings
// that lies inside a longer one is merged into it, rooms follow the merged ids, and walls meeting at the same
// point share one vertex id. The editor's loader and the web export both run these on the work state.
public static class LhWorkStateNormalizer
{
    private const float MinimumWallLength = GeometryTolerance.MinimumWallLength;

    // Runs the three steps in the loader's order and returns the merged-away wall ids with the id that replaced them.
    public static Dictionary<string, string> Normalize(LhWorkStateDto state)
    {
        if (state == null)
        {
            return new Dictionary<string, string>(System.StringComparer.Ordinal);
        }

        Dictionary<string, string> mergedWallIds = MergeOverlappingOpeningWalls(state.walls);
        RemapRoomWallIds(state.rooms, mergedWallIds);
        CanonicalizeVertexIds(state.walls);
        return mergedWallIds;
    }

    public static bool HasOpenings(LhWorkWallDto wallDto)
    {
        return wallDto != null && wallDto.openings != null && wallDto.openings.Count > 0;
    }

    public static Dictionary<string, string> MergeOverlappingOpeningWalls(List<LhWorkWallDto> walls)
    {
        Dictionary<string, string> mergedWallIds = new Dictionary<string, string>(System.StringComparer.Ordinal);
        if (walls == null || walls.Count < 2)
        {
            return mergedWallIds;
        }

        List<int> wallIndices = new List<int>(walls.Count);
        for (int i = 0; i < walls.Count; i++)
        {
            wallIndices.Add(i);
        }

        wallIndices.Sort((left, right) => GetWallLength(walls[right]).CompareTo(GetWallLength(walls[left])));

        bool[] merged = new bool[walls.Count];
        for (int i = 0; i < wallIndices.Count; i++)
        {
            int targetIndex = wallIndices[i];
            if (merged[targetIndex])
            {
                continue;
            }

            LhWorkWallDto target = walls[targetIndex];
            if (!HasOpenings(target))
            {
                continue;
            }

            for (int j = 0; j < wallIndices.Count; j++)
            {
                int sourceIndex = wallIndices[j];
                if (sourceIndex == targetIndex || merged[sourceIndex])
                {
                    continue;
                }

                LhWorkWallDto source = walls[sourceIndex];
                if (!CanMergeNestedOpeningWall(target, source))
                {
                    continue;
                }

                MergeOpeningsIntoWall(target, source);
                if (!string.IsNullOrWhiteSpace(source.id) && !string.IsNullOrWhiteSpace(target.id))
                {
                    mergedWallIds[source.id] = target.id;
                }

                merged[sourceIndex] = true;
            }
        }

        for (int i = walls.Count - 1; i >= 0; i--)
        {
            if (merged[i])
            {
                walls.RemoveAt(i);
            }
        }

        return mergedWallIds;
    }

    public static void RemapRoomWallIds(IReadOnlyList<LhWorkRoomDto> rooms, Dictionary<string, string> mergedWallIds)
    {
        if (rooms == null || mergedWallIds == null || mergedWallIds.Count == 0)
        {
            return;
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            LhWorkRoomDto room = rooms[i];
            if (room == null)
            {
                continue;
            }

            NormalizeWallIdList(room.wallIds, mergedWallIds);
            NormalizeWallIdList(room.manualWallIds, mergedWallIds);
            NormalizeWallIdList(room.baseboardExcludedWallIds, mergedWallIds);
        }
    }

    private static void NormalizeWallIdList(List<string> wallIds, Dictionary<string, string> mergedWallIds)
    {
        if (wallIds == null || mergedWallIds == null || mergedWallIds.Count == 0)
        {
            return;
        }

        HashSet<string> seenIds = new HashSet<string>(System.StringComparer.Ordinal);
        for (int i = wallIds.Count - 1; i >= 0; i--)
        {
            string wallId = wallIds[i] ?? string.Empty;
            if (mergedWallIds.TryGetValue(wallId, out string mergedWallId))
            {
                wallId = mergedWallId;
                wallIds[i] = mergedWallId;
            }

            if (!seenIds.Add(wallId))
            {
                wallIds.RemoveAt(i);
            }
        }
    }

    private static bool CanMergeNestedOpeningWall(LhWorkWallDto target, LhWorkWallDto source)
    {
        if (!HasOpenings(target) ||
            !HasOpenings(source) ||
            target == source ||
            !HasCompatibleWallMetadata(target, source))
        {
            return false;
        }

        Vector3 targetStart = target.start.ToVector3();
        Vector3 targetEnd = target.end.ToVector3();
        Vector3 sourceStart = source.start.ToVector3();
        Vector3 sourceEnd = source.end.ToVector3();

        Vector3 targetDirection = targetEnd - targetStart;
        targetDirection.y = 0f;
        float targetLength = targetDirection.magnitude;
        if (targetLength <= MinimumWallLength)
        {
            return false;
        }

        targetDirection /= targetLength;

        Vector3 sourceDirection = sourceEnd - sourceStart;
        sourceDirection.y = 0f;
        float sourceLength = sourceDirection.magnitude;
        if (sourceLength <= MinimumWallLength || sourceLength >= targetLength - 0.0001f)
        {
            return false;
        }

        sourceDirection /= sourceLength;
        if (Mathf.Abs(Vector3.Dot(targetDirection, sourceDirection)) < 0.9999f)
        {
            return false;
        }

        float sourceStartDistance = Vector3.Dot(sourceStart - targetStart, targetDirection);
        float sourceEndDistance = Vector3.Dot(sourceEnd - targetStart, targetDirection);
        float sourceMin = Mathf.Min(sourceStartDistance, sourceEndDistance);
        float sourceMax = Mathf.Max(sourceStartDistance, sourceEndDistance);
        if (sourceMin < -0.001f || sourceMax > targetLength + 0.001f)
        {
            return false;
        }

        return SharesEndpointXZ(targetStart, targetEnd, sourceStart, sourceEnd);
    }

    private static bool HasCompatibleWallMetadata(LhWorkWallDto left, LhWorkWallDto right)
    {
        return Mathf.Abs(left.thickness - right.thickness) <= 0.0001f &&
            Mathf.Abs(left.height - right.height) <= 0.0001f &&
            Mathf.Abs(left.centerY - right.centerY) <= 0.0001f &&
            string.Equals(left.textureCode ?? string.Empty, right.textureCode ?? string.Empty, System.StringComparison.Ordinal);
    }

    private static bool SharesEndpointXZ(Vector3 targetStart, Vector3 targetEnd, Vector3 sourceStart, Vector3 sourceEnd)
    {
        return ArePointsNearXZ(targetStart, sourceStart) ||
            ArePointsNearXZ(targetStart, sourceEnd) ||
            ArePointsNearXZ(targetEnd, sourceStart) ||
            ArePointsNearXZ(targetEnd, sourceEnd);
    }

    private static bool ArePointsNearXZ(Vector3 left, Vector3 right)
    {
        float dx = left.x - right.x;
        float dz = left.z - right.z;
        return dx * dx + dz * dz <= 0.0001f;
    }

    private static void MergeOpeningsIntoWall(LhWorkWallDto target, LhWorkWallDto source)
    {
        if (target == null || source == null || source.openings == null)
        {
            return;
        }

        if (target.openings == null)
        {
            target.openings = new List<LhWorkOpeningDto>();
        }

        Vector3 targetStart = target.start.ToVector3();
        Vector3 targetEnd = target.end.ToVector3();
        Vector3 targetDirection = targetEnd - targetStart;
        targetDirection.y = 0f;
        float targetLength = targetDirection.magnitude;
        if (targetLength <= MinimumWallLength)
        {
            return;
        }

        targetDirection /= targetLength;

        Vector3 sourceStart = source.start.ToVector3();
        Vector3 sourceEnd = source.end.ToVector3();
        Vector3 sourceDirection = sourceEnd - sourceStart;
        sourceDirection.y = 0f;
        float sourceLength = sourceDirection.magnitude;
        if (sourceLength <= MinimumWallLength)
        {
            return;
        }

        sourceDirection /= sourceLength;
        bool reversed = Vector3.Dot(sourceDirection, targetDirection) < 0f;
        for (int i = 0; i < source.openings.Count; i++)
        {
            LhWorkOpeningDto opening = source.openings[i];
            if (opening == null)
            {
                continue;
            }

            Vector3 openingWorldPoint = sourceStart + sourceDirection * opening.centerDistance;
            float targetCenterDistance = Vector3.Dot(openingWorldPoint - targetStart, targetDirection);
            if (targetCenterDistance < -0.001f || targetCenterDistance > targetLength + 0.001f)
            {
                continue;
            }

            LhWorkOpeningDto mergedOpening = CloneOpening(opening);
            mergedOpening.centerDistance = Mathf.Clamp(targetCenterDistance, 0f, targetLength);
            if (reversed)
            {
                mergedOpening.facingMode = (int)OpeningFacing.ForReversedWall(OpeningFacing.FromStoredValue(opening.facingMode));
            }

            if (!ContainsEquivalentOpening(target.openings, mergedOpening))
            {
                target.openings.Add(mergedOpening);
            }
        }

        target.openings.Sort((left, right) => left.centerDistance.CompareTo(right.centerDistance));
    }

    private static LhWorkOpeningDto CloneOpening(LhWorkOpeningDto source)
    {
        return new LhWorkOpeningDto
        {
            type = source.type ?? string.Empty,
            doorTypeKey = source.doorTypeKey ?? string.Empty,
            windowTypeKey = source.windowTypeKey ?? string.Empty,
            prefabKey = source.prefabKey ?? string.Empty,
            doorOpensRight = source.doorOpensRight,
            doorVerticalFlip = source.doorVerticalFlip,
            facingMode = source.facingMode,
            centerDistance = source.centerDistance,
            width = source.width,
            height = source.height,
            depth = source.depth,
            bottomY = source.bottomY,
        };
    }

    private static bool ContainsEquivalentOpening(IReadOnlyList<LhWorkOpeningDto> openings, LhWorkOpeningDto candidate)
    {
        if (openings == null || candidate == null)
        {
            return false;
        }

        for (int i = 0; i < openings.Count; i++)
        {
            LhWorkOpeningDto opening = openings[i];
            if (opening == null)
            {
                continue;
            }

            if (string.Equals(opening.type ?? string.Empty, candidate.type ?? string.Empty, System.StringComparison.Ordinal) &&
                string.Equals(opening.doorTypeKey ?? string.Empty, candidate.doorTypeKey ?? string.Empty, System.StringComparison.Ordinal) &&
                string.Equals(opening.windowTypeKey ?? string.Empty, candidate.windowTypeKey ?? string.Empty, System.StringComparison.Ordinal) &&
                string.Equals(opening.prefabKey ?? string.Empty, candidate.prefabKey ?? string.Empty, System.StringComparison.Ordinal) &&
                Mathf.Abs(opening.centerDistance - candidate.centerDistance) <= 0.001f &&
                Mathf.Abs(opening.width - candidate.width) <= 0.001f)
            {
                return true;
            }
        }

        return false;
    }

    private static float GetWallLength(LhWorkWallDto wall)
    {
        if (wall == null)
        {
            return 0f;
        }

        Vector3 delta = wall.end.ToVector3() - wall.start.ToVector3();
        delta.y = 0f;
        return delta.magnitude;
    }

    public static void CanonicalizeVertexIds(IReadOnlyList<LhWorkWallDto> walls)
    {
        if (walls == null || walls.Count == 0)
        {
            return;
        }

        Dictionary<VertexCoordinateKey, int> canonicalIdsByCoordinate = new Dictionary<VertexCoordinateKey, int>();
        for (int i = 0; i < walls.Count; i++)
        {
            LhWorkWallDto wall = walls[i];
            if (wall == null)
            {
                continue;
            }

            RegisterCanonicalVertexId(wall.start.ToVector3(), wall.startVertexId, canonicalIdsByCoordinate);
            RegisterCanonicalVertexId(wall.end.ToVector3(), wall.endVertexId, canonicalIdsByCoordinate);
        }

        for (int i = 0; i < walls.Count; i++)
        {
            LhWorkWallDto wall = walls[i];
            if (wall == null)
            {
                continue;
            }

            wall.startVertexId = ResolveCanonicalVertexId(wall.start.ToVector3(), wall.startVertexId, canonicalIdsByCoordinate);
            wall.endVertexId = ResolveCanonicalVertexId(wall.end.ToVector3(), wall.endVertexId, canonicalIdsByCoordinate);
        }
    }

    private static void RegisterCanonicalVertexId(
        Vector3 point,
        int vertexId,
        Dictionary<VertexCoordinateKey, int> canonicalIdsByCoordinate)
    {
        if (canonicalIdsByCoordinate == null || vertexId <= 0)
        {
            return;
        }

        VertexCoordinateKey key = VertexCoordinateKey.From(point);
        if (!canonicalIdsByCoordinate.ContainsKey(key))
        {
            canonicalIdsByCoordinate[key] = vertexId;
        }
    }

    private static int ResolveCanonicalVertexId(
        Vector3 point,
        int vertexId,
        Dictionary<VertexCoordinateKey, int> canonicalIdsByCoordinate)
    {
        if (canonicalIdsByCoordinate == null)
        {
            return vertexId;
        }

        return canonicalIdsByCoordinate.TryGetValue(VertexCoordinateKey.From(point), out int canonicalId)
            ? canonicalId
            : vertexId;
    }

    private readonly struct VertexCoordinateKey
    {
        private const float Precision = 10000f;

        private readonly int x;
        private readonly int y;
        private readonly int z;

        private VertexCoordinateKey(int x, int y, int z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static VertexCoordinateKey From(Vector3 point)
        {
            return new VertexCoordinateKey(
                Mathf.RoundToInt(point.x * Precision),
                Mathf.RoundToInt(point.y * Precision),
                Mathf.RoundToInt(point.z * Precision));
        }
    }
}
