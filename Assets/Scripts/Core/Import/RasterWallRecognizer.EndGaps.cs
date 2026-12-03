using System.Collections.Generic;
using UnityEngine;

public static partial class RasterWallRecognizer
{
    // A wall end that stops short of everything (a door beside a corner: LH plans leave the door gap between the
    // wall end and the crossing wall) is carried on to the first perpendicular wall ahead when that wall is at most
    // maxEndGap away and the gap is light; the stretch it crosses becomes one of the wall's gaps, so it is reported
    // as an opening like a bridged gap. Ends are taken one at a time, so an end another wall now reaches stays.
    private static void CloseEndGaps(List<Piece> pieces, bool[] opened, int width, int height, float slack, float maxEndGap)
    {
        if (maxEndGap <= 0f)
        {
            return;
        }

        for (int i = 0; i < pieces.Count; i++)
        {
            Piece piece = pieces[i];
            for (int side = 0; side < 2; side++)
            {
                bool atEnd = side == 1;
                float end = atEnd ? piece.A1 : piece.A0;
                if (!IsFreeEnd(pieces, piece, end, slack)
                    || !TryFindWallAhead(pieces, piece, end, atEnd, slack, maxEndGap, out Piece target))
                {
                    continue;
                }

                float face = atEnd ? target.Cross - target.Thickness * 0.5f : target.Cross + target.Thickness * 0.5f;
                float from = atEnd ? end : face;
                float to = atEnd ? face : end;
                if (to - from < 1f || DarkShare(opened, width, height, piece, from, to) >= 0.5f)
                {
                    continue;
                }

                piece.Gaps.Add(new Gap(from, to, true));
                if (atEnd)
                {
                    piece.A1 = target.Cross;
                }
                else
                {
                    piece.A0 = target.Cross;
                }

                // When the wall ahead stops just short of this line, its end comes onto it as an L corner.
                target.A0 = Mathf.Min(target.A0, piece.Cross);
                target.A1 = Mathf.Max(target.A1, piece.Cross);
            }
        }
    }

    // Whether no other wall's band (grown by slack) holds the end point.
    private static bool IsFreeEnd(List<Piece> pieces, Piece piece, float end, float slack)
    {
        float x = piece.Horizontal ? end : piece.Cross;
        float y = piece.Horizontal ? piece.Cross : end;
        foreach (Piece other in pieces)
        {
            if (other == piece)
            {
                continue;
            }

            float half = other.Thickness * 0.5f + slack;
            float along = other.Horizontal ? x : y;
            float cross = other.Horizontal ? y : x;
            if (along >= other.A0 - slack && along <= other.A1 + slack && Mathf.Abs(cross - other.Cross) <= half)
            {
                return false;
            }
        }

        return true;
    }

    // The nearest perpendicular wall the end runs into within maxEndGap of its face; none when a wall along the same
    // line comes first.
    private static bool TryFindWallAhead(List<Piece> pieces, Piece piece, float end, bool forward, float slack, float maxEndGap, out Piece target)
    {
        target = null;
        float best = float.MaxValue;
        float half = piece.Thickness * 0.5f;
        foreach (Piece other in pieces)
        {
            if (other == piece)
            {
                continue;
            }

            float distance;
            if (other.Horizontal == piece.Horizontal)
            {
                if (Mathf.Abs(other.Cross - piece.Cross) > (other.Thickness + piece.Thickness) * 0.5f)
                {
                    continue;
                }

                distance = forward ? other.A0 - end : end - other.A1;
            }
            else
            {
                if (piece.Cross < other.A0 - half - slack || piece.Cross > other.A1 + half + slack)
                {
                    continue;
                }

                distance = (forward ? other.Cross - end : end - other.Cross) - other.Thickness * 0.5f;
            }

            if (distance < 0f || distance > maxEndGap || distance >= best)
            {
                continue;
            }

            best = distance;
            target = other.Horizontal == piece.Horizontal ? null : other;
        }

        return target != null;
    }
}
