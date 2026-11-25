using UnityEngine;

// Shared by the runtime layout and the S004 prefab generator so authored and resized parts line up.
public static class ElevationSplitWindowGeometry
{
    public const float Frame = 0.6f;
    public const float MaxFrameDepth = 0.9f;
    public const float Mullion = 0.5f;
    public const float Transom = 0.5f;
    public const float GlassDepth = 0.06f;
    public const float SidePaneWidth = 6.5f;
    public const float ThreeColumnMinWidth = 24f;
    public const float TransomHeightFromBottom = 11f;
    public const float MinimumPaneHeight = 1f;
    public const int MaxColumnCount = 3;
    public const string UpperGlassPrefix = "Stretch_ElevGlass_Upper_";
    public const string LowerGlassPrefix = "Stretch_ElevGlass_Lower_";
    public const string MullionPrefix = "Fixed_ElevMullion_";

    private const float WidthTolerance = 0.0001f;

    public static int ResolveColumnCount(float width)
    {
        return width >= ThreeColumnMinWidth - WidthTolerance ? 3 : 2;
    }

    public static float ResolveFrameDepth(float depth)
    {
        return Mathf.Min(Mathf.Max(0f, depth), MaxFrameDepth);
    }

    // Three columns keep fixed-width side panes and let the center pane absorb the rest; two columns split evenly.
    public static int ResolveColumns(float width, out float[] paneCenterX, out float[] paneWidth, out float[] mullionCenterX)
    {
        int count = ResolveColumnCount(width);
        float innerWidth = Mathf.Max(0f, width - Frame * 2f);
        paneCenterX = new float[count];
        paneWidth = new float[count];
        mullionCenterX = new float[count - 1];

        if (count == 3)
        {
            paneWidth[0] = SidePaneWidth;
            paneWidth[1] = Mathf.Max(0f, innerWidth - Mullion * 2f - SidePaneWidth * 2f);
            paneWidth[2] = SidePaneWidth;
        }
        else
        {
            float evenWidth = Mathf.Max(0f, (innerWidth - Mullion) * 0.5f);
            paneWidth[0] = evenWidth;
            paneWidth[1] = evenWidth;
        }

        float x = -innerWidth * 0.5f;
        for (int i = 0; i < count; i++)
        {
            paneCenterX[i] = x + paneWidth[i] * 0.5f;
            x += paneWidth[i];
            if (i < count - 1)
            {
                mullionCenterX[i] = x + Mullion * 0.5f;
                x += Mullion;
            }
        }

        return count;
    }

    // Transom center in root space (origin at the window center); it stays a fixed distance above the window bottom.
    public static float TransomCenterY(float height)
    {
        float halfHeight = height * 0.5f;
        float min = -halfHeight + Frame + MinimumPaneHeight + Transom * 0.5f;
        float max = halfHeight - Frame - MinimumPaneHeight - Transom * 0.5f;
        if (max < min)
        {
            return 0f;
        }

        return Mathf.Clamp(-halfHeight + TransomHeightFromBottom, min, max);
    }

    public static string PartName(string prefix, int index)
    {
        return $"{prefix}{index + 1:00}";
    }
}

public sealed partial class ParametricOpeningModel
{
    private void ApplyElevationSplitWindowLayout(Vector3 targetSize)
    {
        const float frame = ElevationSplitWindowGeometry.Frame;
        const float transom = ElevationSplitWindowGeometry.Transom;
        const float glassDepth = ElevationSplitWindowGeometry.GlassDepth;

        float width = targetSize.x;
        float height = targetSize.y;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float frameDepth = Mathf.Max(MinimumSize, ElevationSplitWindowGeometry.ResolveFrameDepth(targetSize.z));
        float innerWidth = Mathf.Max(MinimumSize, width - frame * 2f);
        float innerHeight = Mathf.Max(MinimumSize, height - frame * 2f);
        float transomY = ElevationSplitWindowGeometry.TransomCenterY(height);
        float lowerBottom = -halfHeight + frame;
        float lowerTop = transomY - transom * 0.5f;
        float upperBottom = transomY + transom * 0.5f;
        float upperTop = halfHeight - frame;
        int columnCount = ElevationSplitWindowGeometry.ResolveColumns(width, out float[] paneCenterX, out float[] paneWidth, out float[] mullionCenterX);

        ApplyKnownPart("Fixed_ElevFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ApplyKnownPart("Fixed_ElevFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, frameDepth));
        ApplyKnownPart("Stretch_ElevFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ApplyKnownPart("Stretch_ElevFrame_Bottom", new Vector3(0f, -halfHeight + frame * 0.5f, 0f), new Vector3(width, frame, frameDepth));
        ApplyKnownPart("Stretch_ElevTransom", new Vector3(0f, transomY, 0f), new Vector3(innerWidth, transom, frameDepth));

        for (int i = 0; i < ElevationSplitWindowGeometry.MaxColumnCount - 1; i++)
        {
            bool active = i < columnCount - 1;
            Vector3 position = active ? new Vector3(mullionCenterX[i], 0f, 0f) : Vector3.zero;
            ApplyElevationSplitPart(
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.MullionPrefix, i),
                active,
                position,
                new Vector3(ElevationSplitWindowGeometry.Mullion, innerHeight, frameDepth));
        }

        for (int i = 0; i < ElevationSplitWindowGeometry.MaxColumnCount; i++)
        {
            bool active = i < columnCount;
            float x = active ? paneCenterX[i] : 0f;
            float glassWidth = active ? Mathf.Max(MinimumSize, paneWidth[i]) : MinimumSize;
            ApplyElevationSplitPart(
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.UpperGlassPrefix, i),
                active,
                new Vector3(x, (upperBottom + upperTop) * 0.5f, 0f),
                new Vector3(glassWidth, Mathf.Max(MinimumSize, upperTop - upperBottom), glassDepth));
            ApplyElevationSplitPart(
                ElevationSplitWindowGeometry.PartName(ElevationSplitWindowGeometry.LowerGlassPrefix, i),
                active,
                new Vector3(x, (lowerBottom + lowerTop) * 0.5f, 0f),
                new Vector3(glassWidth, Mathf.Max(MinimumSize, lowerTop - lowerBottom), glassDepth));
        }
    }

    private void ApplyElevationSplitPart(string partName, bool active, Vector3 localPosition, Vector3 localSize)
    {
        PartState part = FindPart(partName);
        if (part == null || part.Transform == null)
        {
            return;
        }

        part.Transform.gameObject.SetActive(active);
        if (active)
        {
            ApplyKnownPart(partName, localPosition, localSize);
        }
    }
}
