using System.Collections.Generic;
using UnityEngine;

// Which way an opening's front (its local +X, e.g. the B001 balcony railing) points. Normal and Flipped are
// relative to the container's drawing direction: Normal keeps the front on the right of WallStart→WallEnd.
// The values are stored in .lhscene, so they must not be renumbered.
public enum OpeningFacingMode
{
    Auto = 0,
    Normal = 1,
    Flipped = 2,
}

public static class OpeningFacing
{
    // Probes this far past the wall face so a room drawn on the centerline or on either face is still detected.
    public const float ProbeMargin = 0.05f;

    // Whether the opening at centerDistance on the container line shows its front flipped. Only Auto looks at
    // the room polygons.
    public static bool ResolveFlipped(
        OpeningContainerData container,
        OpeningFacingMode mode,
        float centerDistance,
        IReadOnlyList<IReadOnlyList<Vector3>> roomPolygons)
    {
        WallSide roomSide = WallSide.None;
        if (OpeningFacingMode.Auto == mode)
        {
            Vector3 point = container.WallStart + container.WallDirection * centerDistance;
            float probeOffset = container.WallThickness * 0.5f + ProbeMargin;
            roomSide = WallSideXZ.ResolveRoomSide(point, container.WallDirection, probeOffset, roomPolygons);
        }

        return IsFlipped(mode, roomSide);
    }

    // Auto turns the front away from the room: it flips only when the room lies on the right-hand (front) side.
    public static bool IsFlipped(OpeningFacingMode mode, WallSide roomSide)
    {
        switch (mode)
        {
            case OpeningFacingMode.Flipped:
                return true;
            case OpeningFacingMode.Normal:
                return false;
            default:
                return WallSide.Right == roomSide;
        }
    }

    // Same facing seen from a wall drawn the other way.
    public static OpeningFacingMode ForReversedWall(OpeningFacingMode mode)
    {
        switch (mode)
        {
            case OpeningFacingMode.Normal:
                return OpeningFacingMode.Flipped;
            case OpeningFacingMode.Flipped:
                return OpeningFacingMode.Normal;
            default:
                return OpeningFacingMode.Auto;
        }
    }

    public static OpeningFacingMode FromStoredValue(int value)
    {
        return value == (int)OpeningFacingMode.Normal || value == (int)OpeningFacingMode.Flipped
            ? (OpeningFacingMode)value
            : OpeningFacingMode.Auto;
    }
}
