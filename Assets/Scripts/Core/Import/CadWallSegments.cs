using System.Collections.Generic;
using UnityEngine;

public static class CadWallSegments
{
    // Moves the segments so the centre of their XZ bounds lands on (offset.x, offset.z). Heights are kept.
    public static void CenterAtOrigin(List<CadWallSegment> segments, float drawingPlaneY, Vector3 importOffset)
    {
        if (segments == null || segments.Count == 0)
        {
            return;
        }

        Vector3 min = segments[0].Start;
        Vector3 max = segments[0].Start;
        ExpandBounds(segments[0].End, ref min, ref max);

        for (int i = 1; i < segments.Count; i++)
        {
            ExpandBounds(segments[i].Start, ref min, ref max);
            ExpandBounds(segments[i].End, ref min, ref max);
        }

        Vector3 currentCenter = new Vector3((min.x + max.x) * 0.5f, drawingPlaneY, (min.z + max.z) * 0.5f);
        Vector3 targetCenter = new Vector3(importOffset.x, drawingPlaneY, importOffset.z);
        Vector3 recenterOffset = currentCenter - targetCenter;
        if (Mathf.Abs(recenterOffset.x) <= 0.000001f && Mathf.Abs(recenterOffset.z) <= 0.000001f)
        {
            return;
        }

        for (int i = 0; i < segments.Count; i++)
        {
            CadWallSegment segment = segments[i];
            segments[i] = new CadWallSegment(
                segment.Start - recenterOffset,
                segment.End - recenterOffset,
                segment.LayerName,
                segment.SourceType);
        }
    }

    private static void ExpandBounds(Vector3 point, ref Vector3 min, ref Vector3 max)
    {
        min = Vector3.Min(min, point);
        max = Vector3.Max(max, point);
    }
}
