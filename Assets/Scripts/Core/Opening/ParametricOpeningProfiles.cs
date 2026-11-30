using System;

// Profile key and part name checks shared by the parametric opening size, transform and material rules.
// Profile keys are expected in NormalizeProfileKey form; every check is null-safe.
public static class ParametricOpeningProfiles
{
    public static string NormalizeProfileKey(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToUpperInvariant();
    }

    public static bool IsDoorProfile(string activeProfileKey)
    {
        return string.Equals(activeProfileKey, ParametricOpeningProfileKeys.EntranceDoorLockset, StringComparison.Ordinal) ||
               string.Equals(activeProfileKey, ParametricOpeningProfileKeys.SingleEntranceDoor, StringComparison.Ordinal) ||
               string.Equals(activeProfileKey, ParametricOpeningProfileKeys.EntranceDoorSidePanel, StringComparison.Ordinal) ||
               string.Equals(activeProfileKey, ParametricOpeningProfileKeys.WhiteGlassFrameDoor, StringComparison.Ordinal) ||
               (!string.IsNullOrEmpty(activeProfileKey) && activeProfileKey.Contains("DOOR"));
    }

    public static bool IsSingleEntranceDoorProfile(string activeProfileKey)
    {
        return string.Equals(activeProfileKey, ParametricOpeningProfileKeys.SingleEntranceDoor, StringComparison.Ordinal);
    }

    public static bool IsEntranceDoorSidePanelProfile(string activeProfileKey)
    {
        return string.Equals(activeProfileKey, ParametricOpeningProfileKeys.EntranceDoorSidePanel, StringComparison.Ordinal);
    }

    public static bool IsWindowProfile(string activeProfileKey)
    {
        return string.Equals(activeProfileKey, ParametricOpeningProfileKeys.BalconyRailingWindow, StringComparison.Ordinal) ||
               string.Equals(activeProfileKey, ParametricOpeningProfileKeys.WhiteTwoPanelWindow, StringComparison.Ordinal) ||
               (!string.IsNullOrEmpty(activeProfileKey) &&
                (activeProfileKey.Contains("WINDOW") || activeProfileKey.Contains("BALCONY")));
    }

    public static bool IsWhiteDoorProfile(string activeProfileKey)
    {
        return !string.IsNullOrWhiteSpace(activeProfileKey) &&
               activeProfileKey.IndexOf("WHITE_", StringComparison.Ordinal) >= 0;
    }

    // True when value contains any non-empty pattern (ordinal, case-sensitive).
    public static bool ContainsAny(string value, params string[] patterns)
    {
        if (string.IsNullOrEmpty(value) || patterns == null)
        {
            return false;
        }

        for (int i = 0; i < patterns.Length; i++)
        {
            if (!string.IsNullOrEmpty(patterns[i]) &&
                value.IndexOf(patterns[i], StringComparison.Ordinal) >= 0)
            {
                return true;
            }
        }

        return false;
    }
}
