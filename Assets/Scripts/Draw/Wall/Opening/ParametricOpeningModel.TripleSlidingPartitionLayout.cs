using UnityEngine;

// Shared by the runtime layout and the S005 prefab generator so authored and resized parts line up.
// The profile key avoids "DOOR" and "WINDOW": those trigger name-based part sizes and material overrides
// that this mesh-sized layout does not use.
public static class TripleSlidingPartitionGeometry
{
    public const int PanelCount = 3;
    public const int MaxBarCount = 8;
    public const float Frame = 0.4f;
    public const float TrackHeight = 0.1f;
    public const float PanelBottomGap = 0.05f;
    public const float Overlap = 0.5f;
    public const float Stile = 0.35f;
    public const float RailTop = 0.35f;
    public const float RailBottom = 0.6f;
    public const float GlassDepth = 0.04f;
    public const float BarHeight = 0.12f;
    public const float LitePitch = 3f;
    public const float PanelDepthRatio = 0.7f;
    public const float BarDepthRatio = 0.6f;

    public static float InnerWidth(float width)
    {
        return Mathf.Max(0f, width - Frame * 2f);
    }

    // Closed state: equal panels that cover the opening with a fixed overlap between neighbours.
    public static float ResolvePanelWidth(float width)
    {
        return (InnerWidth(width) + Overlap * (PanelCount - 1)) / PanelCount;
    }

    public static float PanelCenterX(float width, int index)
    {
        float panelWidth = ResolvePanelWidth(width);
        return -InnerWidth(width) * 0.5f + index * (panelWidth - Overlap) + panelWidth * 0.5f;
    }

    // Each panel runs on its own track; the left panel is on the front (-Z) track.
    public static float TrackPitch(float depth)
    {
        return depth / PanelCount;
    }

    public static float PanelDepth(float depth)
    {
        return TrackPitch(depth) * PanelDepthRatio;
    }

    public static float PanelCenterZ(float depth, int index)
    {
        return -depth * 0.5f + TrackPitch(depth) * (index + 0.5f);
    }

    public static float PanelBottomY(float height)
    {
        return -height * 0.5f + TrackHeight + PanelBottomGap;
    }

    public static float PanelTopY(float height)
    {
        return height * 0.5f - Frame;
    }

    public static float GlassBottomY(float height)
    {
        return PanelBottomY(height) + RailBottom;
    }

    public static float GlassTopY(float height)
    {
        return PanelTopY(height) - RailTop;
    }

    public static float GlassHeight(float height)
    {
        return Mathf.Max(0f, GlassTopY(height) - GlassBottomY(height));
    }

    // Lites stay close to LitePitch tall, so a taller door gets more bars instead of taller lites.
    public static int ResolveBarCount(float height)
    {
        int lites = Mathf.Max(1, Mathf.FloorToInt(GlassHeight(height) / LitePitch + 0.5f));
        return Mathf.Clamp(lites - 1, 0, MaxBarCount);
    }

    // Bars split the glass into equal lites.
    public static float BarY(float height, int index, int barCount)
    {
        return GlassBottomY(height) + GlassHeight(height) * (index + 1) / (barCount + 1);
    }

    public static string PartName(bool stretch, int panel, string suffix)
    {
        return $"{(stretch ? "Stretch_" : "Fixed_")}TriplePanel{panel + 1}_{suffix}";
    }

    public static string BarName(int panel, int index)
    {
        return PartName(true, panel, $"Bar_{index + 1:00}");
    }
}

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
