using System;
using UnityEngine;
using static ParametricOpeningProfiles;

public sealed partial class ParametricOpeningModel
{
    private sealed partial class PartState
    {
        public readonly Transform Transform;
        public readonly Quaternion LocalRotation;
        public readonly ParametricPartSnapshot Snapshot;

        public Vector3 LocalPosition => Snapshot.localPosition;
        public Vector3 LocalScale => Snapshot.localScale;
        public Vector3 Size => Snapshot.size;
        public bool IsRailingVerticalBar => Snapshot.isRailingVerticalBar;

        public PartState(
            Transform transform,
            Vector3 referenceSize,
            string activeProfileKey,
            bool activeUsesBlenderLocalAxes)
        {
            Transform = transform;
            LocalRotation = transform.localRotation;
            bool stretchX = ParametricOpeningPartTransformRules.ShouldStretchX(transform.name, activeProfileKey);
            bool stretchY = ParametricOpeningPartTransformRules.ShouldStretchY(transform.name, activeProfileKey, activeUsesBlenderLocalAxes);
            bool stretchZ = ParametricOpeningPartTransformRules.ShouldStretchZ(transform.name, activeProfileKey, activeUsesBlenderLocalAxes);
            bool isDoorProfile = IsDoorProfile(activeProfileKey);
            Snapshot = new ParametricPartSnapshot
            {
                name = transform.name,
                localPosition = transform.localPosition,
                localScale = transform.localScale,
                size = ResolveAuthoredPartSize(transform, referenceSize, activeProfileKey),
                stretchX = stretchX,
                stretchY = stretchY,
                stretchZ = stretchZ,
                additiveStretchX = isDoorProfile && stretchX,
                additiveStretchY = isDoorProfile && stretchY,
                additiveStretchZ = isDoorProfile && stretchZ,
                isRailingVerticalBar = transform.name.Contains("Railing_Vertical_Bar"),
                anchorX = ParametricOpeningPartTransformRules.ResolveXAnchor(transform.name, activeProfileKey),
                anchorY = ParametricOpeningPartTransformRules.ResolveYAnchor(transform.name, activeProfileKey, activeUsesBlenderLocalAxes),
                anchorZ = ParametricOpeningPartTransformRules.ResolveZAnchor(transform.name, activeProfileKey, activeUsesBlenderLocalAxes),
            };
        }

        private static Vector3 ResolveAuthoredPartSize(Transform transform, Vector3 referenceSize, string activeProfileKey)
        {
            if (IsDoorProfile(activeProfileKey))
            {
                if (IsSingleEntranceDoorProfile(activeProfileKey))
                {
                    return EntranceDoorOpeningPartSizes.ResolveSingleEntranceDoor(transform.name, referenceSize, MinimumSize);
                }

                if (IsEntranceDoorSidePanelProfile(activeProfileKey))
                {
                    return EntranceDoorOpeningPartSizes.ResolveEntranceDoorSidePanel(transform.name, referenceSize, MinimumSize);
                }

                if (string.Equals(activeProfileKey, WhiteOneSlidingDoorProfile, StringComparison.Ordinal))
                {
                    return WhiteDoorOpeningPartSizes.ResolveOneSlidingDoor(transform.name, referenceSize, MinimumSize);
                }

                if (string.Equals(activeProfileKey, WhiteSwingDoorProfile, StringComparison.Ordinal))
                {
                    return WhiteDoorOpeningPartSizes.ResolveSwingDoor(transform.name, referenceSize, MinimumSize);
                }

                if (string.Equals(activeProfileKey, WhiteGlassFrameDoorProfile, StringComparison.Ordinal))
                {
                    return WhiteDoorOpeningPartSizes.ResolveGlassFrameDoor(transform.name, referenceSize, MinimumSize);
                }

                return EntranceDoorOpeningPartSizes.ResolveEntranceDoorLockset(transform.name, referenceSize, MinimumSize);
            }

            if (string.Equals(activeProfileKey, WhiteTwoPanelWindowProfile, StringComparison.Ordinal))
            {
                return WhiteWindowOpeningPartSizes.ResolveTwoPanelWindow(transform.name, referenceSize, MinimumSize);
            }

            return CalculateApproximateLocalSize(transform);
        }

        private static Vector3 CalculateApproximateLocalSize(Transform transform)
        {
            MeshFilter meshFilter = transform.GetComponent<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
            {
                Vector3 meshSize = meshFilter.sharedMesh.bounds.size;
                return new Vector3(
                    Mathf.Abs(meshSize.x * transform.localScale.x),
                    Mathf.Abs(meshSize.y * transform.localScale.y),
                    Mathf.Abs(meshSize.z * transform.localScale.z));
            }

            return Vector3.one * MinimumSize;
        }
    }
}
