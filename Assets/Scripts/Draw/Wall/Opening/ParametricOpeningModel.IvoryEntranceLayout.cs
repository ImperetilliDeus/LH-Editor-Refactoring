using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyIvoryEntranceLayout(Vector3 targetSize)
    {
        placements.Clear();
        IvoryEntranceOpeningLayout.Build(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
