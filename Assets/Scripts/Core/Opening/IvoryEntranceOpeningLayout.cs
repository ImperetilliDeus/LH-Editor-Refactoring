using System.Collections.Generic;
using UnityEngine;

// Part placements for the E004 ivory entrance door (target size: x width, y height, z depth).
// The keypad goes on the exterior (-Z) face; the handle lock, hinges and closer on the interior (+Z) face.
public static class IvoryEntranceOpeningLayout
{
    public static void Build(Vector3 targetSize, float minimumSize, List<ParametricPartPlacement> output)
    {
        const float frame = IvoryEntranceGeometry.Frame;
        const float thresholdHeight = IvoryEntranceGeometry.ThresholdHeight;

        float width = targetSize.x;
        float height = targetSize.y;
        float depth = targetSize.z;
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float innerWidth = Mathf.Max(minimumSize, IvoryEntranceGeometry.InnerWidth(width));
        float leafWidth = Mathf.Max(minimumSize, IvoryEntranceGeometry.LeafWidth(width));
        float leafHeight = Mathf.Max(minimumSize, IvoryEntranceGeometry.LeafHeight(height));
        float leafTop = IvoryEntranceGeometry.LeafTopY(height);
        float frontZ = IvoryEntranceGeometry.LeafFrontZ();
        float backZ = IvoryEntranceGeometry.LeafBackZ();
        float lockX = IvoryEntranceGeometry.LockCenterX(width);
        float lockY = IvoryEntranceGeometry.LockCenterY(height);

        ParametricPartPlacement.Add(output, "Fixed_IvoryFrame_Left", new Vector3(-halfWidth + frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ParametricPartPlacement.Add(output, "Fixed_IvoryFrame_Right", new Vector3(halfWidth - frame * 0.5f, 0f, 0f), new Vector3(frame, height, depth));
        ParametricPartPlacement.Add(output, "Stretch_IvoryFrame_Top", new Vector3(0f, halfHeight - frame * 0.5f, 0f), new Vector3(width, frame, depth));
        ParametricPartPlacement.Add(output, "Stretch_IvoryThreshold", new Vector3(0f, -halfHeight + thresholdHeight * 0.5f, 0f), new Vector3(innerWidth, thresholdHeight, depth));
        ParametricPartPlacement.Add(
            output,
            "Stretch_IvoryLeaf",
            new Vector3(0f, IvoryEntranceGeometry.LeafCenterY(height), 0f),
            new Vector3(leafWidth, leafHeight, IvoryEntranceGeometry.LeafDepth));

        Vector3 keypadBody = IvoryEntranceGeometry.KeypadBodySize;
        Vector3 keypadScreen = IvoryEntranceGeometry.KeypadScreenSize;
        float keypadBodyZ = frontZ - keypadBody.z * 0.5f;
        ParametricPartPlacement.Add(output, "Fixed_IvoryKeypad_Body", new Vector3(lockX, lockY, keypadBodyZ), keypadBody);
        ParametricPartPlacement.Add(output, "Fixed_IvoryKeypad_Screen", new Vector3(lockX, lockY, frontZ - keypadBody.z - keypadScreen.z * 0.5f), keypadScreen);

        Vector3 lockBody = IvoryEntranceGeometry.InnerLockBodySize;
        Vector3 handle = IvoryEntranceGeometry.InnerHandleSize;
        ParametricPartPlacement.Add(output, "Fixed_IvoryInnerLock_Body", new Vector3(lockX, lockY, backZ + lockBody.z * 0.5f), lockBody);
        ParametricPartPlacement.Add(
            output,
            "Fixed_IvoryInnerLock_Handle",
            new Vector3(lockX, lockY - IvoryEntranceGeometry.InnerHandleDrop, backZ + lockBody.z + handle.z * 0.5f),
            handle);

        Vector3 hinge = IvoryEntranceGeometry.HingeSize;
        float hingeX = -innerWidth * 0.5f;
        for (int i = 0; i < IvoryEntranceGeometry.HingeCount; i++)
        {
            ParametricPartPlacement.Add(output, IvoryEntranceGeometry.HingeName(i), new Vector3(hingeX, IvoryEntranceGeometry.HingeY(height, i), backZ + hinge.z * 0.5f), hinge);
        }

        Vector3 closerBody = IvoryEntranceGeometry.CloserBodySize;
        Vector3 closerArm = IvoryEntranceGeometry.CloserArmSize;
        float closerX = -leafWidth * 0.5f + IvoryEntranceGeometry.CloserHingeInset + closerBody.x * 0.5f;
        ParametricPartPlacement.Add(
            output,
            "Fixed_IvoryCloser_Body",
            new Vector3(closerX, leafTop - IvoryEntranceGeometry.CloserTopGap - closerBody.y * 0.5f, backZ + closerBody.z * 0.5f),
            closerBody);
        ParametricPartPlacement.Add(
            output,
            "Fixed_IvoryCloser_Arm",
            new Vector3(closerX + IvoryEntranceGeometry.CloserArmOffsetX, halfHeight - frame * 0.5f, depth * 0.5f + closerArm.z * 0.5f),
            closerArm);
    }
}
