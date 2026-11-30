using System.Collections.Generic;
using UnityEngine;

// Part placements for the pantry double-swing door (target size: x width, y height, z depth).
public static class PantryDoubleSwingOpeningLayout
{
    public static void Build(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float frame = PantryDoubleSwingGeometry.Frame;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, PantryDoubleSwingGeometry.InnerWidth(width));
        float leafWidth = Mathf.Max(minimumSize, PantryDoubleSwingGeometry.ResolveLeafWidth(width));
        float leafHeight = Mathf.Max(minimumSize, PantryDoubleSwingGeometry.ResolveLeafHeight(height));
        float leafY = PantryDoubleSwingGeometry.LeafCenterY(height);
        float leafZ = PantryDoubleSwingGeometry.LeafCenterZ(depth);
        float frontZ = -depth * 0.5f;
        float astragalZ = leafZ + PantryDoubleSwingGeometry.LeafDepth * 0.5f + PantryDoubleSwingGeometry.AstragalDepth * 0.5f;
        float hingeX = innerWidth * 0.5f - PantryDoubleSwingGeometry.EdgeGap * 0.5f;
        float hingeUpperY = PantryDoubleSwingGeometry.LeafTopY(height) - PantryDoubleSwingGeometry.HingeInset;
        float hingeLowerY = PantryDoubleSwingGeometry.LeafBottomY(height) + PantryDoubleSwingGeometry.HingeInset;
        float hingeZ = frontZ + PantryDoubleSwingGeometry.LeafFrontInset - PantryDoubleSwingGeometry.HingeSize.z * 0.5f + PantryDoubleSwingGeometry.HingeFrontOffset;
        Vector3 leafSize = new Vector3(leafWidth, leafHeight, PantryDoubleSwingGeometry.LeafDepth);

        ParametricPartPlacement.Add(output, "Fixed_PantryFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ParametricPartPlacement.Add(output, "Fixed_PantryFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ParametricPartPlacement.Add(output, "Stretch_PantryFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, depth));

        ParametricPartPlacement.Add(output, "Stretch_PantryLeaf_Left", new Vector3(PantryDoubleSwingGeometry.LeafCenterX(width, -1), leafY, leafZ), leafSize);
        ParametricPartPlacement.Add(output, "Stretch_PantryLeaf_Right", new Vector3(PantryDoubleSwingGeometry.LeafCenterX(width, 1), leafY, leafZ), leafSize);
        ParametricPartPlacement.Add(output, 
            "Stretch_PantryAstragal",
            new Vector3(0f, leafY, astragalZ),
            new Vector3(PantryDoubleSwingGeometry.AstragalWidth, leafHeight, PantryDoubleSwingGeometry.AstragalDepth));

        ParametricPartPlacement.Add(output, "Fixed_PantryHinge_LeftUpper", new Vector3(-hingeX, hingeUpperY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
        ParametricPartPlacement.Add(output, "Fixed_PantryHinge_LeftLower", new Vector3(-hingeX, hingeLowerY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
        ParametricPartPlacement.Add(output, "Fixed_PantryHinge_RightUpper", new Vector3(hingeX, hingeUpperY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
        ParametricPartPlacement.Add(output, "Fixed_PantryHinge_RightLower", new Vector3(hingeX, hingeLowerY, hingeZ), PantryDoubleSwingGeometry.HingeSize);
    }
}
