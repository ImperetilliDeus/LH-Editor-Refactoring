using System.Collections.Generic;
using UnityEngine;

public static partial class RasterWallRecognizer
{
    // FrameContrast at or above which a wide inside gap counts as a balcony window: LH plans draw a window as frame
    // lines running along the wall inside the band, while a passage shows the plain floor.
    public const float WindowFrameContrast = 40f;
    // Inside gaps up to this wide are doors (LH doors are 700 to 1200 mm; double doors stay under 1.5 m).
    public const float MaxDoorWidthMm = 1500f;
    // SideInk outside an outside wall's end gap at or above which a door leaf swings out there: an entrance door.
    public const float EntranceLeafInk = 0.01f;
    // Pixels darker than this count as drawn for SideInk.
    private const int InkLuminance = 225;
    // SideInk leaves out this share of the square next to the wall face, where window sills and frames are drawn.
    private const float SideInkSkip = 0.3f;

    // Every light gap a wall was bridged across, at least minOpeningPx wide, as an opening on that wall, in wall
    // order and along each wall.
    private static void FindOpenings(byte[] gray, int width, int height, List<Piece> pieces, float minOpening, RasterWallRecognitionResult result)
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            Piece piece = pieces[i];
            piece.Gaps.Sort((a, b) => a.From.CompareTo(b.From));
            foreach (Gap gap in piece.Gaps)
            {
                float from = Mathf.Max(gap.From, piece.A0);
                float to = Mathf.Min(gap.To, piece.A1);
                if (to - from < Mathf.Max(1f, minOpening))
                {
                    continue;
                }

                float contrast = FrameContrast(gray, width, height, piece, from, to);
                float inkBefore = SideInk(gray, width, height, piece, from, to, false);
                float inkAfter = SideInk(gray, width, height, piece, from, to, true);
                Vector2 start = piece.Horizontal ? new Vector2(from, piece.Cross) : new Vector2(piece.Cross, from);
                Vector2 end = piece.Horizontal ? new Vector2(to, piece.Cross) : new Vector2(piece.Cross, to);
                result.Openings.Add(new RasterWallOpening(i, start, end, gap.AtWallEnd, contrast, inkBefore, inkAfter));
            }
        }
    }

    // The spread between the darkest and lightest lines running along the gap inside the wall band (mean
    // luminance per line). Window frames drawn in the band make it large; plain floor keeps it small. A few pixels
    // at the gap ends and band edges are left out so the wall ends and anti-aliasing do not count.
    private static float FrameContrast(byte[] gray, int width, int height, Piece piece, float from, float to)
    {
        float half = piece.Thickness * 0.5f;
        int a0 = Mathf.Max(0, Mathf.CeilToInt(from) + 2);
        int a1 = Mathf.Min(piece.Horizontal ? width : height, Mathf.FloorToInt(to) - 2);
        int c0 = Mathf.Max(0, Mathf.CeilToInt(piece.Cross - half) + 1);
        int c1 = Mathf.Min(piece.Horizontal ? height : width, Mathf.FloorToInt(piece.Cross + half) - 1);
        if (a1 - a0 < 1 || c1 - c0 < 1)
        {
            return 0f;
        }

        float darkest = float.MaxValue;
        float lightest = float.MinValue;
        for (int cross = c0; cross < c1; cross++)
        {
            long sum = 0;
            for (int along = a0; along < a1; along++)
            {
                sum += gray[Index(along, cross, width, piece.Horizontal)];
            }

            float mean = (float)sum / (a1 - a0);
            darkest = Mathf.Min(darkest, mean);
            lightest = Mathf.Max(lightest, mean);
        }

        return lightest - darkest;
    }

    // The share of drawn (not white) pixels in the square beside the gap, as wide as the gap, on the side of smaller
    // (after: larger) cross coordinates past the wall face, leaving out the strip next to the face. A door leaf drawn
    // swinging out reaches into it; outside a window the paper is blank past the sill.
    private static float SideInk(byte[] gray, int width, int height, Piece piece, float from, float to, bool after)
    {
        float half = piece.Thickness * 0.5f;
        float size = to - from;
        int a0 = Mathf.Max(0, Mathf.CeilToInt(from));
        int a1 = Mathf.Min(piece.Horizontal ? width : height, Mathf.FloorToInt(to));
        int crossLimit = piece.Horizontal ? height : width;
        float skip = size * SideInkSkip;
        int c0 = after ? Mathf.CeilToInt(piece.Cross + half + skip) : Mathf.CeilToInt(piece.Cross - half - size);
        int c1 = after ? Mathf.FloorToInt(piece.Cross + half + size) : Mathf.FloorToInt(piece.Cross - half - skip);
        c0 = Mathf.Max(0, c0);
        c1 = Mathf.Min(crossLimit, c1);
        if (a1 <= a0 || c1 <= c0)
        {
            return 0f;
        }

        int ink = 0;
        for (int cross = c0; cross < c1; cross++)
        {
            for (int along = a0; along < a1; along++)
            {
                if (gray[Index(along, cross, width, piece.Horizontal)] < InkLuminance)
                {
                    ink++;
                }
            }
        }

        return (float)ink / ((a1 - a0) * (c1 - c0));
    }

    // What a recognised gap becomes. A gap in an outside wall is a window, except a door-wide gap at a wall end with a
    // leaf drawn outside (outsideInk, the SideInk on the outer side), which is the entrance door. Inside, a gap up to
    // MaxDoorWidthMm is a door; a wider one is a floor-to-ceiling balcony window when frame lines show in it (LH plans
    // put one between the living room and the balcony) and otherwise an open passage, which gets nothing.
    public static RasterOpeningKind ClassifyOpening(bool exterior, bool atWallEnd, float outsideInk, float widthMm, float frameContrast)
    {
        if (exterior)
        {
            return atWallEnd && widthMm <= MaxDoorWidthMm && outsideInk >= EntranceLeafInk
                ? RasterOpeningKind.EntranceDoor
                : RasterOpeningKind.Window;
        }

        if (widthMm <= MaxDoorWidthMm)
        {
            return RasterOpeningKind.Door;
        }

        return frameContrast >= WindowFrameContrast ? RasterOpeningKind.BalconyWindow : RasterOpeningKind.None;
    }
}

public enum RasterOpeningKind
{
    None,
    Door,
    EntranceDoor,
    Window,
    BalconyWindow,
}

// A light gap a recognised wall was bridged across, or carried over at a free end (AtWallEnd): Start and End lie on
// the wall's centre line (image pixels, in the order of the wall's start and end), with the FrameContrast of the
// picture inside it and the SideInk on its two sides.
public readonly struct RasterWallOpening
{
    public RasterWallOpening(int wallIndex, Vector2 start, Vector2 end, bool atWallEnd, float frameContrast, float inkBefore, float inkAfter)
    {
        AtWallEnd = atWallEnd;
        InkBefore = inkBefore;
        InkAfter = inkAfter;
        WallIndex = wallIndex;
        Start = start;
        End = end;
        FrameContrast = frameContrast;
    }

    // Index into RasterWallRecognitionResult.Segments.
    public int WallIndex { get; }
    public Vector2 Start { get; }
    public Vector2 End { get; }
    public bool AtWallEnd { get; }
    public float FrameContrast { get; }
    // SideInk on the side of smaller and of larger cross coordinates (y for a horizontal wall, x for a vertical one).
    public float InkBefore { get; }
    public float InkAfter { get; }
    public float WidthPx => (End - Start).magnitude;
}
