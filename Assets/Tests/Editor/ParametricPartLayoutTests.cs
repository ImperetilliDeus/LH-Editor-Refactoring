using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the LH.Core parametric part layout rules; the same file also runs in core/LH.Core.Tests.
public class ParametricPartLayoutTests
{
    private const float Tolerance = 0.0001f;
    private const float MinSize = 0.01f;

    private static readonly Vector3 Reference = new Vector3(4f, 2f, 1f);
    private static readonly Vector3 Target = new Vector3(8f, 3f, 2f);
    private static readonly Vector3 Ratio = new Vector3(2f, 1.5f, 2f);

    private static ParametricPartSnapshot MakePart()
    {
        ParametricPartSnapshot part = default;
        part.name = "Part";
        part.localPosition = new Vector3(1f, 0.5f, 0.25f);
        part.localScale = Vector3.one;
        part.size = Vector3.one;
        return part;
    }

    private static void Resolve(ParametricPartSnapshot part, out Vector3 position, out Vector3 scale)
    {
        ParametricPartStretch.Resolve(part, Reference, Target, Ratio, MinSize, out position, out scale);
    }

    private static ParametricPartSnapshot MakeBar(float x)
    {
        return MakeNamed("Railing_Bar", x);
    }

    private static ParametricPartSnapshot MakeNamed(string name, float x)
    {
        ParametricPartSnapshot part = default;
        part.name = name;
        part.localPosition = new Vector3(x, 0f, 0f);
        return part;
    }

    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance));
        Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance));
        Assert.That(actual.z, Is.EqualTo(expected.z).Within(Tolerance));
    }

    [Test]
    public void ScaleForSize_ScalesByTargetOverAuthoredSizePerAxis()
    {
        ParametricPartSnapshot part = MakePart();
        part.localScale = new Vector3(2f, 1f, 0.5f);
        part.size = new Vector3(1f, 2f, 0.25f);

        Vector3 scale = ParametricPartStretch.ScaleForSize(part, new Vector3(3f, 4f, 0.5f), MinSize);

        AssertVector(new Vector3(6f, 2f, 1f), scale);
    }

    [Test]
    public void ScaleForSize_UsesMinimumSizeForZeroSizes()
    {
        ParametricPartSnapshot part = MakePart();
        part.localScale = new Vector3(2f, 1f, 0.5f);
        part.size = new Vector3(1f, 2f, 0f);

        Vector3 scale = ParametricPartStretch.ScaleForSize(part, new Vector3(0f, 4f, 0.5f), MinSize);

        // x: zero target -> 2 * 0.01 / 1; z: zero authored size -> 0.5 * 0.5 / 0.01.
        AssertVector(new Vector3(0.02f, 2f, 25f), scale);
    }

    [Test]
    public void Resolve_NonStretchingPartKeepsScale()
    {
        Resolve(MakePart(), out Vector3 position, out Vector3 scale);

        AssertVector(Vector3.one, scale);
    }

    [Test]
    public void Resolve_DefaultAnchorScalesXPositionEvenWithoutStretch()
    {
        Resolve(MakePart(), out Vector3 position, out Vector3 scale);

        Assert.That(position.x, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void Resolve_DefaultAnchorKeepsYAndZPositionUnlessStretching()
    {
        Resolve(MakePart(), out Vector3 position, out Vector3 scale);

        Assert.That(position.y, Is.EqualTo(0.5f).Within(Tolerance));
        Assert.That(position.z, Is.EqualTo(0.25f).Within(Tolerance));

        ParametricPartSnapshot stretching = MakePart();
        stretching.stretchY = true;
        stretching.stretchZ = true;
        Resolve(stretching, out position, out scale);

        Assert.That(position.y, Is.EqualTo(0.75f).Within(Tolerance));
        Assert.That(position.z, Is.EqualTo(0.5f).Within(Tolerance));
        Assert.That(scale.y, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(scale.z, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void Resolve_MultiplicativeStretchScalesByRatio()
    {
        ParametricPartSnapshot part = MakePart();
        part.localScale = new Vector3(2f, 1f, 1f);
        part.stretchX = true;

        Resolve(part, out Vector3 position, out Vector3 scale);

        Assert.That(scale.x, Is.EqualTo(4f).Within(Tolerance));
        Assert.That(scale.y, Is.EqualTo(1f).Within(Tolerance));
    }

    [Test]
    public void Resolve_AdditiveStretchAddsSizeDifference()
    {
        ParametricPartSnapshot part = MakePart();
        part.stretchX = true;
        part.additiveStretchX = true;

        Resolve(part, out Vector3 position, out Vector3 scale);

        // desired size = 1 + 8 - 4 = 5 on an authored size of 1.
        Assert.That(scale.x, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(position.x, Is.EqualTo(2f).Within(Tolerance));
    }

    [Test]
    public void Resolve_NegativeAnchorKeepsLeftEdgeGluedToOpeningEdge()
    {
        ParametricPartSnapshot part = MakePart();
        part.anchorX = AxisAnchor.Negative;

        Resolve(part, out Vector3 position, out Vector3 scale);

        // Authored gap to the left edge is 2.5; the new left edge sits at -4 + 2.5 = -1.5.
        Assert.That(position.x, Is.EqualTo(-1f).Within(Tolerance));
    }

    [Test]
    public void Resolve_PositiveAnchorKeepsRightEdgeGluedToOpeningEdge()
    {
        ParametricPartSnapshot part = MakePart();
        part.anchorX = AxisAnchor.Positive;

        Resolve(part, out Vector3 position, out Vector3 scale);

        // Authored gap to the right edge is 0.5; the new right edge sits at 4 - 0.5 = 3.5.
        Assert.That(position.x, Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void Resolve_NegativeAnchorUsesStretchedSize()
    {
        ParametricPartSnapshot part = MakePart();
        part.anchorX = AxisAnchor.Negative;
        part.stretchX = true;

        Resolve(part, out Vector3 position, out Vector3 scale);

        // Size doubles to 2: center = -4 + 2.5 + 1.
        Assert.That(scale.x, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(position.x, Is.EqualTo(-0.5f).Within(Tolerance));
    }

    [Test]
    public void Resolve_AnchorsApplyToYAxisToo()
    {
        ParametricPartSnapshot part = MakePart();
        part.anchorY = AxisAnchor.Negative;

        Resolve(part, out Vector3 position, out Vector3 scale);

        // -1.5 + (0.5 - 0.5 + 1) + 0.5
        Assert.That(position.y, Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void Resolve_ProportionalAnchorScalesPositionWithoutStretch()
    {
        ParametricPartSnapshot part = MakePart();
        part.anchorY = AxisAnchor.Proportional;
        part.anchorZ = AxisAnchor.Proportional;

        Resolve(part, out Vector3 position, out Vector3 scale);

        Assert.That(position.y, Is.EqualTo(0.75f).Within(Tolerance));
        Assert.That(position.z, Is.EqualTo(0.5f).Within(Tolerance));
        AssertVector(Vector3.one, scale);
    }

    [Test]
    public void VentWindow_ResolveBladeCountClampsAtBothEnds()
    {
        Assert.That(ApartmentVentWindowOpeningLayout.ResolveBladeCount(new Vector3(2f, 0.5f, 0.3f), MinSize), Is.EqualTo(3));
        Assert.That(ApartmentVentWindowOpeningLayout.ResolveBladeCount(new Vector3(2f, 50f, 0.3f), MinSize), Is.EqualTo(ApartmentVentWindowOpeningLayout.MaxBladeCount));
        Assert.That(ApartmentVentWindowOpeningLayout.MaxBladeCount, Is.EqualTo(36));
    }

    [Test]
    public void VentWindow_ResolveBladeCountGrowsWithHeight()
    {
        // inner 2.52, blade area 2.36, floor(2.36 / 0.38) + 1.
        Assert.That(ApartmentVentWindowOpeningLayout.ResolveBladeCount(new Vector3(2f, 3f, 0.3f), MinSize), Is.EqualTo(7));
    }

    [Test]
    public void VentWindow_BuildEmitsPartsInDocumentedOrder()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowOpeningLayout.Build(new Vector3(2f, 3f, 0.3f), MinSize, output);

        Assert.That(output.Count, Is.EqualTo(4 + 5 + 36 + 2));
        Assert.That(output[0].name, Is.EqualTo("Fixed_Frame_Left"));
        Assert.That(output[3].name, Is.EqualTo("Stretch_Frame_Bottom"));
        Assert.That(output[4].name, Is.EqualTo("Stretch_InnerLip_Top"));
        Assert.That(output[8].name, Is.EqualTo("Stretch_Back_Mesh"));
        Assert.That(output[9].name, Is.EqualTo(ApartmentVentWindowOpeningLayout.BladeName(0)));
        Assert.That(output[44].name, Is.EqualTo(ApartmentVentWindowOpeningLayout.BladeName(35)));
        Assert.That(output[45].name, Is.EqualTo("Fixed_RightSide_Handle"));
        Assert.That(output[46].name, Is.EqualTo("Fixed_Handle_Knob"));
        Assert.That(output[9].name, Is.EqualTo("Stretch_LouverBlade_01"));
    }

    [Test]
    public void VentWindow_BuildShowsOnlyActiveBladesTilted()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowOpeningLayout.Build(new Vector3(2f, 3f, 0.3f), MinSize, output);

        const int active = 7;
        for (int i = 0; i < 36; i++)
        {
            ParametricPartPlacement blade = output[9 + i];
            Assert.That(blade.visibility, Is.EqualTo(i < active ? ParametricPartVisibility.Show : ParametricPartVisibility.Hide), "blade " + i);
            Assert.That(blade.rotation, Is.EqualTo(ParametricPartRotation.Euler));
            AssertVector(new Vector3(-18f, 0f, 0f), blade.eulerAngles);
        }

        Assert.That(output[45].visibility, Is.EqualTo(ParametricPartVisibility.Keep));
        Assert.That(output[46].visibility, Is.EqualTo(ParametricPartVisibility.Keep));
        Assert.That(output[46].rotation, Is.EqualTo(ParametricPartRotation.Original));
    }

    [Test]
    public void VentWindow_BuildPlacesFirstBladeAndHandle()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowOpeningLayout.Build(new Vector3(2f, 3f, 0.3f), MinSize, output);

        // blade area 2.36: first blade y = -1.18 + 0.09; width = 2 - 0.48 - 0.12.
        AssertVector(new Vector3(0f, -1.09f, -0.15f + 0.26f * 0.22f), output[9].position);
        AssertVector(new Vector3(1.4f, 0.18f, 0.26f), output[9].size);
        AssertVector(new Vector3(1.05f, 0f, 0f), output[45].position);
        AssertVector(new Vector3(0.08f, 1.92f, 0.12f), output[45].size);
    }

    [Test]
    public void SplitVent_ResolveBladeCountFollowsSectionHeight()
    {
        Assert.That(ApartmentVentWindowSplitOpeningLayout.ResolveBladeCount(new Vector3(2f, 1f, 0.3f)), Is.EqualTo(3));
        // section 3.325 -> usable about 2.509, 3.58 pitches -> 3 + 1.
        Assert.That(ApartmentVentWindowSplitOpeningLayout.ResolveBladeCount(new Vector3(2f, 8f, 0.3f)), Is.EqualTo(4));
    }

    [Test]
    public void SplitVent_BuildLimitsBladePlacementsToPartCounts()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowSplitOpeningLayout.Build(new Vector3(2f, 8f, 0.3f), MinSize, 2, 6, output);

        // 5 frame parts + 3 guide/mesh parts, then 2 upper and 6 lower blades, then 2 hinges.
        Assert.That(output.Count, Is.EqualTo(8 + 2 + 6 + 2));
        for (int i = 0; i < 2; i++)
        {
            ParametricPartPlacement blade = output[8 + i];
            Assert.That(blade.name, Is.EqualTo(ApartmentVentWindowSplitGeometry.BladeName(ApartmentVentWindowSplitGeometry.UpperBladePrefix, i)));
            Assert.That(blade.visibility, Is.EqualTo(ParametricPartVisibility.Show));
        }

        for (int i = 0; i < 6; i++)
        {
            ParametricPartPlacement blade = output[10 + i];
            Assert.That(blade.name, Is.EqualTo(ApartmentVentWindowSplitGeometry.BladeName(ApartmentVentWindowSplitGeometry.LowerBladePrefix, i)));
            Assert.That(blade.visibility, Is.EqualTo(i < 4 ? ParametricPartVisibility.Show : ParametricPartVisibility.Hide), "lower " + i);
            Assert.That(blade.rotation, Is.EqualTo(ParametricPartRotation.Euler));
            AssertVector(new Vector3(-15f, 0f, 0f), blade.eulerAngles);
        }

        Assert.That(output[16].name, Is.EqualTo("Fixed_SplitHinge_Upper"));
        Assert.That(output[17].name, Is.EqualTo("Fixed_SplitHinge_Lower"));
    }

    [Test]
    public void SplitVent_BuildHidesBladesBeyondActiveCount()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowSplitOpeningLayout.Build(new Vector3(2f, 8f, 0.3f), MinSize, 6, 2, output);

        Assert.That(output.Count, Is.EqualTo(8 + 6 + 2 + 2));
        for (int i = 0; i < 6; i++)
        {
            Assert.That(output[8 + i].visibility, Is.EqualTo(i < 4 ? ParametricPartVisibility.Show : ParametricPartVisibility.Hide), "upper " + i);
        }

        Assert.That(output[14].visibility, Is.EqualTo(ParametricPartVisibility.Show));
        Assert.That(output[15].visibility, Is.EqualTo(ParametricPartVisibility.Show));
    }

    [Test]
    public void SplitVent_BuildWithoutBladePartsEmitsNoBlades()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowSplitOpeningLayout.Build(new Vector3(2f, 8f, 0.3f), MinSize, 0, 0, output);

        Assert.That(output.Count, Is.EqualTo(8 + 2));
    }

    [Test]
    public void SplitVent_BuildCentersBladeStacksInMirroredSections()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        ApartmentVentWindowSplitOpeningLayout.Build(new Vector3(2f, 8f, 0.3f), MinSize, 4, 4, output);

        // Section center 0.225 + 1.6625 = 1.8875; first blade offset -(4 - 1) * 0.7 * 0.5 = -1.05; z = -0.15 + 0.10.
        AssertVector(new Vector3(0f, 0.8375f, -0.05f), output[8].position);
        AssertVector(new Vector3(0f, -2.9375f, -0.05f), output[12].position);
        Assert.That(output[9].position.y - output[8].position.y, Is.EqualTo(0.7f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolvePitchPrefersConfiguredPitch()
    {
        List<ParametricPartSnapshot> bars = new List<ParametricPartSnapshot> { MakeBar(0f), MakeBar(0.4f) };

        Assert.That(RailingBarLayout.ResolvePitch(0.5f, bars, MinSize), Is.EqualTo(0.5f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolvePitchAveragesSpacingAndIgnoresNearZeroGaps()
    {
        List<ParametricPartSnapshot> bars = new List<ParametricPartSnapshot>
        {
            MakeBar(0f), MakeBar(0.4f), MakeBar(0.8f), MakeBar(0.8f), MakeBar(1.4f),
        };

        // Gaps 0.4, 0.4, 0 (ignored), 0.6.
        Assert.That(RailingBarLayout.ResolvePitch(0f, bars, MinSize), Is.EqualTo(1.4f / 3f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolvePitchReturnsZeroWhenUnknown()
    {
        List<ParametricPartSnapshot> single = new List<ParametricPartSnapshot> { MakeBar(0f) };
        List<ParametricPartSnapshot> stacked = new List<ParametricPartSnapshot> { MakeBar(1f), MakeBar(1f) };

        Assert.That(RailingBarLayout.ResolvePitch(0f, single, MinSize), Is.EqualTo(0f).Within(Tolerance));
        Assert.That(RailingBarLayout.ResolvePitch(0f, stacked, MinSize), Is.EqualTo(0f).Within(Tolerance));
        Assert.That(RailingBarLayout.ResolvePitch(0f, new List<ParametricPartSnapshot>(), MinSize), Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolveBoundsWithoutPostsSpansTargetWidth()
    {
        List<ParametricPartSnapshot> parts = new List<ParametricPartSnapshot> { MakeNamed("Railing_Top_Rail", 0.2f) };

        RailingBarLayout.ResolveBounds(parts, 2f, 3f, out float left, out float right);

        Assert.That(left, Is.EqualTo(-3f).Within(Tolerance));
        Assert.That(right, Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolveBoundsKeepsPostDistanceFromOpeningEdges()
    {
        List<ParametricPartSnapshot> parts = new List<ParametricPartSnapshot>
        {
            MakeNamed("Railing_Left_Post", -1.5f),
            MakeNamed("Railing_Right_Post", 1.4f),
        };

        RailingBarLayout.ResolveBounds(parts, 2f, 3f, out float left, out float right);

        // Left post is 0.5 from the left edge, right post 0.6 from the right edge.
        Assert.That(left, Is.EqualTo(-2.5f).Within(Tolerance));
        Assert.That(right, Is.EqualTo(2.4f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolveBoundsLastMatchingPostWins()
    {
        List<ParametricPartSnapshot> parts = new List<ParametricPartSnapshot>
        {
            MakeNamed("Railing_Left_Post_A", -1.5f),
            MakeNamed("Railing_Left_Post_B", -1f),
        };

        RailingBarLayout.ResolveBounds(parts, 2f, 3f, out float left, out float right);

        Assert.That(left, Is.EqualTo(-2f).Within(Tolerance));
        Assert.That(right, Is.EqualTo(3f).Within(Tolerance));
    }

    [Test]
    public void Railing_ResolveBarXOffsetsByEndGapAndPitch()
    {
        Assert.That(RailingBarLayout.ResolveBarX(-2.5f, 0.3f, 0.5f, 0), Is.EqualTo(-2.2f).Within(Tolerance));
        Assert.That(RailingBarLayout.ResolveBarX(-2.5f, 0.3f, 0.5f, 3), Is.EqualTo(-0.7f).Within(Tolerance));
    }

    // Model +Y is the exterior (Unity -Z after the Blender-axes root rotation), which auto facing turns away from the room.
    [TestCase(0.5f)]
    [TestCase(1f)]
    [TestCase(1.5f)]
    public void SingleEntranceDoor_KeypadLockAndPlaqueAreOnTheExteriorAndCloserInside(float depth)
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        EntranceDoorOpeningLayout.BuildSingleEntranceDoor(new Vector3(9.5f, depth, 21f), MinSize, output);

        ParametricPartPlacement leaf = FindPlacement(output, "Stretch_DoorLeaf_Center");
        float leafExteriorY = leaf.position.y + leaf.size.y * 0.5f;
        Assert.That(leaf.position.y, Is.GreaterThan(0f));
        foreach (string name in new[] { "Fixed_Lock_BackPlate", "Fixed_Lock_Keypad", "Fixed_Lock_LowerCover", "Fixed_ExteriorHandle_Bar", "Fixed_DoorPlaque_Upper" })
        {
            ParametricPartPlacement part = FindPlacement(output, name);
            Assert.That(part.position.y - part.size.y * 0.5f, Is.GreaterThanOrEqualTo(leafExteriorY - Tolerance), name);
        }

        foreach (string name in new[] { "Fixed_TopCloser_RightBlock" })
        {
            Assert.That(FindPlacement(output, name).position.y, Is.LessThan(-depth * 0.5f), name);
        }
    }

    [TestCase(8f)]
    [TestCase(11f)]
    public void SingleEntranceDoor_LockAndHandleStayOnTheLeaf(float width)
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        EntranceDoorOpeningLayout.BuildSingleEntranceDoor(new Vector3(width, 1f, 21f), MinSize, output);

        ParametricPartPlacement leaf = FindPlacement(output, "Stretch_DoorLeaf_Center");
        float leafLeft = leaf.position.x - leaf.size.x * 0.5f;
        float leafRight = leaf.position.x + leaf.size.x * 0.5f;
        foreach (string name in new[] { "Fixed_Lock_BackPlate", "Fixed_ExteriorHandle_Bar", "Fixed_InnerLock_Body", "Fixed_InnerLock_Handle", "Fixed_DoorPlaque_Upper" })
        {
            ParametricPartPlacement part = FindPlacement(output, name);
            Assert.That(part.position.x - part.size.x * 0.5f, Is.GreaterThan(leafLeft), name);
            Assert.That(part.position.x + part.size.x * 0.5f, Is.LessThan(leafRight), name);
        }
    }

    [Test]
    public void SingleEntranceDoor_ExteriorHandleStandsUprightUnderTheKeypadAndFbxHandleAndHingesAreHidden()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        EntranceDoorOpeningLayout.BuildSingleEntranceDoor(new Vector3(9.5f, 1f, 21f), MinSize, output);

        ParametricPartPlacement plate = FindPlacement(output, "Fixed_Lock_BackPlate");
        ParametricPartPlacement keypad = FindPlacement(output, "Fixed_Lock_Keypad");
        ParametricPartPlacement handle = FindPlacement(output, "Fixed_ExteriorHandle_Bar");
        Assert.That(handle.position.x, Is.EqualTo(plate.position.x).Within(Tolerance), "centred on the lock plate");
        Assert.That(handle.size.z, Is.GreaterThan(handle.size.x * 3f), "upright");
        Assert.That(handle.position.z + handle.size.z * 0.5f, Is.LessThan(keypad.position.z - keypad.size.z * 0.5f), "below the keypad");
        Assert.That(handle.position.z - handle.size.z * 0.5f, Is.GreaterThan(plate.position.z - plate.size.z * 0.5f), "on the plate");
        Assert.That(handle.visibility, Is.EqualTo(ParametricPartVisibility.Show));
        foreach (string name in new[] { "Fixed_Handle_RoundHub", "Fixed_Handle_Lever", "Fixed_Hinge_Cylinder_01", "Fixed_Hinge_Cylinder_03", "Fixed_Hinge_Cap_02" })
        {
            Assert.That(FindPlacement(output, name).visibility, Is.EqualTo(ParametricPartVisibility.Hide), name);
        }
    }

    // As on E004: an inner lock body on the room side of the leaf with an upright handle in front of it, dropped a
    // little, opposite the keypad.
    [TestCase(0.5f)]
    [TestCase(1.5f)]
    public void SingleEntranceDoor_InnerLockAndUprightHandleAreOnTheRoomSide(float depth)
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        EntranceDoorOpeningLayout.BuildSingleEntranceDoor(new Vector3(9.5f, depth, 21f), MinSize, output);

        ParametricPartPlacement leaf = FindPlacement(output, "Stretch_DoorLeaf_Center");
        float leafInteriorY = leaf.position.y - leaf.size.y * 0.5f;
        ParametricPartPlacement body = FindPlacement(output, "Fixed_InnerLock_Body");
        ParametricPartPlacement handle = FindPlacement(output, "Fixed_InnerLock_Handle");
        ParametricPartPlacement keypadLock = FindPlacement(output, "Fixed_Lock_BackPlate");
        Assert.That(body.position.y + body.size.y * 0.5f, Is.EqualTo(leafInteriorY).Within(Tolerance), "the body sits on the leaf's room face");
        Assert.That(handle.position.y + handle.size.y * 0.5f, Is.EqualTo(body.position.y - body.size.y * 0.5f).Within(Tolerance), "the handle sits on the body");
        Assert.That(handle.size.z, Is.GreaterThan(handle.size.x * 5f), "the handle is upright");
        Assert.That(body.position.x, Is.EqualTo(keypadLock.position.x).Within(Tolerance));
        Assert.That(handle.position.z, Is.LessThan(body.position.z));
    }

    [Test]
    public void WhiteSwingDoor_HidesTheCylinderHinges()
    {
        List<ParametricPartPlacement> output = new List<ParametricPartPlacement>();

        WhiteDoorOpeningLayout.BuildSwingDoor(new Vector3(9f, 0.8f, 21f), MinSize, output);

        for (int i = 1; i <= 3; i++)
        {
            Assert.That(FindPlacement(output, $"Fixed_Hinge_Cylinder_{i:00}").visibility, Is.EqualTo(ParametricPartVisibility.Hide));
        }

        Assert.That(FindPlacement(output, "Stretch_DoorPanel_MainPanel").visibility, Is.EqualTo(ParametricPartVisibility.Keep));
    }

    private static ParametricPartPlacement FindPlacement(List<ParametricPartPlacement> output, string name)
    {
        int index = output.FindIndex(placement => placement.name == name);
        Assert.That(index, Is.GreaterThanOrEqualTo(0), "Missing part " + name);
        return output[index];
    }
}
