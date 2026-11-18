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
