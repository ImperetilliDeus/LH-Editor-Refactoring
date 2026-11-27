using System.Collections.Generic;
using UnityEngine;

// Part placements for the apartment vent window type 2 (target size: x width, y height, z depth).
public static class ApartmentVentWindowType2OpeningLayout
{
    public static void Build(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float outerFrame = 0.28f;
        const float sash = 0.22f;
        const float frameDepth = 0.36f;
        const float sashDepth = 0.18f;
        const float glassDepth = 0.035f;
        const float handleWidth = 0.42f;
        const float handleHeight = 0.08f;
        const float handleDepth = 0.12f;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, width - outerFrame * 2f);
        float innerHeight = Mathf.Max(minimumSize, height - outerFrame * 2f);
        float paneWidth = Mathf.Max(minimumSize, innerWidth - sash * 2f);
        float paneHeight = Mathf.Max(minimumSize, innerHeight - sash * 2f);
        float frontZ = -depth * 0.5f;
        float glassZ = frontZ - 0.04f;
        float sashZ = frontZ - 0.08f;
        float handleY = -halfHeight + outerFrame + sash * 0.45f;
        float handleZ = frontZ - 0.18f;

        ParametricPartPlacement.Add(output, "Fixed_Type2OuterFrame_Left", new Vector3(-halfWidth + outerFrame * 0.5f, 0f, 0f), new Vector3(outerFrame, height, frameDepth));
        ParametricPartPlacement.Add(output, "Fixed_Type2OuterFrame_Right", new Vector3(halfWidth - outerFrame * 0.5f, 0f, 0f), new Vector3(outerFrame, height, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_Type2OuterFrame_Top", new Vector3(0f, halfHeight - outerFrame * 0.5f, 0f), new Vector3(width, outerFrame, frameDepth));
        ParametricPartPlacement.Add(output, "Stretch_Type2OuterFrame_Bottom", new Vector3(0f, -halfHeight + outerFrame * 0.5f, 0f), new Vector3(width, outerFrame, frameDepth));

        ParametricPartPlacement.Add(output, "Fixed_Type2Sash_Left", new Vector3(-innerWidth * 0.5f + sash * 0.5f, 0f, sashZ), new Vector3(sash, innerHeight, sashDepth));
        ParametricPartPlacement.Add(output, "Fixed_Type2Sash_Right", new Vector3(innerWidth * 0.5f - sash * 0.5f, 0f, sashZ), new Vector3(sash, innerHeight, sashDepth));
        ParametricPartPlacement.Add(output, "Stretch_Type2Sash_Top", new Vector3(0f, innerHeight * 0.5f - sash * 0.5f, sashZ), new Vector3(innerWidth, sash, sashDepth));
        ParametricPartPlacement.Add(output, "Stretch_Type2Sash_Bottom", new Vector3(0f, -innerHeight * 0.5f + sash * 0.5f, sashZ), new Vector3(innerWidth, sash, sashDepth));

        ParametricPartPlacement.Add(output, "Stretch_Type2_ClearGlass", new Vector3(0f, 0f, glassZ), new Vector3(paneWidth, paneHeight, glassDepth));
        ParametricPartPlacement.Add(output, "Stretch_Type2_BottomSeal", new Vector3(0f, handleY + sash * 0.55f, handleZ + 0.02f), new Vector3(paneWidth, 0.05f, 0.08f));
        ParametricPartPlacement.Add(output, "Fixed_Type2_Handle_Base", new Vector3(0f, handleY, handleZ), new Vector3(handleWidth, handleHeight, handleDepth));
        ParametricPartPlacement.Add(output, "Fixed_Type2_Handle_Lever", new Vector3(0f, handleY - 0.18f, handleZ - 0.02f), new Vector3(0.12f, 0.36f, 0.10f));
    }
}
