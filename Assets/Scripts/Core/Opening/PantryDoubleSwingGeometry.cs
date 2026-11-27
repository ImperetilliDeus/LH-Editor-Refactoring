using UnityEngine;

// Shared by the runtime layout and the F003 prefab generator so authored and resized parts line up.
// The profile key deliberately avoids "DOOR": IsDoorProfile would otherwise apply the entrance-door
// part sizes and material overrides, which this mesh-sized layout does not use.
public static class PantryDoubleSwingGeometry
{
    public const float Frame = 0.35f;
    public const float LeafDepth = 0.35f;
    public const float LeafFrontInset = 0.05f;
    public const float EdgeGap = 0.03f;
    public const float CenterGap = 0.03f;
    public const float TopGap = 0.03f;
    public const float BottomGap = 0.1f;
    public const float AstragalWidth = 0.12f;
    public const float AstragalDepth = 0.05f;
    public const float HingeInset = 2f;
    public const float HingeFrontOffset = 0.03f;

    public static readonly Vector3 HingeSize = new Vector3(0.1f, 0.6f, 0.1f);

    public static float InnerWidth(float width)
    {
        return Mathf.Max(0f, width - Frame * 2f);
    }

    // Both leaves share whatever width is left after the fixed frame and gaps.
    public static float ResolveLeafWidth(float width)
    {
        return Mathf.Max(0f, (InnerWidth(width) - EdgeGap * 2f - CenterGap) * 0.5f);
    }

    // side: -1 for the left leaf, +1 for the right leaf.
    public static float LeafCenterX(float width, int side)
    {
        return Mathf.Sign(side) * (CenterGap * 0.5f + ResolveLeafWidth(width) * 0.5f);
    }

    public static float LeafBottomY(float height)
    {
        return -height * 0.5f + BottomGap;
    }

    public static float LeafTopY(float height)
    {
        return height * 0.5f - Frame - TopGap;
    }

    public static float ResolveLeafHeight(float height)
    {
        return Mathf.Max(0f, LeafTopY(height) - LeafBottomY(height));
    }

    public static float LeafCenterY(float height)
    {
        return (LeafBottomY(height) + LeafTopY(height)) * 0.5f;
    }

    // Leaf front face sits LeafFrontInset behind the frame front (-Z is the front).
    public static float LeafCenterZ(float depth)
    {
        return -depth * 0.5f + LeafFrontInset + LeafDepth * 0.5f;
    }
}
