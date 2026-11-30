using UnityEngine;

internal static class OpeningVisualTransformBuilder
{
    // A flipped opening is turned half a turn about Y so its front (local +X) faces the other side of the wall.
    private static readonly Quaternion FlippedLocalRotation = Quaternion.Euler(0f, 180f, 0f);

    public static Transform Apply(WallOpeningContainer container, WallOpening opening, Transform segmentRoot)
    {
        if (container == null || opening == null)
        {
            return null;
        }

        Transform parent = segmentRoot != null ? segmentRoot : container.transform;
        if (opening.transform.parent != parent)
        {
            opening.transform.SetParent(parent, false);
        }

        Vector3 openingCenter = container.WallStart + container.WallDirection * opening.CenterDistance;
        float openingCenterY = opening.BottomY + opening.Height * 0.5f;
        if (segmentRoot != null)
        {
            Vector3 parentScale = parent.localScale;
            opening.transform.localPosition = new Vector3(
                0f,
                SafeDivide(openingCenterY - parent.position.y, parentScale.y),
                0f);
            opening.transform.localRotation = opening.IsFacingFlipped ? FlippedLocalRotation : Quaternion.identity;
            opening.transform.localScale = new Vector3(
                SafeDivide(opening.Depth, parentScale.x),
                SafeDivide(opening.Height, parentScale.y),
                SafeDivide(opening.Width, parentScale.z));
        }
        else
        {
            opening.transform.position = new Vector3(
                openingCenter.x,
                openingCenterY,
                openingCenter.z);
            Vector3 forward = opening.IsFacingFlipped ? -container.WallDirection : container.WallDirection;
            opening.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            opening.transform.localScale = new Vector3(opening.Depth, opening.Height, opening.Width);
        }

        return parent;
    }

    private static float SafeDivide(float numerator, float denominator)
    {
        return Mathf.Abs(denominator) > 0.000001f ? numerator / denominator : 0f;
    }
}
