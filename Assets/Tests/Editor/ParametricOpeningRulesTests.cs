using NUnit.Framework;

// Pins the engine-independent opening rules in LH.Core; the same file also runs in core/LH.Core.Tests.
public class ParametricOpeningRulesTests
{
    private const float Tolerance = 0.0001f;

    [Test]
    public void NormalizeProfileKey_TrimsAndUpperCasesAndTurnsBlankIntoEmpty()
    {
        Assert.That(ParametricOpeningProfiles.NormalizeProfileKey(" white_swing_door_v1 "), Is.EqualTo(ParametricOpeningProfileKeys.WhiteSwingDoor));
        Assert.That(ParametricOpeningProfiles.NormalizeProfileKey("   "), Is.EqualTo(string.Empty));
        Assert.That(ParametricOpeningProfiles.NormalizeProfileKey(null), Is.EqualTo(string.Empty));
    }

    [TestCase(ParametricOpeningProfileKeys.EntranceDoorLockset, true)]
    [TestCase(ParametricOpeningProfileKeys.SingleEntranceDoor, true)]
    [TestCase(ParametricOpeningProfileKeys.EntranceDoorSidePanel, true)]
    [TestCase(ParametricOpeningProfileKeys.WhiteGlassFrameDoor, true)]
    [TestCase(ParametricOpeningProfileKeys.WhiteSwingDoor, true)]
    [TestCase(ParametricOpeningProfileKeys.WhiteOneSlidingDoor, true)]
    [TestCase("CUSTOM_DOOR", true)]
    [TestCase(ParametricOpeningProfileKeys.PantryDoubleSwing, false)]
    [TestCase(ParametricOpeningProfileKeys.TripleSlidingPartition, false)]
    [TestCase(ParametricOpeningProfileKeys.IvoryEntranceKeypad, false)]
    [TestCase(ParametricOpeningProfileKeys.WhiteTwoPanelWindow, false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void IsDoorProfile_MatchesDoorKeysAndAnyKeyContainingDoor(string profileKey, bool expected)
    {
        Assert.That(ParametricOpeningProfiles.IsDoorProfile(profileKey), Is.EqualTo(expected));
    }

    [TestCase(ParametricOpeningProfileKeys.BalconyRailingWindow, true)]
    [TestCase(ParametricOpeningProfileKeys.WhiteTwoPanelWindow, true)]
    [TestCase(ParametricOpeningProfileKeys.ApartmentVentWindow, true)]
    [TestCase(ParametricOpeningProfileKeys.ApartmentVentWindowType2, true)]
    [TestCase(ParametricOpeningProfileKeys.ApartmentVentWindowSplit, true)]
    [TestCase(ParametricOpeningProfileKeys.ElevationSplitWindow, true)]
    [TestCase(ParametricOpeningProfileKeys.PantryDoubleSwing, false)]
    [TestCase(ParametricOpeningProfileKeys.TripleSlidingPartition, false)]
    [TestCase(ParametricOpeningProfileKeys.IvoryEntranceKeypad, false)]
    [TestCase(ParametricOpeningProfileKeys.SingleEntranceDoor, false)]
    [TestCase(null, false)]
    public void IsWindowProfile_MatchesWindowAndBalconyKeys(string profileKey, bool expected)
    {
        Assert.That(ParametricOpeningProfiles.IsWindowProfile(profileKey), Is.EqualTo(expected));
    }

    [Test]
    public void ExactProfileChecks_MatchOnlyTheirOwnKey()
    {
        Assert.That(ParametricOpeningProfiles.IsSingleEntranceDoorProfile(ParametricOpeningProfileKeys.SingleEntranceDoor), Is.True);
        Assert.That(ParametricOpeningProfiles.IsSingleEntranceDoorProfile(ParametricOpeningProfileKeys.EntranceDoorLockset), Is.False);
        Assert.That(ParametricOpeningProfiles.IsEntranceDoorSidePanelProfile(ParametricOpeningProfileKeys.EntranceDoorSidePanel), Is.True);
        Assert.That(ParametricOpeningProfiles.IsEntranceDoorSidePanelProfile(null), Is.False);
        Assert.That(ParametricOpeningProfiles.IsWhiteDoorProfile(ParametricOpeningProfileKeys.WhiteSwingDoor), Is.True);
        Assert.That(ParametricOpeningProfiles.IsWhiteDoorProfile(ParametricOpeningProfileKeys.SingleEntranceDoor), Is.False);
        Assert.That(ParametricOpeningProfiles.IsWhiteDoorProfile(" "), Is.False);
    }

    [Test]
    public void ContainsAny_IsOrdinalCaseSensitiveAndSkipsEmptyPatterns()
    {
        Assert.That(ParametricOpeningProfiles.ContainsAny("Stretch_Frame_Left_01", "Seal", "Frame_Left"), Is.True);
        Assert.That(ParametricOpeningProfiles.ContainsAny("Stretch_frame_left_01", "Frame_Left"), Is.False);
        Assert.That(ParametricOpeningProfiles.ContainsAny("Frame", string.Empty, null), Is.False);
        Assert.That(ParametricOpeningProfiles.ContainsAny(null, "Frame"), Is.False);
    }

    [TestCase(OpeningFacingMode.Flipped, WallSide.Left, true)]
    [TestCase(OpeningFacingMode.Normal, WallSide.Right, false)]
    [TestCase(OpeningFacingMode.Auto, WallSide.Right, true)]
    [TestCase(OpeningFacingMode.Auto, WallSide.Left, false)]
    [TestCase(OpeningFacingMode.Auto, WallSide.None, false)]
    [TestCase(OpeningFacingMode.Auto, WallSide.Both, false)]
    public void IsFlipped_AutoTurnsTheFrontAwayFromTheRoom(OpeningFacingMode mode, WallSide roomSide, bool expected)
    {
        Assert.That(OpeningFacing.IsFlipped(mode, roomSide), Is.EqualTo(expected));
    }

    [Test]
    public void ForReversedWallAndFromStoredValue_MapModes()
    {
        Assert.That(OpeningFacing.ForReversedWall(OpeningFacingMode.Normal), Is.EqualTo(OpeningFacingMode.Flipped));
        Assert.That(OpeningFacing.ForReversedWall(OpeningFacingMode.Flipped), Is.EqualTo(OpeningFacingMode.Normal));
        Assert.That(OpeningFacing.ForReversedWall(OpeningFacingMode.Auto), Is.EqualTo(OpeningFacingMode.Auto));
        Assert.That(OpeningFacing.FromStoredValue(1), Is.EqualTo(OpeningFacingMode.Normal));
        Assert.That(OpeningFacing.FromStoredValue(2), Is.EqualTo(OpeningFacingMode.Flipped));
        Assert.That(OpeningFacing.FromStoredValue(3), Is.EqualTo(OpeningFacingMode.Auto));
        Assert.That(OpeningFacing.FromStoredValue(-1), Is.EqualTo(OpeningFacingMode.Auto));
    }

    [Test]
    public void RailingBarLayout_KeepsPitchAndSplitsLeftoverBetweenEnds()
    {
        Assert.That(RailingBarLayout.ResolveBarCount(10f, 2f), Is.EqualTo(4));
        Assert.That(RailingBarLayout.ResolveEndGap(10f, 2f, 4), Is.EqualTo(2f).Within(Tolerance));
        Assert.That(RailingBarLayout.ResolveBarCount(9f, 2f), Is.EqualTo(4));
        Assert.That(RailingBarLayout.ResolveEndGap(9f, 2f, 4), Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(RailingBarLayout.ResolveBarCount(1.5f, 2f), Is.EqualTo(0));
        Assert.That(RailingBarLayout.ResolveBarCount(0f, 2f), Is.EqualTo(0));
        Assert.That(RailingBarLayout.ResolveEndGap(3f, 2f, 0), Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void ElevationSplitWindowGeometry_UsesThreeColumnsFromTheMinimumWidth()
    {
        Assert.That(ElevationSplitWindowGeometry.ResolveColumnCount(24f), Is.EqualTo(3));
        Assert.That(ElevationSplitWindowGeometry.ResolveColumnCount(23.99f), Is.EqualTo(2));
        Assert.That(ElevationSplitWindowGeometry.ResolveFrameDepth(2f), Is.EqualTo(0.9f).Within(Tolerance));
        Assert.That(ElevationSplitWindowGeometry.ResolveFrameDepth(-1f), Is.EqualTo(0f).Within(Tolerance));

        int threeColumns = ElevationSplitWindowGeometry.ResolveColumns(30f, out float[] centers, out float[] widths, out float[] mullions);

        Assert.That(threeColumns, Is.EqualTo(3));
        Assert.That(widths, Is.EqualTo(new[] { 6.5f, 14.8f, 6.5f }).Within(Tolerance));
        Assert.That(centers, Is.EqualTo(new[] { -11.15f, 0f, 11.15f }).Within(Tolerance));
        Assert.That(mullions, Is.EqualTo(new[] { -7.65f, 7.65f }).Within(Tolerance));

        int twoColumns = ElevationSplitWindowGeometry.ResolveColumns(20f, out centers, out widths, out mullions);

        Assert.That(twoColumns, Is.EqualTo(2));
        Assert.That(widths, Is.EqualTo(new[] { 9.15f, 9.15f }).Within(Tolerance));
        Assert.That(centers, Is.EqualTo(new[] { -4.825f, 4.825f }).Within(Tolerance));
        Assert.That(mullions, Is.EqualTo(new[] { 0f }).Within(Tolerance));
    }

    [Test]
    public void PantryDoubleSwingGeometry_SplitsTheInnerWidthBetweenTwoLeaves()
    {
        Assert.That(PantryDoubleSwingGeometry.ResolveLeafWidth(10f), Is.EqualTo(4.605f).Within(Tolerance));
        Assert.That(PantryDoubleSwingGeometry.LeafCenterX(10f, -1), Is.EqualTo(-2.3175f).Within(Tolerance));
        Assert.That(PantryDoubleSwingGeometry.LeafCenterX(10f, 1), Is.EqualTo(2.3175f).Within(Tolerance));
        Assert.That(PantryDoubleSwingGeometry.ResolveLeafHeight(20f), Is.EqualTo(19.52f).Within(Tolerance));
    }

    [Test]
    public void TripleSlidingPartitionGeometry_OverlapsEqualPanelsOnSeparateTracks()
    {
        Assert.That(TripleSlidingPartitionGeometry.ResolvePanelWidth(30f), Is.EqualTo(30.2f / 3f).Within(Tolerance));
        Assert.That(TripleSlidingPartitionGeometry.PanelCenterX(30f, 0), Is.EqualTo(-9.566667f).Within(Tolerance));
        Assert.That(TripleSlidingPartitionGeometry.PanelCenterX(30f, 2), Is.EqualTo(9.566667f).Within(Tolerance));
        Assert.That(TripleSlidingPartitionGeometry.PanelCenterZ(3f, 0), Is.EqualTo(-1f).Within(Tolerance));
    }

    [Test]
    public void IvoryEntranceGeometry_KeepsLockAtHandHeightNearTheLatchEdge()
    {
        Assert.That(IvoryEntranceGeometry.LeafWidth(9.5f), Is.EqualTo(8.44f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.LeafBottomY(21f), Is.EqualTo(-10.32f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.LeafTopY(21f), Is.EqualTo(9.97f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.LockCenterX(9.5f), Is.EqualTo(3.32f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.LockCenterY(20f) + 10f, Is.EqualTo(11f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.LockCenterY(22f) + 11f, Is.EqualTo(11f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.HingeY(21f, 0), Is.EqualTo(-8.32f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.HingeY(21f, 1), Is.EqualTo(-0.175f).Within(Tolerance));
        Assert.That(IvoryEntranceGeometry.HingeY(21f, 2), Is.EqualTo(7.97f).Within(Tolerance));
    }
}
