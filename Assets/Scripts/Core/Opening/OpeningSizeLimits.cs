using UnityEngine;

// Per-type opening size limits from the catalog: width on X, height on Y, depth on Z. A limit of zero or less
// means "no limit" on that side.
public readonly struct OpeningSizeLimits
{
    public OpeningSizeLimits(Vector3 minSize, Vector3 maxSize)
    {
        MinSize = minSize;
        MaxSize = maxSize;
    }

    public Vector3 MinSize { get; }

    public Vector3 MaxSize { get; }

    public float ClampWidth(float value)
    {
        return ClampAxis(value, MinSize.x, MaxSize.x);
    }

    public float ClampHeight(float value)
    {
        return ClampAxis(value, MinSize.y, MaxSize.y);
    }

    public float ClampDepth(float value)
    {
        return ClampAxis(value, MinSize.z, MaxSize.z);
    }

    private static float ClampAxis(float value, float min, float max)
    {
        float result = value;
        if (min > 0f)
        {
            result = Mathf.Max(result, min);
        }

        if (max > 0f)
        {
            result = Mathf.Min(result, max);
        }

        return result;
    }
}
