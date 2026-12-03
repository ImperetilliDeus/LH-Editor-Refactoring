using System.Collections.Generic;
using UnityEngine;

// One upright rectangle of a room's wall finish, standing just in front of a wall face.
public readonly struct WallFinishQuad
{
    public WallFinishQuad(Vector3 start, Vector3 end, float bottomY, float topY, Vector3 normal, float textureStart)
    {
        Start = start;
        End = end;
        BottomY = bottomY;
        TopY = topY;
        Normal = normal;
        TextureStart = textureStart;
    }

    // Bottom corners in XZ (y ignored), already moved off the wall face into the room.
    public Vector3 Start { get; }
    public Vector3 End { get; }
    public float BottomY { get; }
    public float TopY { get; }

    // Unit XZ normal pointing into the room.
    public Vector3 Normal { get; }

    // Distance along the face where Start lies, so pieces of one face keep their texture in step.
    public float TextureStart { get; }
}

// A room's wall finish, such as tiles in a bathroom: the faces of the walls around the room from the wall bottom
// to the wall top, with the doors and windows cut out, laid a little in front of the walls so the finish shows
// instead of the wall's own material on that side only. The faces follow the baseboard layout's wall matching.
public static class WallFinishLayoutXZ
{
    // How far in front of the wall face the finish stands (2 mm), enough to keep it from flickering with the wall.
    public const float FaceOffset = 0.02f;

    // Texture repeats per world unit, as the editor tiles wall materials (WallTextureTilingUtility).
    public const float TextureRepeatsPerUnit = 0.01f;

    private const float ParallelCosine = 0.98f;
    private const float SpanEpsilon = 0.001f;

    // ccwPolygon must be counter-clockwise in XZ, as RoomData keeps it.
    public static void BuildQuads(IReadOnlyList<Vector3> ccwPolygon, IReadOnlyList<BaseboardWallInput> walls, List<WallFinishQuad> results)
    {
        if (results == null || ccwPolygon == null || ccwPolygon.Count < 3 || walls == null || walls.Count == 0)
        {
            return;
        }

        var uncut = new List<BaseboardWallInput>(walls.Count);
        var wallsById = new Dictionary<string, BaseboardWallInput>();
        for (int i = 0; i < walls.Count; i++)
        {
            uncut.Add(walls[i].WithoutCuts());
            if (!wallsById.ContainsKey(walls[i].WallId))
            {
                wallsById.Add(walls[i].WallId, walls[i]);
            }
        }

        var runs = new List<BaseboardRun>();
        BaseboardLayoutXZ.BuildRuns(ccwPolygon, uncut, null, FaceOffset, runs);
        var breaks = new List<float>();
        var holes = new List<Hole>();
        var heights = new List<Vector2>();
        for (int i = 0; i < runs.Count; i++)
        {
            if (wallsById.TryGetValue(runs[i].WallId, out BaseboardWallInput wall))
            {
                AddRunQuads(runs[i], wall, breaks, holes, heights, results);
            }
        }
    }

    // Appends the quads with vertices relative to origin.
    public static void AppendMesh(
        IReadOnlyList<WallFinishQuad> quads,
        Vector3 origin,
        List<Vector3> vertices,
        List<Vector3> normals,
        List<Vector2> uvs,
        List<int> triangles)
    {
        if (quads == null)
        {
            return;
        }

        for (int i = 0; i < quads.Count; i++)
        {
            WallFinishQuad quad = quads[i];
            Vector3 start = new Vector3(quad.Start.x, 0f, quad.Start.z) - new Vector3(origin.x, 0f, origin.z);
            Vector3 end = new Vector3(quad.End.x, 0f, quad.End.z) - new Vector3(origin.x, 0f, origin.z);
            float bottom = quad.BottomY - origin.y;
            float top = quad.TopY - origin.y;
            float uStart = quad.TextureStart * TextureRepeatsPerUnit;
            float uEnd = (quad.TextureStart + Vector3.Distance(start, end)) * TextureRepeatsPerUnit;
            float vBottom = quad.BottomY * TextureRepeatsPerUnit;
            float vTop = quad.TopY * TextureRepeatsPerUnit;

            int index = vertices.Count;
            vertices.Add(start + Vector3.up * bottom);
            vertices.Add(end + Vector3.up * bottom);
            vertices.Add(end + Vector3.up * top);
            vertices.Add(start + Vector3.up * top);
            for (int n = 0; n < 4; n++)
            {
                normals.Add(quad.Normal);
            }

            uvs.Add(new Vector2(uStart, vBottom));
            uvs.Add(new Vector2(uEnd, vBottom));
            uvs.Add(new Vector2(uEnd, vTop));
            uvs.Add(new Vector2(uStart, vTop));

            // Unity treats a triangle as front-facing toward Cross(b - a, c - a).
            Vector3 facing = Vector3.Cross(vertices[index + 1] - vertices[index], vertices[index + 2] - vertices[index]);
            if (Vector3.Dot(facing, quad.Normal) >= 0f)
            {
                triangles.Add(index);
                triangles.Add(index + 1);
                triangles.Add(index + 2);
                triangles.Add(index);
                triangles.Add(index + 2);
                triangles.Add(index + 3);
            }
            else
            {
                triangles.Add(index);
                triangles.Add(index + 2);
                triangles.Add(index + 1);
                triangles.Add(index);
                triangles.Add(index + 3);
                triangles.Add(index + 2);
            }
        }
    }

    private readonly struct Hole
    {
        public Hole(float from, float to, float bottomY, float topY)
        {
            From = from;
            To = to;
            BottomY = bottomY;
            TopY = topY;
        }

        public float From { get; }
        public float To { get; }
        public float BottomY { get; }
        public float TopY { get; }
    }

    private static void AddRunQuads(
        BaseboardRun run,
        BaseboardWallInput wall,
        List<float> breaks,
        List<Hole> holes,
        List<Vector2> heights,
        List<WallFinishQuad> results)
    {
        float bottom = run.BottomY;
        float top = wall.TopY;
        if (top - bottom <= SpanEpsilon)
        {
            return;
        }

        Vector3 runStart = new Vector3(run.Start.x, 0f, run.Start.z);
        Vector3 along = new Vector3(run.End.x, 0f, run.End.z) - runStart;
        float length = along.magnitude;
        if (length < GeometryTolerance.MinimumWallLength)
        {
            return;
        }

        Vector3 direction = along / length;
        Vector3 inward = new Vector3(run.InwardNormal.x, 0f, run.InwardNormal.z).normalized;
        Vector3 faceStart = runStart + inward * FaceOffset;

        breaks.Clear();
        breaks.Add(0f);
        breaks.Add(length);
        holes.Clear();
        CollectHoles(runStart, direction, length, wall, breaks, holes);
        breaks.Sort();

        for (int i = 0; i + 1 < breaks.Count; i++)
        {
            float from = breaks[i];
            float to = breaks[i + 1];
            if (to - from <= SpanEpsilon)
            {
                continue;
            }

            float middle = (from + to) * 0.5f;
            heights.Clear();
            heights.Add(new Vector2(bottom, top));
            for (int h = 0; h < holes.Count; h++)
            {
                if (holes[h].From < middle && middle < holes[h].To)
                {
                    SubtractHeight(heights, holes[h].BottomY, holes[h].TopY);
                }
            }

            for (int h = 0; h < heights.Count; h++)
            {
                if (heights[h].y - heights[h].x <= SpanEpsilon)
                {
                    continue;
                }

                results.Add(new WallFinishQuad(
                    faceStart + direction * from,
                    faceStart + direction * to,
                    heights[h].x,
                    heights[h].y,
                    inward,
                    from));
            }
        }
    }

    // The wall's openings as spans of the run (0..length). A run that does not follow the wall, such as the end face
    // of a free-standing wall, has none.
    private static void CollectHoles(Vector3 runStart, Vector3 direction, float length, BaseboardWallInput wall, List<float> breaks, List<Hole> holes)
    {
        IReadOnlyList<WallOpeningSpan> openings = wall.Openings;
        if (openings == null || openings.Count == 0)
        {
            return;
        }

        Vector3 wallStart = new Vector3(wall.Start.x, 0f, wall.Start.z);
        Vector3 wallVector = new Vector3(wall.End.x, 0f, wall.End.z) - wallStart;
        float wallLength = wallVector.magnitude;
        if (wallLength < GeometryTolerance.MinimumWallLength)
        {
            return;
        }

        Vector3 wallDirection = wallVector / wallLength;
        if (Mathf.Abs(Vector3.Dot(direction, wallDirection)) < ParallelCosine)
        {
            return;
        }

        for (int i = 0; i < openings.Count; i++)
        {
            WallOpeningSpan opening = openings[i];
            float a = Vector3.Dot(wallStart + wallDirection * opening.From - runStart, direction);
            float b = Vector3.Dot(wallStart + wallDirection * opening.To - runStart, direction);
            float from = Mathf.Clamp(Mathf.Min(a, b), 0f, length);
            float to = Mathf.Clamp(Mathf.Max(a, b), 0f, length);
            if (to - from <= SpanEpsilon || opening.TopY - opening.BottomY <= SpanEpsilon)
            {
                continue;
            }

            holes.Add(new Hole(from, to, opening.BottomY, opening.TopY));
            breaks.Add(from);
            breaks.Add(to);
        }
    }

    // Removes [cutBottom, cutTop] from the height spans (x = bottom, y = top).
    private static void SubtractHeight(List<Vector2> heights, float cutBottom, float cutTop)
    {
        for (int i = heights.Count - 1; i >= 0; i--)
        {
            Vector2 span = heights[i];
            if (cutTop <= span.x || cutBottom >= span.y)
            {
                continue;
            }

            heights.RemoveAt(i);
            if (cutTop < span.y)
            {
                heights.Insert(i, new Vector2(cutTop, span.y));
            }

            if (cutBottom > span.x)
            {
                heights.Insert(i, new Vector2(span.x, cutBottom));
            }
        }
    }
}
