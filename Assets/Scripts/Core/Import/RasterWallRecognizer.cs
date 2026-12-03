using System.Collections.Generic;
using UnityEngine;

// Recognises walls in a raster floor plan whose walls are drawn as filled dark bands (the LH plan style): dark pixels
// are kept, anything thinner than a wall is opened away, the rest is split into horizontal and vertical bands, and
// each band becomes a centre line with its thickness. Ends are then joined: where the thickness steps the pieces
// share one centre line, L corners meet at the centre-line crossing and T stems stop on their host's centre line (the host is not split, as in ViewerWallJoinRules).
// Light gaps bridged on the way, and those a free end is carried across to the next wall, are reported as openings.
// Everything is in image pixels with (0,0) at the top left; slanted walls are not recognised and show up in the
// unrecognised share instead.
public static partial class RasterWallRecognizer
{
    public static RasterWallRecognitionResult Recognize(byte[] gray, int width, int height, RasterWallRecognitionSettings settings)
    {
        var result = new RasterWallRecognitionResult();
        if (gray == null || settings == null || width <= 0 || height <= 0 || gray.Length < width * height)
        {
            return result;
        }

        int minThickness = Mathf.Max(1, settings.minThicknessPx);
        int maxThickness = Mathf.Max(minThickness, settings.maxThicknessPx);
        bool[] dark = Binarize(gray, width * height, settings.darkThreshold);
        bool[] opened = Open(dark, width, height, minThickness);
        byte[] bands = ClassifyBands(opened, width, height, maxThickness);

        var pieces = new List<Piece>();
        TraceBands(bands, width, height, true, settings.minLengthPx, pieces);
        TraceBands(bands, width, height, false, settings.minLengthPx, pieces);

        float joinSlack = Mathf.Max(3f, minThickness);
        float maxGap = settings.bridgeGaps ? settings.maxGapPx : 0f;
        MergeCollinear(pieces, opened, width, height, maxThickness, joinSlack, maxGap);
        AlignSteps(pieces, joinSlack);
        MergeCollinear(pieces, opened, width, height, maxThickness, joinSlack, maxGap);
        JoinEnds(pieces, joinSlack);
        CloseEndGaps(pieces, opened, width, height, joinSlack, settings.maxEndGapPx);

        foreach (Piece piece in pieces)
        {
            result.Segments.Add(piece.ToSegment());
        }

        FindOpenings(gray, width, height, pieces, settings.minOpeningPx, result);
        CountUnrecognized(opened, width, height, pieces, out result.DarkPixels, out result.UnrecognizedPixels);
        return result;
    }
}

// Recognition settings in image pixels.
public sealed class RasterWallRecognitionSettings
{
    // Luminance at or below this counts as wall ink.
    public int darkThreshold = 50;
    // Dark shapes thinner than this (text, dimension lines, window frames) are removed.
    public int minThicknessPx = 4;
    // Dark bands thicker than this are not walls (filled blocks, shafts).
    public int maxThicknessPx = 60;
    public float minLengthPx = 10f;
    // Joins collinear walls of the same thickness across a gap (a door or window opening) up to maxGapPx wide.
    public bool bridgeGaps = true;
    public float maxGapPx = 300f;
    // Bridged gaps at least this wide are reported as openings (doors and windows).
    public float minOpeningPx = 20f;
    // A free wall end is carried across a light gap up to this wide to the perpendicular wall ahead, and the gap
    // reported as an opening (a door beside a corner); 0 leaves free ends as they are.
    public float maxEndGapPx;
}

public readonly struct RasterWallSegment
{
    public RasterWallSegment(Vector2 start, Vector2 end, float thicknessPx)
    {
        Start = start;
        End = end;
        ThicknessPx = thicknessPx;
    }

    public Vector2 Start { get; }
    public Vector2 End { get; }
    public float ThicknessPx { get; }
}

public sealed class RasterWallRecognitionResult
{
    public readonly List<RasterWallSegment> Segments = new List<RasterWallSegment>();
    public readonly List<RasterWallOpening> Openings = new List<RasterWallOpening>();
    // Dark pixels left after thin shapes are removed, and how many of them no recognised wall covers.
    public int DarkPixels;
    public int UnrecognizedPixels;

    public float UnrecognizedShare => DarkPixels > 0 ? (float)UnrecognizedPixels / DarkPixels : 0f;
}
