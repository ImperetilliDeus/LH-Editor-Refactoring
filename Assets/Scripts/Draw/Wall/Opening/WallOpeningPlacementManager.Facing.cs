using System.Collections.Generic;
using UnityEngine;

public partial class WallOpeningPlacementManager
{
    // Probes this far past the wall face so a room drawn on the centerline or on either face is still detected.
    private const float FacingProbeMargin = 0.05f;

    private readonly List<Room> facingRooms = new List<Room>();
    private readonly List<IReadOnlyList<Vector3>> facingRoomPolygons = new List<IReadOnlyList<Vector3>>();
    private readonly List<WallOpening> facingOpenings = new List<WallOpening>();
    private bool facingDirty;

    // Each detail panel passes its own opening type, so a button shared by the door and window panels flips once.
    public void FlipSelectedOpeningFacing(OpeningPlacementType requiredType)
    {
        WallOpening opening = SelectedOpening;
        if (opening == null || opening.Container == null || opening.Type != requiredType)
        {
            return;
        }

        opening.SetFacingMode(opening.IsFacingFlipped ? OpeningFacingMode.Normal : OpeningFacingMode.Flipped);
        ApplyOpeningFacing(opening.Container, opening);
        MarkMarkerVisualsDirty();
    }

    private void BindFacingEvents()
    {
        if (roomManager != null)
        {
            roomManager.RoomsChanged -= MarkFacingDirty;
            roomManager.RoomsChanged += MarkFacingDirty;
        }
    }

    private void UnbindFacingEvents()
    {
        if (roomManager != null)
        {
            roomManager.RoomsChanged -= MarkFacingDirty;
        }
    }

    private void MarkFacingDirty()
    {
        facingDirty = true;
    }

    private void RefreshFacingIfDirty()
    {
        if (!facingDirty)
        {
            return;
        }

        facingDirty = false;
        if (wallRoot == null)
        {
            return;
        }

        CollectFacingRoomPolygons();
        wallRoot.GetComponentsInChildren(true, facingOpenings);
        bool changed = false;
        for (int i = 0; i < facingOpenings.Count; i++)
        {
            WallOpening opening = facingOpenings[i];
            if (opening == null || opening.Container == null)
            {
                continue;
            }

            bool flipped = ResolveFacingFlipped(opening.Container, opening, facingRoomPolygons);
            if (flipped == opening.IsFacingFlipped)
            {
                continue;
            }

            opening.SetFacingFlipped(flipped);
            ReapplyOpeningTransform(opening.Container, opening);
            changed = true;
        }

        facingOpenings.Clear();
        if (changed)
        {
            MarkMarkerVisualsDirty();
        }
    }

    // Resolves the opening's facing against the current rooms; call before applying its transform.
    private void UpdateOpeningFacing(WallOpeningContainer container, WallOpening opening)
    {
        if (container == null || opening == null)
        {
            return;
        }

        if (OpeningFacingMode.Auto == opening.FacingMode)
        {
            CollectFacingRoomPolygons();
        }

        opening.SetFacingFlipped(ResolveFacingFlipped(container, opening, facingRoomPolygons));
    }

    private void ApplyOpeningFacing(WallOpeningContainer container, WallOpening opening)
    {
        UpdateOpeningFacing(container, opening);
        ReapplyOpeningTransform(container, opening);
    }

    private static void ReapplyOpeningTransform(WallOpeningContainer container, WallOpening opening)
    {
        Transform parent = opening.transform.parent;
        Transform segmentRoot = parent != null && parent != container.transform ? parent : null;
        OpeningVisualTransformBuilder.Apply(container, opening, segmentRoot);
    }

    private static bool ResolveFacingFlipped(
        WallOpeningContainer container,
        WallOpening opening,
        IReadOnlyList<IReadOnlyList<Vector3>> roomPolygons)
    {
        WallSide roomSide = WallSide.None;
        if (OpeningFacingMode.Auto == opening.FacingMode)
        {
            Vector3 point = container.WallStart + container.WallDirection * opening.CenterDistance;
            float probeOffset = container.WallThickness * 0.5f + FacingProbeMargin;
            roomSide = WallSideXZ.ResolveRoomSide(point, container.WallDirection, probeOffset, roomPolygons);
        }

        return OpeningFacing.IsFlipped(opening.FacingMode, roomSide);
    }

    private void CollectFacingRoomPolygons()
    {
        facingRoomPolygons.Clear();
        if (roomManager == null)
        {
            return;
        }

        roomManager.GetAllRooms(facingRooms);
        for (int i = 0; i < facingRooms.Count; i++)
        {
            Room room = facingRooms[i];
            if (room != null && room.BoundaryVertices != null && room.BoundaryVertices.Count >= 3)
            {
                facingRoomPolygons.Add(room.BoundaryVertices);
            }
        }

        facingRooms.Clear();
    }
}
