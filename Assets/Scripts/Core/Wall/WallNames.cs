// Names the editor gives scene objects, which the legacy export reads: wall roots are numbered in order, so the
// legacy wall id of a root is its 1-based position, and rooms are numbered as they are created.
public static class WallNames
{
    public const string RootPrefix = "wall";

    // "wall01", "wall02", ...; the number is padded to at least two digits and to the digits of the root count.
    public static string RootName(int index, int rootCount)
    {
        int digits = System.Math.Max(2, rootCount.ToString().Length);
        return RootPrefix + (index + 1).ToString().PadLeft(digits, '0');
    }

    public static string RoomObjectName(int roomIndex)
    {
        return "Room_" + roomIndex;
    }
}
