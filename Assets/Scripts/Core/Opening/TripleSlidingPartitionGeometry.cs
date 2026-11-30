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
