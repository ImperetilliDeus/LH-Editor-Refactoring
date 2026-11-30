using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyTripleSlidingPartitionLayout(Vector3 targetSize)
    {
        placements.Clear();
        TripleSlidingPartitionOpeningLayout.Build(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
