using System.Collections.Generic;
using UnityEngine;

// Part placements for the single entrance door (target size: x width, y depth, z height).
// Model +Y is the exterior face: the Blender-axes root turns it to Unity -Z, the opening front that auto
// facing turns away from the room. The keypad lock with an upright handle centred under the keypad and the door
// plaque sit there; the inner lock with its upright handle (as on E004) and the closer face the room. The FBX lever
// and hub are authored turned and the hinges are not wanted, so they are hidden; box parts added by
// E003EntranceHardwarePrefabGenerator take the handles' place.
public static class EntranceDoorOpeningLayout
{
    public static void BuildSingleEntranceDoor(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float frameThickness = 0.55f;
        const float frameDepth = 1.15f;
        const float slabDepth = 0.42f;
        const float trimWidth = 0.16f;
        const float sealWidth = trimWidth * 0.55f;
        const float lockWidth = 0.72f;
        const float lockHeight = 2.3f;
        const float handleLength = 1.15f;
        const float hubDiameter = 0.36f;
        const float exteriorHandleWidth = 0.18f;
        const float exteriorHandleDepth = 0.2f;
        const float exteriorHandleHeight = 0.8f;
        const float innerLockWidth = 0.8f;
        const float innerLockDepth = 0.3f;
        const float innerLockHeight = 3.2f;
        const float innerHandleWidth = 0.22f;
        const float innerHandleDepth = 0.3f;
        const float innerHandleHeight = 1.6f;
        const float innerHandleDrop = 0.3f;

        float width = targetSize.x;
        float depth = targetSize.y;
        float height = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, width - frameThickness * 2f);
        float innerHeight = Mathf.Max(minimumSize, height - frameThickness * 2f);
        float innerLeft = -halfWidth + frameThickness;
        float innerRight = halfWidth - frameThickness;
        float innerBottom = -halfHeight + frameThickness;
        float innerTop = halfHeight - frameThickness;
        float doorFaceY = depth * 0.5f + slabDepth * 0.25f;
        float trimY = doorFaceY + slabDepth * 0.55f;
        float lockX = innerLeft + 1.8f;
        float lockZ = -halfHeight + height * 0.46f;
        float lockY = doorFaceY + slabDepth * 1.1f;

        ParametricPartPlacement.Add(output, "Fixed_Frame_Left", new Vector3(-halfWidth + frameThickness * 0.5f, 0f, 0f), new Vector3(frameThickness, frameDepth, height));
        ParametricPartPlacement.Add(output, "Fixed_Frame_Right", new Vector3(halfWidth - frameThickness * 0.5f, 0f, 0f), new Vector3(frameThickness, frameDepth, height));
        ParametricPartPlacement.Add(output, "Stretch_Frame_Top", new Vector3(0f, 0f, halfHeight - frameThickness * 0.5f), new Vector3(width, frameDepth, frameThickness));
        ParametricPartPlacement.Add(output, "Stretch_Frame_Bottom", new Vector3(0f, 0f, -halfHeight + frameThickness * 0.5f), new Vector3(width, frameDepth, frameThickness));

        ParametricPartPlacement.Add(output, "Fixed_Seal_Left", new Vector3(innerLeft + sealWidth * 0.5f, doorFaceY + 0.03f, 0f), new Vector3(sealWidth, sealWidth, innerHeight));
        ParametricPartPlacement.Add(output, "Fixed_Seal_Right", new Vector3(innerRight - sealWidth * 0.5f, doorFaceY + 0.03f, 0f), new Vector3(sealWidth, sealWidth, innerHeight));
        ParametricPartPlacement.Add(output, "Stretch_Seal_Top", new Vector3(0f, doorFaceY + 0.03f, innerTop - sealWidth * 0.5f), new Vector3(innerWidth, sealWidth, sealWidth));
        ParametricPartPlacement.Add(output, "Stretch_Seal_Bottom", new Vector3(0f, doorFaceY + 0.03f, innerBottom + sealWidth * 0.5f), new Vector3(innerWidth, sealWidth, sealWidth));

        ParametricPartPlacement.Add(output, "Stretch_DoorLeaf_Center", new Vector3(0f, doorFaceY, 0f), new Vector3(innerWidth, slabDepth, innerHeight));
        ParametricPartPlacement.Add(output, "Fixed_EdgeTrim_Left", new Vector3(innerLeft + trimWidth * 0.5f, trimY, 0f), new Vector3(trimWidth, trimWidth, innerHeight));
        ParametricPartPlacement.Add(output, "Fixed_EdgeTrim_Right", new Vector3(innerRight - trimWidth * 0.5f, trimY, 0f), new Vector3(trimWidth, trimWidth, innerHeight));

        ParametricPartPlacement.Add(output, "Stretch_RecessLine_Horizontal_Center", new Vector3(0f, doorFaceY + slabDepth * 0.62f, -halfHeight + height * 0.52f), new Vector3(innerWidth * 0.78f, 0.035f, 0.035f));
        ParametricPartPlacement.Add(output, "Fixed_DoorPlaque_Upper", new Vector3(innerRight - innerWidth * 0.33f, doorFaceY + slabDepth * 0.9f, -halfHeight + height * 0.68f), new Vector3(1.05f, 0.08f, 0.42f));

        ParametricPartPlacement.Add(output, "Fixed_Lock_BackPlate", new Vector3(lockX, lockY, lockZ), new Vector3(lockWidth, 0.22f, lockHeight));
        ParametricPartPlacement.Add(output, "Fixed_Lock_Keypad", new Vector3(lockX, lockY + 0.13f, lockZ + lockHeight * 0.19f), new Vector3(lockWidth * 0.72f, 0.08f, lockHeight * 0.55f));
        ParametricPartPlacement.Add(output, "Fixed_Lock_LowerCover", new Vector3(lockX, lockY + 0.13f, lockZ - lockHeight * 0.30f), new Vector3(lockWidth * 0.62f, 0.06f, lockHeight * 0.22f));

        Vector3 hub = new Vector3(lockX + lockWidth * 0.42f, lockY + 0.22f, lockZ - lockHeight * 0.38f);
        ParametricPartPlacement.AddWithVisibility(output, "Fixed_Handle_RoundHub", false, hub, new Vector3(hubDiameter, 0.16f, hubDiameter));
        ParametricPartPlacement.AddWithVisibility(output, "Fixed_Handle_Lever", false, hub + new Vector3(handleLength * 0.5f, 0f, 0f), new Vector3(handleLength, 0.15f, 0.15f));

        // Upright, centred on the lock plate, standing on the lower cover below the keypad.
        float lowerCoverZ = lockZ - lockHeight * 0.30f;
        float lowerCoverFrontY = lockY + 0.13f + 0.03f;
        ParametricPartPlacement.AddWithVisibility(
            output,
            "Fixed_ExteriorHandle_Bar",
            true,
            new Vector3(lockX, lowerCoverFrontY + exteriorHandleDepth * 0.5f, lowerCoverZ),
            new Vector3(exteriorHandleWidth, exteriorHandleDepth, exteriorHandleHeight));

        float interiorFaceY = doorFaceY - slabDepth * 0.5f;
        ParametricPartPlacement.AddWithVisibility(
            output,
            "Fixed_InnerLock_Body",
            true,
            new Vector3(lockX, interiorFaceY - innerLockDepth * 0.5f, lockZ),
            new Vector3(innerLockWidth, innerLockDepth, innerLockHeight));
        ParametricPartPlacement.AddWithVisibility(
            output,
            "Fixed_InnerLock_Handle",
            true,
            new Vector3(lockX, interiorFaceY - innerLockDepth - innerHandleDepth * 0.5f, lockZ - innerHandleDrop),
            new Vector3(innerHandleWidth, innerHandleDepth, innerHandleHeight));

        float hingeX = innerRight - frameThickness * 0.35f;
        float hingeY = -depth * 0.5f - 0.18f;
        for (int i = 1; i <= 3; i++)
        {
            float t = i / 4f;
            float hingeZ = innerBottom + innerHeight * t;
            ParametricPartPlacement.AddWithVisibility(output, $"Fixed_Hinge_Cylinder_{i:00}", false, new Vector3(hingeX, hingeY, hingeZ), new Vector3(0.4f, 0.72f, 0.4f));
            ParametricPartPlacement.AddWithVisibility(output, $"Fixed_Hinge_Cap_{i:00}", false, new Vector3(hingeX, hingeY + 0.05f, hingeZ), new Vector3(0.52f, 0.22f, 0.32f));
        }

        ParametricPartPlacement.Add(output, "Fixed_TopCloser_RightBlock", new Vector3(innerRight - frameThickness * 0.35f, -depth * 0.5f - 0.26f, halfHeight - frameThickness * 0.62f), new Vector3(0.85f, 0.32f, 0.35f));
        ParametricPartPlacement.Add(output, "Stretch_Threshold_FrontStrip", new Vector3(0f, -depth * 0.5f - 0.14f, -halfHeight + frameThickness * 0.22f), new Vector3(width, 0.24f, 0.13f));
    }
}
