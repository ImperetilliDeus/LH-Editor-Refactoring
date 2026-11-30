using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyPantryDoubleSwingLayout(Vector3 targetSize)
    {
        placements.Clear();
        PantryDoubleSwingOpeningLayout.Build(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
