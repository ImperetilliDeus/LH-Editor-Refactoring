using UnityEngine;

// Resize math for parametric model parts. ScaleForSize turns a target size into a scale from the authored
// size; Resolve is the generic stretch used by profiles without their own layout (stretch flags, additive
// door stretch and per-axis anchors).
public static class ParametricPartStretch
{
    public static Vector3 ScaleForSize(ParametricPartSnapshot part, Vector3 localSize, float minimumSize)
    {
        return new Vector3(
            ResolveScaleAxis(part.localScale.x, part.size.x, localSize.x, minimumSize),
            ResolveScaleAxis(part.localScale.y, part.size.y, localSize.y, minimumSize),
            ResolveScaleAxis(part.localScale.z, part.size.z, localSize.z, minimumSize));
    }

    public static void Resolve(
        ParametricPartSnapshot part,
        Vector3 referenceSize,
        Vector3 targetSize,
        Vector3 ratio,
        float minimumSize,
        out Vector3 position,
        out Vector3 scale)
    {
        Vector3 nextScale = part.localScale;
        if (part.stretchX)
        {
            nextScale.x = ResolveStretchScale(part.localScale.x, part.size.x, referenceSize.x, targetSize.x, ratio.x, part.additiveStretchX, minimumSize);
        }

        if (part.stretchY)
        {
            nextScale.y = ResolveStretchScale(part.localScale.y, part.size.y, referenceSize.y, targetSize.y, ratio.y, part.additiveStretchY, minimumSize);
        }

        if (part.stretchZ)
        {
            nextScale.z = ResolveStretchScale(part.localScale.z, part.size.z, referenceSize.z, targetSize.z, ratio.z, part.additiveStretchZ, minimumSize);
        }

        Vector3 nextSize = ResolveNextSize(part, nextScale, minimumSize);
        Vector3 nextPosition = part.localPosition;
        nextPosition.x = ResolveAxisPosition(
            part.anchorX,
            part.localPosition.x,
            part.size.x,
            nextSize.x,
            referenceSize.x,
            targetSize.x,
            ratio.x,
            part.stretchX,
            true);
        nextPosition.y = ResolveAxisPosition(
            part.anchorY,
            part.localPosition.y,
            part.size.y,
            nextSize.y,
            referenceSize.y,
            targetSize.y,
            ratio.y,
            part.stretchY,
            false);
        nextPosition.z = ResolveAxisPosition(
            part.anchorZ,
            part.localPosition.z,
            part.size.z,
            nextSize.z,
            referenceSize.z,
            targetSize.z,
            ratio.z,
            part.stretchZ,
            false);

        position = nextPosition;
        scale = nextScale;
    }

    private static float ResolveScaleAxis(float originalScale, float originalSize, float targetSize, float minimumSize)
    {
        float safeOriginalSize = Mathf.Max(minimumSize, Mathf.Abs(originalSize));
        return originalScale * Mathf.Max(minimumSize, Mathf.Abs(targetSize)) / safeOriginalSize;
    }

    private static Vector3 ResolveNextSize(ParametricPartSnapshot part, Vector3 nextScale, float minimumSize)
    {
        return new Vector3(
            ResolveNextAxisSize(part.size.x, part.localScale.x, nextScale.x, minimumSize),
            ResolveNextAxisSize(part.size.y, part.localScale.y, nextScale.y, minimumSize),
            ResolveNextAxisSize(part.size.z, part.localScale.z, nextScale.z, minimumSize));
    }

    private static float ResolveNextAxisSize(float originalSize, float originalScale, float nextScale, float minimumSize)
    {
        float safeOriginalScale = Mathf.Max(minimumSize, Mathf.Abs(originalScale));
        return Mathf.Abs(originalSize) * Mathf.Abs(nextScale) / safeOriginalScale;
    }

    private static float ResolveStretchScale(
        float originalScale,
        float originalSize,
        float referenceSize,
        float targetSize,
        float ratio,
        bool useAdditiveStretch,
        float minimumSize)
    {
        if (!useAdditiveStretch)
        {
            return originalScale * ratio;
        }

        float safeOriginalSize = Mathf.Max(minimumSize, Mathf.Abs(originalSize));
        float desiredSize = Mathf.Max(minimumSize, safeOriginalSize + targetSize - referenceSize);
        return originalScale * desiredSize / safeOriginalSize;
    }

    private static float ResolveAxisPosition(
        AxisAnchor anchor,
        float originalPosition,
        float originalSize,
        float nextSize,
        float referenceSize,
        float targetSize,
        float ratio,
        bool stretchesAxis,
        bool scaleCenteredFixedParts)
    {
        float referenceHalf = referenceSize * 0.5f;
        float targetHalf = targetSize * 0.5f;
        switch (anchor)
        {
            case AxisAnchor.Negative:
                return -targetHalf + (originalPosition - originalSize * 0.5f + referenceHalf) + nextSize * 0.5f;
            case AxisAnchor.Positive:
                return targetHalf - (referenceHalf - originalPosition - originalSize * 0.5f) - nextSize * 0.5f;
            case AxisAnchor.Proportional:
                return originalPosition * ratio;
            default:
                return stretchesAxis || scaleCenteredFixedParts ? originalPosition * ratio : originalPosition;
        }
    }
}
