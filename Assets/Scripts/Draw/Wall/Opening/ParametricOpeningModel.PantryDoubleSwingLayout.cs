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

public sealed partial class ParametricOpeningModel
{
    private void ApplyPantryDoubleSwingLayout(Vector3 targetSize)
    {
        const float frame = PantryDoubleSwingGeometry.Frame;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(MinimumSize, PantryDoubleSwingGeometry.InnerWidth(width));
        float leafWidth = Mathf.Max(MinimumSize, PantryDoubleSwingGeometry.ResolveLeafWidth(width));
        float leafHeight = Mathf.Max(MinimumSize, PantryDoubleSwingGeometry.ResolveLeafHeight(height));
        float leafY = PantryDoubleSwingGeometry.LeafCenterY(height);
        float leafZ = PantryDoubleSwingGeometry.LeafCenterZ(depth);
        float frontZ = -depth * 0.5f;
        float astragalZ = leafZ + PantryDoubleSwingGeometry.LeafDepth * 0.5f + PantryDoubleSwingGeometry.AstragalDepth * 0.5f;
        float hingeX = innerWidth * 0.5f - PantryDoubleSwingGeometry.EdgeGap * 0.5f;
        float hingeUpperY = PantryDoubleSwingGeometry.LeafTopY(height) - PantryDoubleSwingGeometry.HingeInset;
        float hingeLowerY = PantryDoubleSwingGeometry.LeafBottomY(height) + PantryDoubleSwingGeometry.HingeInset;
        float hingeZ = frontZ + PantryDoubleSwingGeometry.LeafFrontInset - PantryDoubleSwingGeometry.HingeSize.z * 0.5f + PantryDoubleSwingGeometry.HingeFrontOffset;
        Vector3 leafSize = new Vector3(leafWidth, leafHeight, PantryDoubleSwingGeometry.LeafDepth);

        ApplyKnownPart("Fixed_PantryFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ApplyKnownPart("Fixed_PantryFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ApplyKnownPart("Stretch_PantryFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, depth));

        ApplyKnownPart("Stretch_PantryLeaf_Left", new Vector3(PantryDoubleSwingGeometry.LeafCenterX(width, -1), leafY, leafZ), leafSize);
        ApplyKnownPart("Stretch_PantryLeaf_Right", new Vector3(PantryDoubleSwingGeometry.LeafCenterX(width, 1), leafY, leafZ), leafSize);
        ApplyKnownPart(
            "Stretch_PantryAstragal",
            new Vector3(0f, leafY, astragalZ),
            new Vector3(PantryDoubleSwingGeometry.AstragalWidth, leafHeight, PantryDoubleSwingGeometry.AstragalDepth));

        ApplyKnownPart("Fixed_PantryHinge_LeftUpper", new Vector3(-hingeX, hingeUpperY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
        ApplyKnownPart("Fixed_PantryHinge_LeftLower", new Vector3(-hingeX, hingeLowerY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
        ApplyKnownPart("Fixed_PantryHinge_RightUpper", new Vector3(hingeX, hingeUpperY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
        ApplyKnownPart("Fixed_PantryHinge_RightLower", new Vector3(hingeX, hingeLowerY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
    }
}
