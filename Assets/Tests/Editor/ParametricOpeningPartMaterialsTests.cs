using NUnit.Framework;

// Pins which door and window parts the profiles repaint; the same file also runs in core/LH.Core.Tests.
public class ParametricOpeningPartMaterialsTests
{
    [TestCase(ParametricOpeningProfileKeys.WhiteTwoPanelWindow, true)]
    [TestCase(ParametricOpeningProfileKeys.SingleEntranceDoor, true)]
    [TestCase(ParametricOpeningProfileKeys.WhiteSwingDoor, true)]
    [TestCase(ParametricOpeningProfileKeys.ApartmentVentWindow, false)]
    [TestCase(ParametricOpeningProfileKeys.BalconyRailingWindow, false)]
    [TestCase(ParametricOpeningProfileKeys.IvoryEntranceKeypad, false)]
    [TestCase("", false)]
    public void ShouldApply_DoorsAndTheWhiteTwoPanelWindow(string profileKey, bool expected)
    {
        Assert.That(ParametricOpeningPartMaterials.ShouldApply(profileKey), Is.EqualTo(expected));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_Frame_Top", profileKey) != null, Is.EqualTo(expected));
    }

    [Test]
    public void WhiteWindow_GlassIsSeeThroughAndPrefersTheProjectMaterial()
    {
        ParametricOpeningPartMaterial glass = ParametricOpeningPartMaterials.Resolve("Stretch_DoorPanel_LeftGlass", ParametricOpeningProfileKeys.WhiteTwoPanelWindow);

        Assert.That(glass.Name, Is.EqualTo("WhiteWindow_ClearGlass"));
        Assert.That(glass.Transparent, Is.True);
        Assert.That(glass.A, Is.EqualTo(0.28f));
        Assert.That(glass.ResourcePath, Is.EqualTo(ParametricOpeningPartMaterials.WhiteWindowClearGlassResourcePath));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Fixed_Handle", ParametricOpeningProfileKeys.WhiteTwoPanelWindow).Name, Is.EqualTo("WhiteWindow_SatinMetal"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_Frame_Top", ParametricOpeningProfileKeys.WhiteTwoPanelWindow).Name, Is.EqualTo("WhiteWindow_Frame"));
    }

    [Test]
    public void WhiteDoors_AreSeeThroughAndCastNoShadows()
    {
        string profile = ParametricOpeningProfileKeys.WhiteSwingDoor;

        Assert.That(ParametricOpeningPartMaterials.Resolve("Fixed_Handle_Lever", profile).Name, Is.EqualTo("WhiteDoor_SatinMetal"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_Seal_Left", profile).Name, Is.EqualTo("WhiteDoor_LightSeal"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_Frame_Left", profile).Name, Is.EqualTo("WhiteDoor_Frame"));
        ParametricOpeningPartMaterial panel = ParametricOpeningPartMaterials.Resolve("Stretch_DoorSlab", profile);
        Assert.That(panel.Name, Is.EqualTo("WhiteDoor_Panel"));
        Assert.That(panel.Transparent, Is.True);
        Assert.That(panel.A, Is.EqualTo(0.35f));
        Assert.That(ParametricOpeningPartMaterials.CastsShadows(profile), Is.False);
        Assert.That(ParametricOpeningPartMaterials.CastsShadows(ParametricOpeningProfileKeys.SingleEntranceDoor), Is.True);
    }

    [Test]
    public void EntranceDoors_PaintHardwareAndPanelsAndOnlyE003HasALightFrame()
    {
        string single = ParametricOpeningProfileKeys.SingleEntranceDoor;
        string lockset = ParametricOpeningProfileKeys.EntranceDoorLockset;

        Assert.That(ParametricOpeningPartMaterials.Resolve("Fixed_Keypad", lockset).Name, Is.EqualTo("EntranceDoor_KeypadBlack"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Fixed_InnerLock_Body", single).Name, Is.EqualTo("EntranceDoor_KeypadBlack"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Fixed_InnerLock_Handle", single).Name, Is.EqualTo("EntranceDoor_BrushedMetal"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_DoorSlab_MainPanel", lockset).Name, Is.EqualTo("EntranceDoor_DarkMainPanel"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_VerticalAccent_LeftPanel", lockset).Name, Is.EqualTo("EntranceDoor_LightSidePanel"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_Frame_Left", single).Name, Is.EqualTo("EntranceDoor_GreyWhiteFrame"));
        Assert.That(ParametricOpeningPartMaterials.Resolve("Stretch_Frame_Left", lockset).Name, Is.EqualTo("EntranceDoor_DarkTrim"));
        ParametricOpeningPartMaterial other = ParametricOpeningPartMaterials.Resolve("Stretch_Something", lockset);
        Assert.That(other.Name, Is.EqualTo("EntranceDoor_DefaultGray"));
        Assert.That(other.Transparent, Is.False);
        Assert.That(other.ResourcePath, Is.Empty);
    }
}
