// Which texture code a wall, floor or ceiling actually uses: its own code when set, else the project default.
public static class RoomTextureCodes
{
    public static string Effective(string selectedCode, string defaultCode)
    {
        if (!string.IsNullOrWhiteSpace(selectedCode))
        {
            return selectedCode.Trim();
        }

        if (!string.IsNullOrWhiteSpace(defaultCode))
        {
            return defaultCode.Trim();
        }

        return string.Empty;
    }
}
