using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private static Vector3 ResolveScaleForSize(PartState part, Vector3 localSize)
    {
        return ParametricPartStretch.ScaleForSize(part.Snapshot, localSize, MinimumSize);
    }

    private static void ApplyPart(PartState part, Vector3 referenceSize, Vector3 targetSize, Vector3 ratio)
    {
        if (part == null || part.Transform == null)
        {
            return;
        }

        ParametricPartStretch.Resolve(part.Snapshot, referenceSize, targetSize, ratio, MinimumSize, out Vector3 position, out Vector3 scale);
        part.Transform.localScale = scale;
        part.Transform.localPosition = position;
        part.Transform.localRotation = part.LocalRotation;
    }
}
