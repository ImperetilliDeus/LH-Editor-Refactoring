using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyElevationSplitWindowLayout(Vector3 targetSize)
    {
        placements.Clear();
        ElevationSplitWindowOpeningLayout.Build(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
