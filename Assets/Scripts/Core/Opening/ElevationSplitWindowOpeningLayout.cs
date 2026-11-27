using System.Collections.Generic;
using UnityEngine;

// Part placements for the elevation split window (target size: x width, y height, z depth).
public static class ElevationSplitWindowOpeningLayout
{
    public static void Build(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float frame = ElevationSplitWindowGeometry.Frame;
        const float transom = ElevationSplitWindowGeometry.Transom;
        const float glassDepth = ElevationSplitWindowGeometry.GlassDepth;

        float width = targetSize.x;
        float height = targetSize.y;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float frameDepth = Mathf.Max(minimumSize, ElevationSplitWindowGeometry.ResolveFrameDepth(targetSize.z));
        float innerWidth = Mathf.Max(minimumSize, width - frame * 2f);
        float innerHeight = Mathf.Max(minimumSize, height - frame * 2f);
        float transomY = ElevationSplitWindowGeometry.TransomCenterY(height);
        float lowerBottom = -halfHeight + frame;
        float lowerTop = transomY - transom * 0.5f;
        float upperBottom = transomY + transom * 0.5f;
        float upperTop = halfHeight - frame;
        int columnCount = ElevationSplitWindowGeometry.ResolveColumns(width, out float[] paneCenterX, out float[] paneWidth, out float[] mullionCenterX);

        ParametricPartPlacement.Add(output, "Fixed_ElevFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ParametricPartPlacement.Add(output, "Fixed_ElevFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_ElevFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_ElevFrame_Bottom", new Vector3(0f, -halfHeight + frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_ElevTransom", new Vector3(0f, transomY, 0f), new Vector3(innerWidth, transom, frameDepth));

        for (int i = 0; i < ElevationSplitWindowGeometry.MaxColumnCount - 1; i++)
        {
            bool active = i < columnCount - 1;
            Vector3 position = active ? new Vector3(mullionCenterX[i], 0f, 0f) : Vector3.zero;
            ParametricPartPlacement.AddWithVisibility(
                output,
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.MullionPrefix, i),
                active,
                position,
                new Vector3(ElevationSplitWindowGeometry.Mullion, innerHeight, frameDepth));
        }

        for (int i = 0; i < ElevationSplitWindowGeometry.MaxColumnCount; i++)
        {
            bool active = i < columnCount;
            float x = active ? paneCenterX[i] : 0f;
            float glassWidth = active ? Mathf.Max(minimumSize, paneWidth[i]) : minimumSize;
            ParametricPartPlacement.AddWithVisibility(
                output,
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.UpperGlassPrefix, i),
                active,
                new Vector3(x, (upperBottom + upperTop) * 0.5f, 0f),
                new Vector3(glassWidth, Mathf.Max(minimumSize, upperTop - upperBottom), glassDepth));
            ParametricPartPlacement.AddWithVisibility(
                output,
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.LowerGlassPrefix, i),
                active,
                new Vector3(x, (lowerBottom + lowerTop) * 0.5f, 0f),
                new Vector3(glassWidth, Mathf.Max(minimumSize, lowerTop - lowerBottom), glassDepth));
        }
    }
}
