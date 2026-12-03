using System.Collections.Generic;
using UnityEngine;

public static partial class RasterWallRecognizer
{
    // How far, in pixels, a band's edges may wander (anti-aliasing, JPEG noise) and still be the same wall.
    private const float EdgeTolerance = 2f;

    // An axis-aligned wall: Along runs from A0 to A1, Cross is the centre line's other coordinate, all in pixel edges.
    private sealed class Piece
    {
        public bool Horizontal;
        public float Cross;
        public float Thickness;
        public float A0;
        public float A1;
        // Light gaps this wall was bridged across or carried over at an end (door or window openings).
        public readonly List<Gap> Gaps = new List<Gap>();

        public float Length => A1 - A0;

        public RasterWallSegment ToSegment()
        {
            return Horizontal
                ? new RasterWallSegment(new Vector2(A0, Cross), new Vector2(A1, Cross), Thickness)
                : new RasterWallSegment(new Vector2(Cross, A0), new Vector2(Cross, A1), Thickness);
        }
    }

    // An along range of a piece that is an opening; AtWallEnd when a free end was carried across it.
    private readonly struct Gap
    {
        public Gap(float from, float to, bool atWallEnd)
        {
            From = from;
            To = to;
            AtWallEnd = atWallEnd;
        }

        public float From { get; }
        public float To { get; }
        public bool AtWallEnd { get; }
    }

    private sealed class OpenBand
    {
        public int Start;
        public int End;
        public double SumTop;
        public double SumBottom;
        public int Count;
        public bool Matched;

        public float Top => (float)(SumTop / Count);
        public float Bottom => (float)(SumBottom / Count);
    }

    // Walks along the bands one line at a time (columns for horizontal walls, rows for vertical ones). Each run of
    // band pixels across the line continues the open band whose average edges it matches, so a step in thickness or
    // a drift (a slanted wall) starts a new band instead of bending this one.
    private static void TraceBands(byte[] bands, int width, int height, bool horizontal, float minLength, List<Piece> pieces)
    {
        byte wanted = horizontal ? HorizontalBand : VerticalBand;
        int alongCount = horizontal ? width : height;
        int crossCount = horizontal ? height : width;
        var open = new List<OpenBand>();
        var next = new List<OpenBand>();

        for (int along = 0; along <= alongCount; along++)
        {
            foreach (OpenBand band in open)
            {
                band.Matched = false;
            }

            next.Clear();
            int cross = 0;
            while (along < alongCount && cross < crossCount)
            {
                if (bands[Index(along, cross, width, horizontal)] != wanted)
                {
                    cross++;
                    continue;
                }

                int top = cross;
                while (cross < crossCount && bands[Index(along, cross, width, horizontal)] == wanted)
                {
                    cross++;
                }

                int bottom = cross;
                OpenBand continued = null;
                foreach (OpenBand band in open)
                {
                    if (!band.Matched
                        && Mathf.Abs(top - band.Top) <= EdgeTolerance
                        && Mathf.Abs(bottom - band.Bottom) <= EdgeTolerance)
                    {
                        continued = band;
                        break;
                    }
                }

                if (continued == null)
                {
                    continued = new OpenBand { Start = along };
                }

                continued.Matched = true;
                continued.End = along + 1;
                continued.SumTop += top;
                continued.SumBottom += bottom;
                continued.Count++;
                next.Add(continued);
            }

            foreach (OpenBand band in open)
            {
                if (!band.Matched)
                {
                    AddPiece(band, horizontal, minLength, pieces);
                }
            }

            open.Clear();
            open.AddRange(next);
        }
    }

    private static int Index(int along, int cross, int width, bool horizontal)
    {
        return horizontal ? cross * width + along : along * width + cross;
    }

    private static void AddPiece(OpenBand band, bool horizontal, float minLength, List<Piece> pieces)
    {
        float length = band.End - band.Start;
        if (length < minLength)
        {
            return;
        }

        float top = band.Top;
        float bottom = band.Bottom;
        pieces.Add(new Piece
        {
            Horizontal = horizontal,
            Cross = (top + bottom) * 0.5f,
            Thickness = bottom - top,
            A0 = band.Start,
            A1 = band.End,
        });
    }
}
