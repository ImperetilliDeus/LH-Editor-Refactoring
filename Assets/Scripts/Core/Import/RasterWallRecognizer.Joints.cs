using System.Collections.Generic;
using UnityEngine;

public static partial class RasterWallRecognizer
{
    // Joins collinear pieces of the same wall. Pieces that touch always join, and so do pieces split by a crossing
    // or T junction square (the gap is the crossing wall's thickness). Wider gaps join only up to maxGap and only
    // when the gap is mostly light, as a door or window opening is; a dark gap is another wall (a thicker stretch).
    private static void MergeCollinear(List<Piece> pieces, bool[] opened, int width, int height, float maxThickness, float slack, float maxGap)
    {
        bool merged = true;
        while (merged)
        {
            merged = false;
            pieces.Sort(CompareAlong);
            for (int i = 0; i < pieces.Count && !merged; i++)
            {
                for (int j = i + 1; j < pieces.Count; j++)
                {
                    if (CanMerge(pieces, pieces[i], pieces[j], opened, width, height, maxThickness, slack, maxGap, out bool bridged))
                    {
                        Merge(pieces[i], pieces[j], bridged);
                        pieces.RemoveAt(j);
                        merged = true;
                        break;
                    }
                }
            }
        }
    }

    private static int CompareAlong(Piece a, Piece b)
    {
        if (a.Horizontal != b.Horizontal)
        {
            return a.Horizontal ? -1 : 1;
        }

        int byCross = a.Cross.CompareTo(b.Cross);
        return byCross != 0 ? byCross : a.A0.CompareTo(b.A0);
    }

    // bridged tells whether the pieces join across a light gap (an opening) rather than touching or meeting at a
    // crossing wall.
    private static bool CanMerge(List<Piece> pieces, Piece a, Piece b, bool[] opened, int width, int height, float maxThickness, float slack, float maxGap, out bool bridged)
    {
        bridged = false;
        if (a.Horizontal != b.Horizontal
            || Mathf.Abs(a.Cross - b.Cross) > EdgeTolerance
            || Mathf.Abs(a.Thickness - b.Thickness) > Mathf.Max(EdgeTolerance, 0.15f * Mathf.Max(a.Thickness, b.Thickness)))
        {
            return false;
        }

        Piece first = a.A0 <= b.A0 ? a : b;
        Piece second = first == a ? b : a;
        float gap = second.A0 - first.A1;
        if (gap <= 1f)
        {
            return true;
        }

        if (gap <= maxThickness + slack && HasCrossingWall(pieces, first, first.A1, second.A0, slack))
        {
            return true;
        }

        bridged = gap <= maxGap && DarkShare(opened, width, height, first, first.A1, second.A0) < 0.5f;
        return bridged;
    }

    // The share of dark pixels in the wall's band between along positions from and to.
    private static float DarkShare(bool[] opened, int width, int height, Piece line, float from, float to)
    {
        float half = line.Thickness * 0.5f;
        int a0 = Mathf.Max(0, Mathf.CeilToInt(from));
        int a1 = Mathf.Min(line.Horizontal ? width : height, Mathf.FloorToInt(to));
        int c0 = Mathf.Max(0, Mathf.CeilToInt(line.Cross - half));
        int c1 = Mathf.Min(line.Horizontal ? height : width, Mathf.FloorToInt(line.Cross + half));
        int total = 0;
        int dark = 0;
        for (int along = a0; along < a1; along++)
        {
            for (int cross = c0; cross < c1; cross++)
            {
                total++;
                if (opened[Index(along, cross, width, line.Horizontal)])
                {
                    dark++;
                }
            }
        }

        return total > 0 ? (float)dark / total : 0f;
    }

    // Whether a perpendicular piece lies in the gap (from, to) of the wall line and reaches the wall's band.
    private static bool HasCrossingWall(List<Piece> pieces, Piece line, float from, float to, float slack)
    {
        float half = line.Thickness * 0.5f + slack;
        foreach (Piece other in pieces)
        {
            if (other.Horizontal == line.Horizontal)
            {
                continue;
            }

            if (other.Cross >= from - slack && other.Cross <= to + slack
                && other.A0 <= line.Cross + half && other.A1 >= line.Cross - half)
            {
                return true;
            }
        }

        return false;
    }

    private static void Merge(Piece into, Piece other, bool bridged)
    {
        if (bridged)
        {
            Piece first = into.A0 <= other.A0 ? into : other;
            Piece second = first == into ? other : into;
            into.Gaps.Add(new Gap(first.A1, second.A0, false));
        }

        into.Gaps.AddRange(other.Gaps);
        float lengthA = into.Length;
        float lengthB = other.Length;
        float total = lengthA + lengthB;
        into.Cross = (into.Cross * lengthA + other.Cross * lengthB) / total;
        into.Thickness = (into.Thickness * lengthA + other.Thickness * lengthB) / total;
        into.A0 = Mathf.Min(into.A0, other.A0);
        into.A1 = Mathf.Max(into.A1, other.A1);
    }

    // A wall whose thickness steps is traced as end-to-end pieces whose centre lines are a little apart, so they
    // would not meet. Each run of such pieces gets one centre line (the length-weighted average) and the touching
    // ends meet halfway; the pieces keep their own thicknesses.
    private static void AlignSteps(List<Piece> pieces, float slack)
    {
        var parent = new int[pieces.Count];
        for (int i = 0; i < parent.Length; i++)
        {
            parent[i] = i;
        }

        for (int i = 0; i < pieces.Count; i++)
        {
            for (int j = 0; j < pieces.Count; j++)
            {
                Piece a = pieces[i];
                Piece b = pieces[j];
                if (i == j || a.Horizontal != b.Horizontal
                    || Mathf.Abs(a.Cross - b.Cross) > Mathf.Max(a.Thickness, b.Thickness) * 0.5f
                    || Mathf.Abs(b.A0 - a.A1) > slack)
                {
                    continue;
                }

                float meet = (a.A1 + b.A0) * 0.5f;
                a.A1 = meet;
                b.A0 = meet;
                parent[StepRoot(parent, i)] = StepRoot(parent, j);
            }
        }

        var sums = new Dictionary<int, float>();
        var lengths = new Dictionary<int, float>();
        for (int i = 0; i < pieces.Count; i++)
        {
            int root = StepRoot(parent, i);
            sums.TryGetValue(root, out float sum);
            lengths.TryGetValue(root, out float length);
            sums[root] = sum + pieces[i].Cross * pieces[i].Length;
            lengths[root] = length + pieces[i].Length;
        }

        for (int i = 0; i < pieces.Count; i++)
        {
            int root = StepRoot(parent, i);
            if (lengths[root] > 0f)
            {
                pieces[i].Cross = sums[root] / lengths[root];
            }
        }
    }

    private static int StepRoot(int[] parent, int index)
    {
        while (parent[index] != index)
        {
            parent[index] = parent[parent[index]];
            index = parent[index];
        }

        return index;
    }

    // Moves each end that stops at (or runs into) a perpendicular wall onto that wall's centre line: two such ends
    // make an L corner at the crossing, one makes a T stem. Every move is worked out from the unmoved pieces, so the
    // order does not matter.
    private static void JoinEnds(List<Piece> pieces, float slack)
    {
        var starts = new float[pieces.Count];
        var ends = new float[pieces.Count];
        for (int i = 0; i < pieces.Count; i++)
        {
            starts[i] = JoinedEnd(pieces, pieces[i], pieces[i].A0, slack);
            ends[i] = JoinedEnd(pieces, pieces[i], pieces[i].A1, slack);
        }

        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            pieces[i].A0 = starts[i];
            pieces[i].A1 = ends[i];
            if (pieces[i].Length < 1f)
            {
                pieces.RemoveAt(i);
            }
        }
    }

    private static float JoinedEnd(List<Piece> pieces, Piece piece, float end, float slack)
    {
        float best = end;
        float bestDistance = float.MaxValue;
        float reach = piece.Thickness * 0.5f + slack;
        foreach (Piece other in pieces)
        {
            if (other.Horizontal == piece.Horizontal)
            {
                continue;
            }

            float distance = Mathf.Abs(end - other.Cross);
            if (distance > other.Thickness * 0.5f + slack || distance >= bestDistance)
            {
                continue;
            }

            if (piece.Cross < other.A0 - reach || piece.Cross > other.A1 + reach)
            {
                continue;
            }

            best = other.Cross;
            bestDistance = distance;
        }

        return best;
    }

    // Dark pixels (after opening) that no recognised wall covers. Each wall is grown by half its thickness at the
    // ends so the outer quarter of a corner square counts as covered.
    private static void CountUnrecognized(bool[] opened, int width, int height, List<Piece> pieces, out int darkPixels, out int unrecognizedPixels)
    {
        var covered = new bool[opened.Length];
        foreach (Piece piece in pieces)
        {
            float half = piece.Thickness * 0.5f;
            float a0 = piece.A0 - half - 1f;
            float a1 = piece.A1 + half + 1f;
            float c0 = piece.Cross - half - 1f;
            float c1 = piece.Cross + half + 1f;
            float x0 = piece.Horizontal ? a0 : c0;
            float x1 = piece.Horizontal ? a1 : c1;
            float y0 = piece.Horizontal ? c0 : a0;
            float y1 = piece.Horizontal ? c1 : a1;
            int fromX = Mathf.Max(0, Mathf.FloorToInt(x0));
            int toX = Mathf.Min(width, Mathf.CeilToInt(x1));
            int fromY = Mathf.Max(0, Mathf.FloorToInt(y0));
            int toY = Mathf.Min(height, Mathf.CeilToInt(y1));
            for (int y = fromY; y < toY; y++)
            {
                for (int x = fromX; x < toX; x++)
                {
                    covered[y * width + x] = true;
                }
            }
        }

        darkPixels = 0;
        unrecognizedPixels = 0;
        for (int i = 0; i < opened.Length; i++)
        {
            if (!opened[i])
            {
                continue;
            }

            darkPixels++;
            if (!covered[i])
            {
                unrecognizedPixels++;
            }
        }
    }
}
