using UnityEngine;

public sealed partial class ParametricOpeningModel
{
    private void ApplyApartmentVentWindowType2Layout(Vector3 targetSize)
    {
        placements.Clear();
        ApartmentVentWindowType2OpeningLayout.Build(targetSize, MinimumSize, placements);
        ApplyPlacements(placements);
    }
}
