using UnityEngine;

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
