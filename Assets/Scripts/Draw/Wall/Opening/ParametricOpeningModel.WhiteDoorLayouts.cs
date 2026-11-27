using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyWhiteOneSlidingDoorLayout(Vector3 targetSize)
    {
        placements.Clear();
        WhiteDoorOpeningLayout.BuildOneSlidingDoor(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }

    private void ApplyWhiteSwingDoorLayout(Vector3 targetSize)
    {
        placements.Clear();
        WhiteDoorOpeningLayout.BuildSwingDoor(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }

    private void ApplyWhiteGlassFrameDoorLayout(Vector3 targetSize)
    {
        placements.Clear();
        WhiteDoorOpeningLayout.BuildGlassFrameDoor(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
