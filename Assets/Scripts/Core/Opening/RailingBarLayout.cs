using System.Collections.Generic;
using UnityEngine;

// Railing vertical bars keep a constant pitch for any railing length.
// The leftover length is split evenly between both ends, so each end gap is in (pitch / 2, pitch].
public static class RailingBarLayout
{
    private const float CountTolerance = 0.0001f;

    public static int ResolveBarCount(float span, float pitch)
    {
        if (span <= 0f || pitch <= 0f)
        {
            return 0;
        }

        return Mathf.Max(0, Mathf.CeilToInt(span / pitch - CountTolerance) - 1);
    }

    public static float ResolveEndGap(float span, float pitch, int barCount)
    {
        if (barCount <= 0)
        {
            return span;
        }

        return (span - (barCount - 1) * pitch) * 0.5f;
    }

    // A configured pitch wins; otherwise the average spacing of the authored bars, sorted by x. 0 when unknown.
    public static float ResolvePitch(float configuredPitch, IReadOnlyList<ParametricPartSnapshot> sortedBars, float minimumSize)
    {
        if (configuredPitch > minimumSize)
        {
            return configuredPitch;
        }

        float total = 0f;
        int count = 0;
        for (int i = 1; i < sortedBars.Count; i++)
        {
            float spacing = Mathf.Abs(sortedBars[i].localPosition.x - sortedBars[i - 1].localPosition.x);
            if (spacing > minimumSize)
            {
                total += spacing;
                count++;
            }
        }

        return count > 0 ? total / count : 0f;
    }

    // The railing spans between the left and right posts, which stay anchored to the opening edges. Without posts
    // it spans the full opening width; with several, the last matching part wins.
    public static void ResolveBounds(
        IReadOnlyList<ParametricPartSnapshot> parts,
        float referenceHalf,
        float targetHalf,
        out float left,
        out float right)
    {
        left = -targetHalf;
        right = targetHalf;
        for (int i = 0; i < parts.Count; i++)
        {
            string partName = parts[i].name;
            if (partName.Contains("Railing_Left_Post"))
            {
                left = -targetHalf + (parts[i].localPosition.x + referenceHalf);
            }
            else if (partName.Contains("Railing_Right_Post"))
            {
                right = targetHalf - (referenceHalf - parts[i].localPosition.x);
            }
        }
    }

    public static float ResolveBarX(float left, float endGap, float pitch, int index)
    {
        return left + endGap + pitch * index;
    }
}
