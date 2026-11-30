using System.Collections.Generic;
using UnityEngine;

// Part placements for the triple sliding partition (target size: x width, y height, z depth).
public static class TripleSlidingPartitionOpeningLayout
{
    public static void Build(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float frame = TripleSlidingPartitionGeometry.Frame;
        const float trackHeight = TripleSlidingPartitionGeometry.TrackHeight;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, TripleSlidingPartitionGeometry.InnerWidth(width));

        ParametricPartPlacement.Add(output, "Fixed_TripleFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ParametricPartPlacement.Add(output, "Fixed_TripleFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ParametricPartPlacement.Add(output, "Stretch_TripleFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, depth));
        ParametricPartPlacement.Add(output, "Stretch_TripleTrack_Bottom", new Vector3(0f, -halfHeight + trackHeight * 0.5f, 0f), new Vector3(innerWidth, trackHeight, depth));

        int barCount = TripleSlidingPartitionGeometry.ResolveBarCount(height);
        for (int panel = 0; panel < TripleSlidingPartitionGeometry.PanelCount; panel++)
        {
            BuildPanel(panel, width, height, depth, barCount, minimumSize, output);
        }
    }

    private static void BuildPanel(int panel, float width, float height, float depth, int barCount, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float stile = TripleSlidingPartitionGeometry.Stile;
        const float railTop = TripleSlidingPartitionGeometry.RailTop;
        const float railBottom = TripleSlidingPartitionGeometry.RailBottom;

        float panelWidth = Mathf.Max(minimumSize, TripleSlidingPartitionGeometry.ResolvePanelWidth(width));
        float panelDepth = Mathf.Max(minimumSize, TripleSlidingPartitionGeometry.PanelDepth(depth));
        float panelX = TripleSlidingPartitionGeometry.PanelCenterX(width, panel);
        float panelZ = TripleSlidingPartitionGeometry.PanelCenterZ(depth, panel);
        float panelBottom = TripleSlidingPartitionGeometry.PanelBottomY(height);
        float panelTop = TripleSlidingPartitionGeometry.PanelTopY(height);
        float panelHeight = Mathf.Max(minimumSize, panelTop - panelBottom);
        float panelY = (panelTop + panelBottom) * 0.5f;
        float glassWidth = Mathf.Max(minimumSize, panelWidth - stile * 2f);
        float glassHeight = Mathf.Max(minimumSize, TripleSlidingPartitionGeometry.GlassHeight(height));
        float glassY = (TripleSlidingPartitionGeometry.GlassTopY(height) + TripleSlidingPartitionGeometry.GlassBottomY(height)) * 0.5f;
        float glassDepth = Mathf.Min(TripleSlidingPartitionGeometry.GlassDepth, panelDepth);
        Vector3 stileSize = new Vector3(stile, panelHeight, panelDepth);

        ParametricPartPlacement.Add(output, TripleSlidingPartitionGeometry.PartName(false, panel, "StileLeft"), new Vector3(panelX - panelWidth * 0.5f + stile * 0.5f, panelY, panelZ), stileSize);
        ParametricPartPlacement.Add(output, TripleSlidingPartitionGeometry.PartName(false, panel, "StileRight"), new Vector3(panelX + panelWidth * 0.5f - stile * 0.5f, panelY, panelZ), stileSize);
        ParametricPartPlacement.Add(output, TripleSlidingPartitionGeometry.PartName(true, panel, "RailTop"), new Vector3(panelX, panelTop - railTop * 0.5f, panelZ), new Vector3(glassWidth, railTop, panelDepth));
        ParametricPartPlacement.Add(output, TripleSlidingPartitionGeometry.PartName(true, panel, "RailBottom"), new Vector3(panelX, panelBottom + railBottom * 0.5f, panelZ), new Vector3(glassWidth, railBottom, panelDepth));
        ParametricPartPlacement.Add(output, TripleSlidingPartitionGeometry.PartName(true, panel, "Glass"), new Vector3(panelX, glassY, panelZ), new Vector3(glassWidth, glassHeight, glassDepth));

        Vector3 barSize = new Vector3(glassWidth, TripleSlidingPartitionGeometry.BarHeight, panelDepth * TripleSlidingPartitionGeometry.BarDepthRatio);
        for (int i = 0; i < TripleSlidingPartitionGeometry.MaxBarCount; i++)
        {
            ParametricPartPlacement.AddWithVisibility(
                output,
                TripleSlidingPartitionGeometry.BarName(panel, i),
                i < barCount,
                new Vector3(panelX, TripleSlidingPartitionGeometry.BarY(height, i, barCount), panelZ),
                barSize,
                rotation: ParametricPartRotation.Identity);
        }
    }
}
