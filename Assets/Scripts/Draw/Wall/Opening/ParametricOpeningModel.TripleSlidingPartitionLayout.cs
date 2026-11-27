using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyTripleSlidingPartitionLayout(Vector3 targetSize)
    {
        const float frame = TripleSlidingPartitionGeometry.Frame;
        const float trackHeight = TripleSlidingPartitionGeometry.TrackHeight;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(MinimumSize, TripleSlidingPartitionGeometry.InnerWidth(width));

        ApplyKnownPart("Fixed_TripleFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ApplyKnownPart("Fixed_TripleFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ApplyKnownPart("Stretch_TripleFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, depth));
        ApplyKnownPart("Stretch_TripleTrack_Bottom", new Vector3(0f, -halfHeight + trackHeight * 0.5f, 0f), new Vector3(innerWidth, trackHeight, depth));

        int barCount = TripleSlidingPartitionGeometry.ResolveBarCount(height);
        for (int panel = 0; panel < TripleSlidingPartitionGeometry.PanelCount; panel++)
        {
            ApplyTripleSlidingPanel(panel, width, height, depth, barCount);
        }
    }

    private void ApplyTripleSlidingPanel(int panel, float width, float height, float depth, int barCount)
    {
        const float stile = TripleSlidingPartitionGeometry.Stile;
        const float railTop = TripleSlidingPartitionGeometry.RailTop;
        const float railBottom = TripleSlidingPartitionGeometry.RailBottom;

        float panelWidth = Mathf.Max(MinimumSize, TripleSlidingPartitionGeometry.ResolvePanelWidth(width));
        float panelDepth = Mathf.Max(MinimumSize, TripleSlidingPartitionGeometry.PanelDepth(depth));
        float panelX = TripleSlidingPartitionGeometry.PanelCenterX(width, panel);
        float panelZ = TripleSlidingPartitionGeometry.PanelCenterZ(depth, panel);
        float panelBottom = TripleSlidingPartitionGeometry.PanelBottomY(height);
        float panelTop = TripleSlidingPartitionGeometry.PanelTopY(height);
        float panelHeight = Mathf.Max(MinimumSize, panelTop - panelBottom);
        float panelY = (panelTop + panelBottom) * 0.5f;
        float glassWidth = Mathf.Max(MinimumSize, panelWidth - stile * 2f);
        float glassHeight = Mathf.Max(MinimumSize, TripleSlidingPartitionGeometry.GlassHeight(height));
        float glassY = (TripleSlidingPartitionGeometry.GlassTopY(height) + TripleSlidingPartitionGeometry.GlassBottomY(height)) * 0.5f;
        float glassDepth = Mathf.Min(TripleSlidingPartitionGeometry.GlassDepth, panelDepth);
        Vector3 stileSize = new Vector3(stile, panelHeight, panelDepth);

        ApplyKnownPart(TripleSlidingPartitionGeometry.PartName(false, panel, "StileLeft"), new Vector3(panelX - panelWidth * 0.5f + stile * 0.5f, panelY, panelZ), stileSize);
        ApplyKnownPart(TripleSlidingPartitionGeometry.PartName(false, panel, "StileRight"), new Vector3(panelX + panelWidth * 0.5f - stile * 0.5f, panelY, panelZ), stileSize);
        ApplyKnownPart(TripleSlidingPartitionGeometry.PartName(true, panel, "RailTop"), new Vector3(panelX, panelTop - railTop * 0.5f, panelZ), new Vector3(glassWidth, railTop, panelDepth));
        ApplyKnownPart(TripleSlidingPartitionGeometry.PartName(true, panel, "RailBottom"), new Vector3(panelX, panelBottom + railBottom * 0.5f, panelZ), new Vector3(glassWidth, railBottom, panelDepth));
        ApplyKnownPart(TripleSlidingPartitionGeometry.PartName(true, panel, "Glass"), new Vector3(panelX, glassY, panelZ), new Vector3(glassWidth, glassHeight, glassDepth));

        Vector3 barSize = new Vector3(glassWidth, TripleSlidingPartitionGeometry.BarHeight, panelDepth * TripleSlidingPartitionGeometry.BarDepthRatio);
        for (int i = 0; i < TripleSlidingPartitionGeometry.MaxBarCount; i++)
        {
            PartState part = FindPart(TripleSlidingPartitionGeometry.BarName(panel, i));
            if (part == null || part.Transform == null)
            {
                continue;
            }

            bool active = i < barCount;
            part.Transform.gameObject.SetActive(active);
            if (!active)
            {
                continue;
            }

            part.Transform.localPosition = new Vector3(panelX, TripleSlidingPartitionGeometry.BarY(height, i, barCount), panelZ);
            part.Transform.localScale = ResolveScaleForSize(part, barSize);
            part.Transform.localRotation = Quaternion.identity;
        }
    }
}
