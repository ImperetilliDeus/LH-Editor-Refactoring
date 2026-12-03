using System;
using static ParametricOpeningProfiles;

// A material a door or window profile gives one of its parts, in place of the prefab's own: a gamma-space colour
// with alpha, metallic and smoothness as URP Lit takes them, and whether it blends see-through. ResourcePath, when
// set, names a project material to use first.
public sealed class ParametricOpeningPartMaterial
{
    public string Name = string.Empty;
    public float R;
    public float G;
    public float B;
    public float A = 1f;
    public float Metallic;
    public float Smoothness;
    public bool Transparent;
    public string ResourcePath = string.Empty;
}

// Which parts doors and the white two-panel window repaint, by part name. The editor turns these into materials
// (ParametricOpeningMaterialRules); the web 3D view paints the exported model's parts with them.
public static class ParametricOpeningPartMaterials
{
    public const string WhiteWindowClearGlassResourcePath = "OpeningMaterials/WhiteWindow_ClearGlass";

    // White doors (S002, F002) let the character pass, so they are drawn see-through like F003 and S005.
    // Near-white panels need a lower alpha than F001's wood tone to read as see-through.
    private const float WhiteDoorAlpha = 0.35f;

    public static bool ShouldApply(string profileKey)
    {
        return IsDoorProfile(profileKey) ||
               string.Equals(profileKey, ParametricOpeningProfileKeys.WhiteTwoPanelWindow, StringComparison.Ordinal);
    }

    // See-through parts must not cast solid shadows.
    public static bool CastsShadows(string profileKey)
    {
        return !(IsDoorProfile(profileKey) && IsWhiteDoorProfile(profileKey));
    }

    // The part's material, or null when the profile keeps the prefab's materials.
    public static ParametricOpeningPartMaterial Resolve(string partName, string profileKey)
    {
        if (string.Equals(profileKey, ParametricOpeningProfileKeys.WhiteTwoPanelWindow, StringComparison.Ordinal))
        {
            return ResolveWindow(partName);
        }

        if (IsDoorProfile(profileKey))
        {
            return IsWhiteDoorProfile(profileKey)
                ? ResolveWhiteDoor(partName)
                : ResolveEntranceDoor(partName, profileKey);
        }

        return null;
    }

    private static ParametricOpeningPartMaterial ResolveWindow(string partName)
    {
        if (ContainsAny(partName, "Glass"))
        {
            ParametricOpeningPartMaterial glass = Transparent("WhiteWindow_ClearGlass", 0.78f, 0.9f, 0.96f, 0.28f, 0.0f, 0.9f);
            glass.ResourcePath = WhiteWindowClearGlassResourcePath;
            return glass;
        }

        if (ContainsAny(partName, "Handle"))
        {
            return Opaque("WhiteWindow_SatinMetal", 0.68f, 0.69f, 0.66f, 0.35f, 0.45f);
        }

        return Opaque("WhiteWindow_Frame", 0.88f, 0.86f, 0.78f, 0.0f, 0.38f);
    }

    private static ParametricOpeningPartMaterial ResolveWhiteDoor(string partName)
    {
        if (ContainsAny(partName, "Handle", "Knob", "Hinge", "Threshold", "Guide", "Rail"))
        {
            return Transparent("WhiteDoor_SatinMetal", 0.68f, 0.69f, 0.66f, WhiteDoorAlpha, 0.35f, 0.42f);
        }

        if (ContainsAny(partName, "Seal", "RecessLine", "Trim", "Mullion"))
        {
            return Transparent("WhiteDoor_LightSeal", 0.72f, 0.73f, 0.69f, WhiteDoorAlpha, 0.0f, 0.38f);
        }

        if (ContainsAny(partName, "Frame"))
        {
            return Transparent("WhiteDoor_Frame", 0.91f, 0.90f, 0.84f, WhiteDoorAlpha, 0.0f, 0.36f);
        }

        return Transparent("WhiteDoor_Panel", 0.86f, 0.85f, 0.79f, WhiteDoorAlpha, 0.0f, 0.42f);
    }

    private static ParametricOpeningPartMaterial ResolveEntranceDoor(string partName, string profileKey)
    {
        // The inner lock body is black like the keypad, as on E004; its handle is brushed metal.
        if (ContainsAny(partName, "Keypad", "InnerLock_Body"))
        {
            return Opaque("EntranceDoor_KeypadBlack", 0.04f, 0.045f, 0.05f, 0.25f, 0.65f);
        }

        if (ContainsAny(partName, "Lock", "Handle", "Hinge", "DoorPlaque", "TopCloser", "Threshold"))
        {
            return Opaque("EntranceDoor_BrushedMetal", 0.63f, 0.66f, 0.66f, 0.65f, 0.42f);
        }

        if (ContainsAny(partName, "DoorSlab_MainPanel"))
        {
            return Opaque("EntranceDoor_DarkMainPanel", 0.31f, 0.31f, 0.30f, 0.15f, 0.48f);
        }

        if (ContainsAny(partName, "VerticalAccent_LeftPanel"))
        {
            return Opaque("EntranceDoor_LightSidePanel", 0.70f, 0.71f, 0.69f, 0.2f, 0.38f);
        }

        // E003 has a light grey-white frame; the other entrance doors keep the dark one.
        if (ContainsAny(partName, "Frame") &&
            string.Equals(profileKey, ParametricOpeningProfileKeys.SingleEntranceDoor, StringComparison.Ordinal))
        {
            return Opaque("EntranceDoor_GreyWhiteFrame", 0.85f, 0.85f, 0.83f, 0.0f, 0.35f);
        }

        if (ContainsAny(partName, "Frame", "Seal", "VerticalTrim", "RecessLine"))
        {
            return Opaque("EntranceDoor_DarkTrim", 0.12f, 0.125f, 0.12f, 0.25f, 0.35f);
        }

        return Opaque("EntranceDoor_DefaultGray", 0.55f, 0.56f, 0.55f, 0.1f, 0.35f);
    }

    private static ParametricOpeningPartMaterial Opaque(string name, float r, float g, float b, float metallic, float smoothness)
    {
        return new ParametricOpeningPartMaterial { Name = name, R = r, G = g, B = b, A = 1f, Metallic = metallic, Smoothness = smoothness };
    }

    private static ParametricOpeningPartMaterial Transparent(string name, float r, float g, float b, float a, float metallic, float smoothness)
    {
        return new ParametricOpeningPartMaterial { Name = name, R = r, G = g, B = b, A = a, Metallic = metallic, Smoothness = smoothness, Transparent = true };
    }
}
