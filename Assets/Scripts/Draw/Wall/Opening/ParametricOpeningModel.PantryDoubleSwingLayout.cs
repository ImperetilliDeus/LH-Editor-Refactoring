using UnityEngine;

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
