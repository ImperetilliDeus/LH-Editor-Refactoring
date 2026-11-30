using System;

// One door or window on a wall line: the state WallOpening holds and layout snapshots copy. It is a value
// type, so editing a copy never changes the opening it came from.
[Serializable]
public struct OpeningData
{
    public OpeningPlacementType type;
    public string doorTypeKey;
    public string windowTypeKey;
    public bool doorOpensRight;
    public bool doorVerticalFlip;
    public OpeningFacingMode facingMode;
    public float centerDistance;
    public float width;
    public float height;
    public float depth;
    public float bottomY;

    // Door-only fields are cleared for windows and the window key for doors. facingMode is left unchanged.
    public void Initialize(
        OpeningPlacementType openingType,
        string openingDoorTypeKey,
        string openingWindowTypeKey,
        bool openingDoorOpensRight,
        bool openingDoorVerticalFlip,
        float openingCenterDistance,
        float openingWidth,
        float openingHeight,
        float openingDepth,
        float openingBottomY)
    {
        type = openingType;
        doorTypeKey = openingType == OpeningPlacementType.Door
            ? openingDoorTypeKey ?? string.Empty
            : string.Empty;
        windowTypeKey = openingType == OpeningPlacementType.Window
            ? openingWindowTypeKey ?? string.Empty
            : string.Empty;
        doorOpensRight = openingType == OpeningPlacementType.Door && openingDoorOpensRight;
        doorVerticalFlip = openingType == OpeningPlacementType.Door && openingDoorVerticalFlip;
        centerDistance = openingCenterDistance;
        width = openingWidth;
        height = openingHeight;
        depth = openingDepth;
        bottomY = openingBottomY;
    }

    public void SetDoorTypeKey(string value)
    {
        doorTypeKey = type == OpeningPlacementType.Door
            ? value ?? string.Empty
            : string.Empty;
    }

    public void SetWindowTypeKey(string value)
    {
        windowTypeKey = type == OpeningPlacementType.Window
            ? value ?? string.Empty
            : string.Empty;
    }

    public void SetDoorOpensRight(bool value)
    {
        doorOpensRight = type == OpeningPlacementType.Door && value;
    }

    public void SetDoorVerticalFlip(bool value)
    {
        doorVerticalFlip = type == OpeningPlacementType.Door && value;
    }
}
