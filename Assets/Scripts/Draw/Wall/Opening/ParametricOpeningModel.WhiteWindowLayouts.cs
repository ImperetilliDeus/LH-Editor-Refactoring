using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyWhiteTwoPanelWindowLayout(Vector3 targetSize)
    {
        placements.Clear();
        WhiteWindowOpeningLayout.BuildTwoPanelWindow(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
