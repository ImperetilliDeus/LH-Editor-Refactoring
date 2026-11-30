using UnityEngine;

// The sizing part of an opening catalog entry: reference size, default bottom offset, size limits and the
// parametric profile that decides whether a new opening starts at the reference size.
public struct OpeningSizeDefinition
{
    public Vector3 referenceSize;
    public bool useParametricModel;
    public string parametricProfileKey;
    public bool useDefaultBottomOffset;
    public float defaultBottomOffset;
    public OpeningSizeLimits sizeLimits;

    public float ResolveBottomOffset(float fallbackOffset)
    {
        return useDefaultBottomOffset ? Mathf.Max(0f, defaultBottomOffset) : fallbackOffset;
    }
}
