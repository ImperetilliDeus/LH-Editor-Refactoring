using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplySingleEntranceDoorLayout(Vector3 targetSize)
    {
        placements.Clear();
        EntranceDoorOpeningLayout.BuildSingleEntranceDoor(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
