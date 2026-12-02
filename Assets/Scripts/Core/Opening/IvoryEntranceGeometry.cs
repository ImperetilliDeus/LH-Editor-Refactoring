using UnityEngine;

// Dimensions of the E004 ivory entrance door (x width, y height, z depth; -Z is the exterior face, -X the hinge side).
// The profile key avoids "DOOR" and "WINDOW": those trigger the entrance-door part sizes and grey material
// overrides, while this model scales from its own mesh sizes and keeps its ivory materials.
public static class IvoryEntranceGeometry
{
    public const float Frame = 0.5f;
    public const float ThresholdHeight = 0.15f;
    public const float Gap = 0.03f;
    public const float LeafDepth = 0.45f;

    // The lock stays at hand height above the floor and a fixed distance from the latch edge.
    public const float LockHeightFromFloor = 11f;
    public const float LockEdgeInset = 0.9f;
    public const float InnerHandleDrop = 0.3f;

    public const float HingeInset = 2f;
    public const int HingeCount = 3;
    public const float CloserHingeInset = 1f;
    public const float CloserTopGap = 0.1f;
    public const float CloserArmOffsetX = 0.6f;

    public static readonly Vector3 KeypadBodySize = new Vector3(0.7f, 2.4f, 0.2f);
    public static readonly Vector3 KeypadScreenSize = new Vector3(0.5f, 1.6f, 0.03f);
    public static readonly Vector3 InnerLockBodySize = new Vector3(0.8f, 3.2f, 0.3f);
    public static readonly Vector3 InnerHandleSize = new Vector3(0.22f, 1.6f, 0.3f);
    public static readonly Vector3 HingeSize = new Vector3(0.15f, 1f, 0.12f);
    public static readonly Vector3 CloserBodySize = new Vector3(2.4f, 0.5f, 0.45f);
    public static readonly Vector3 CloserArmSize = new Vector3(1.8f, 0.12f, 0.12f);

    public static float InnerWidth(float width)
    {
        return Mathf.Max(0f, width - Frame * 2f);
    }

    public static float LeafWidth(float width)
    {
        return Mathf.Max(0f, InnerWidth(width) - Gap * 2f);
    }

    public static float LeafBottomY(float height)
    {
        return -height * 0.5f + ThresholdHeight + Gap;
    }

    public static float LeafTopY(float height)
    {
        return height * 0.5f - Frame - Gap;
    }

    public static float LeafHeight(float height)
    {
        return Mathf.Max(0f, LeafTopY(height) - LeafBottomY(height));
    }

    public static float LeafCenterY(float height)
    {
        return (LeafBottomY(height) + LeafTopY(height)) * 0.5f;
    }

    // The leaf is centred in depth; these are its exterior (-Z) and interior (+Z) faces.
    public static float LeafFrontZ()
    {
        return -LeafDepth * 0.5f;
    }

    public static float LeafBackZ()
    {
        return LeafDepth * 0.5f;
    }

    public static float LockCenterX(float width)
    {
        return LeafWidth(width) * 0.5f - LockEdgeInset;
    }

    public static float LockCenterY(float height)
    {
        return -height * 0.5f + LockHeightFromFloor;
    }

    // index 0 is the lower hinge, 1 the middle one, 2 the upper one.
    public static float HingeY(float height, int index)
    {
        if (index <= 0)
        {
            return LeafBottomY(height) + HingeInset;
        }

        return index >= HingeCount - 1
            ? LeafTopY(height) - HingeInset
            : LeafCenterY(height);
    }

    public static string HingeName(int index)
    {
        return $"Fixed_IvoryHinge_{index + 1:00}";
    }
}
