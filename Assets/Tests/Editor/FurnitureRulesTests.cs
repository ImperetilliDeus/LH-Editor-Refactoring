using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Pins the backend rules for furniture defects, catalog codes, placement maths and room membership; the same file
// also runs in core/LH.Core.Tests.
public class FurnitureRulesTests
{
    private const float Tolerance = 1e-4f;

    private static FurnitureDefectCatalogEntry Entry(string mntnCd, string locCd, string mtrlCd)
    {
        return new FurnitureDefectCatalogEntry { mntnCd = mntnCd, locCd = locCd, mtrlCd = mtrlCd };
    }

    private static List<Vector3> Square(float size)
    {
        return new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(size, 0f, 0f),
            new Vector3(size, 0f, size),
            new Vector3(0f, 0f, size)
        };
    }

    // FurnitureDefects

    [Test]
    public void Normalized_ReplacesNullFieldsWithEmptyStrings()
    {
        FurnitureDefectCatalogEntry result = FurnitureDefects.Normalized(Entry(null, null, null));

        Assert.AreEqual(string.Empty, result.mntnCd);
        Assert.AreEqual(string.Empty, result.locCd);
        Assert.AreEqual(string.Empty, result.mtrlCd);
    }

    [Test]
    public void Normalized_ReturnsNewInstanceWithSameValues()
    {
        FurnitureDefectCatalogEntry source = Entry("M", "L", "T");

        FurnitureDefectCatalogEntry result = FurnitureDefects.Normalized(source);

        Assert.AreNotSame(source, result);
        Assert.AreEqual("M", result.mntnCd);
        Assert.AreEqual("L", result.locCd);
        Assert.AreEqual("T", result.mtrlCd);
    }

    [Test]
    public void Create_KeepsGivenValuesAndFillsNulls()
    {
        FurnitureDefectCatalogEntry result = FurnitureDefects.Create("M", null, "T");

        Assert.AreEqual("M", result.mntnCd);
        Assert.AreEqual(string.Empty, result.locCd);
        Assert.AreEqual("T", result.mtrlCd);
    }

    [Test]
    public void Clone_CopiesDoNotShareInstances()
    {
        FurnitureDefectCatalogEntry source = Entry("M", "L", "T");

        List<FurnitureDefectCatalogEntry> clone = FurnitureDefects.Clone(new[] { source });
        clone[0].locCd = "changed";

        Assert.AreEqual(1, clone.Count);
        Assert.AreNotSame(source, clone[0]);
        Assert.AreEqual("L", source.locCd);
    }

    [Test]
    public void Clone_SkipsNullEntries()
    {
        List<FurnitureDefectCatalogEntry> clone = FurnitureDefects.Clone(
            new[] { Entry("A", "1", "x"), null, Entry("B", "2", "y") });

        Assert.AreEqual(2, clone.Count);
        Assert.AreEqual("A", clone[0].mntnCd);
        Assert.AreEqual("B", clone[1].mntnCd);
    }

    [Test]
    public void Clone_NullSourceGivesEmptyList()
    {
        List<FurnitureDefectCatalogEntry> clone = FurnitureDefects.Clone(null);

        Assert.IsNotNull(clone);
        Assert.AreEqual(0, clone.Count);
    }

    [Test]
    public void CopyInto_ClearsTargetBeforeCopying()
    {
        List<FurnitureDefectCatalogEntry> target = new List<FurnitureDefectCatalogEntry> { Entry("old", "old", "old") };

        FurnitureDefects.CopyInto(new[] { Entry("new", "L", "T") }, target);

        Assert.AreEqual(1, target.Count);
        Assert.AreEqual("new", target[0].mntnCd);
    }

    [Test]
    public void CopyInto_NullSourceStillClearsTarget()
    {
        List<FurnitureDefectCatalogEntry> target = new List<FurnitureDefectCatalogEntry> { Entry("old", "old", "old") };

        FurnitureDefects.CopyInto(null, target);

        Assert.AreEqual(0, target.Count);
    }

    [Test]
    public void FirstLocationCode_SkipsBlankAndNullEntries()
    {
        string result = FurnitureDefects.FirstLocationCode(new[]
        {
            null,
            Entry("M", null, "T"),
            Entry("M", "   ", "T"),
            Entry("M", "LOC2", "T"),
            Entry("M", "LOC3", "T")
        });

        Assert.AreEqual("LOC2", result);
    }

    [Test]
    public void FirstLocationCode_NullOrNoneFoundGivesEmpty()
    {
        Assert.AreEqual(string.Empty, FurnitureDefects.FirstLocationCode(null));
        Assert.AreEqual(string.Empty, FurnitureDefects.FirstLocationCode(new[] { Entry("M", "", "T") }));
    }

    [Test]
    public void WithRoomCode_ReplacesOnlyMaintenanceCode()
    {
        List<FurnitureDefectCatalogEntry> source = new List<FurnitureDefectCatalogEntry>
        {
            Entry("old", "L1", "T1"),
            null,
            Entry("old2", "L2", "T2")
        };

        List<FurnitureDefectCatalogEntry> result = FurnitureDefects.WithRoomCode(source, "ROOM");

        Assert.AreEqual(2, result.Count);
        Assert.AreEqual("ROOM", result[0].mntnCd);
        Assert.AreEqual("L1", result[0].locCd);
        Assert.AreEqual("T1", result[0].mtrlCd);
        Assert.AreEqual("ROOM", result[1].mntnCd);
        Assert.AreEqual("L2", result[1].locCd);
        Assert.AreEqual("old", source[0].mntnCd);
        Assert.AreNotSame(source[0], result[0]);
    }

    [Test]
    public void ExportMntnCd_PrefersRoomCode()
    {
        Assert.AreEqual("ROOM", FurnitureDefects.ExportMntnCd("ROOM", "STORED"));
    }

    [Test]
    public void ExportMntnCd_BlankRoomFallsBackToStored()
    {
        Assert.AreEqual("STORED", FurnitureDefects.ExportMntnCd(null, "STORED"));
        Assert.AreEqual("STORED", FurnitureDefects.ExportMntnCd("  ", "STORED"));
    }

    [Test]
    public void ExportMntnCd_NothingGivesEmpty()
    {
        Assert.AreEqual(string.Empty, FurnitureDefects.ExportMntnCd(null, null));
    }

    [Test]
    public void MatchesMaterial_RequiresBothCodesOrdinal()
    {
        FurnitureDefectCatalogEntry entry = Entry("M", "Loc", "Mtrl");

        Assert.IsTrue(FurnitureDefects.MatchesMaterial(entry, "Loc", "Mtrl"));
        Assert.IsFalse(FurnitureDefects.MatchesMaterial(entry, "loc", "Mtrl"));
        Assert.IsFalse(FurnitureDefects.MatchesMaterial(entry, "Loc", "Other"));
        Assert.IsFalse(FurnitureDefects.MatchesMaterial(null, "Loc", "Mtrl"));
    }

    [Test]
    public void Toggle_SelectRemovesDuplicatesAndAppendsOneCopy()
    {
        List<FurnitureDefectCatalogEntry> defects = new List<FurnitureDefectCatalogEntry>
        {
            Entry("a", "L", "T"),
            Entry("b", "other", "T"),
            Entry("c", "L", "T")
        };
        FurnitureDefectCatalogEntry entry = Entry("new", "L", "T");

        FurnitureDefects.Toggle(defects, entry, true);

        Assert.AreEqual(2, defects.Count);
        Assert.AreEqual("other", defects[0].locCd);
        Assert.AreEqual("new", defects[1].mntnCd);
        Assert.AreNotSame(entry, defects[1]);
    }

    [Test]
    public void Toggle_DeselectRemovesAllSameLocationAndMaterial()
    {
        List<FurnitureDefectCatalogEntry> defects = new List<FurnitureDefectCatalogEntry>
        {
            Entry("a", "L", "T"),
            Entry("b", "other", "T"),
            Entry("c", "L", "T")
        };

        FurnitureDefects.Toggle(defects, Entry("x", "L", "T"), false);

        Assert.AreEqual(1, defects.Count);
        Assert.AreEqual("other", defects[0].locCd);
    }

    // FurnitureCatalogRules

    [Test]
    public void ResolveScale_PositiveIsKept()
    {
        Assert.That(FurnitureCatalogRules.ResolveScale(2.5f), Is.EqualTo(2.5f).Within(Tolerance));
    }

    [Test]
    public void ResolveScale_ZeroOrNegativeFallsBackToDefault()
    {
        Assert.That(FurnitureCatalogRules.ResolveScale(0f), Is.EqualTo(0.1f).Within(Tolerance));
        Assert.That(FurnitureCatalogRules.ResolveScale(-3f), Is.EqualTo(0.1f).Within(Tolerance));
    }

    [Test]
    public void ResolveExportCode_BlankFallsBackToCatalogCode()
    {
        Assert.AreEqual("CAT", FurnitureCatalogRules.ResolveExportCode(null, "CAT"));
        Assert.AreEqual("CAT", FurnitureCatalogRules.ResolveExportCode("", "CAT"));
        Assert.AreEqual("CAT", FurnitureCatalogRules.ResolveExportCode("   ", "CAT"));
        Assert.AreEqual("EXP", FurnitureCatalogRules.ResolveExportCode("EXP", "CAT"));
    }

    [Test]
    public void ItemKey_UsesFirstNonBlankInPriorityOrder()
    {
        Assert.AreEqual("code", FurnitureCatalogRules.ItemKey("code", "export", "native", "name"));
        Assert.AreEqual("export", FurnitureCatalogRules.ItemKey(" ", "export", "native", "name"));
        Assert.AreEqual("native", FurnitureCatalogRules.ItemKey(null, "", "native", "name"));
        Assert.AreEqual("name", FurnitureCatalogRules.ItemKey(null, null, " ", "name"));
    }

    [Test]
    public void ItemKey_NullFallbackGivesEmpty()
    {
        Assert.AreEqual(string.Empty, FurnitureCatalogRules.ItemKey(null, null, null, null));
    }

    [Test]
    public void MatchesCode_BlankNeverMatches()
    {
        Assert.IsFalse(FurnitureCatalogRules.MatchesCode(null, null));
        Assert.IsFalse(FurnitureCatalogRules.MatchesCode("", ""));
        Assert.IsFalse(FurnitureCatalogRules.MatchesCode("A", " "));
    }

    [Test]
    public void MatchesCode_IsOrdinalAndCaseSensitive()
    {
        Assert.IsTrue(FurnitureCatalogRules.MatchesCode("ABC", "ABC"));
        Assert.IsFalse(FurnitureCatalogRules.MatchesCode("ABC", "abc"));
        Assert.IsFalse(FurnitureCatalogRules.MatchesCode("ABC", "ABD"));
    }

    // FurniturePlacementMath

    [Test]
    public void SnapToGrid_RoundsXAndZButKeepsY()
    {
        Vector3 result = FurniturePlacementMath.SnapToGrid(new Vector3(1.3f, 0.77f, -0.8f), true, 0.5f);

        Assert.That(result.x, Is.EqualTo(1.5f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(0.77f).Within(Tolerance));
        Assert.That(result.z, Is.EqualTo(-1f).Within(Tolerance));
    }

    [Test]
    public void SnapToGrid_OffLeavesPositionUnchanged()
    {
        Vector3 result = FurniturePlacementMath.SnapToGrid(new Vector3(1.3f, 0.77f, -0.8f), false, 0.5f);

        Assert.That(result.x, Is.EqualTo(1.3f).Within(Tolerance));
        Assert.That(result.z, Is.EqualTo(-0.8f).Within(Tolerance));
    }

    [Test]
    public void SnapToGrid_ZeroOrNegativeGridLeavesPositionUnchanged()
    {
        Vector3 zero = FurniturePlacementMath.SnapToGrid(new Vector3(1.3f, 0f, -0.8f), true, 0f);
        Vector3 negative = FurniturePlacementMath.SnapToGrid(new Vector3(1.3f, 0f, -0.8f), true, -0.5f);

        Assert.That(zero.x, Is.EqualTo(1.3f).Within(Tolerance));
        Assert.That(negative.z, Is.EqualTo(-0.8f).Within(Tolerance));
    }

    [Test]
    public void RestOnSurfaceY_RaisesPositionByGapBetweenSurfaceAndBoundsBottom()
    {
        Assert.That(FurniturePlacementMath.RestOnSurfaceY(2f, -0.4f, 2f), Is.EqualTo(4.4f).Within(Tolerance));
        Assert.That(FurniturePlacementMath.RestOnSurfaceY(1f, 1.5f, 0.5f), Is.EqualTo(0f).Within(Tolerance));
    }

    [Test]
    public void PlacementEuler_ReplacesOnlyYaw()
    {
        Vector3 result = FurniturePlacementMath.PlacementEuler(new Vector3(10f, 20f, 30f), 90f);

        Assert.That(result.x, Is.EqualTo(10f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(90f).Within(Tolerance));
        Assert.That(result.z, Is.EqualTo(30f).Within(Tolerance));
    }

    [Test]
    public void OverlapHalfExtents_ShrinksByPaddingAndFloorsAtMinimum()
    {
        Vector3 result = FurniturePlacementMath.OverlapHalfExtents(new Vector3(1f, 0.05f, 0.5f), 0.2f);

        Assert.That(result.x, Is.EqualTo(0.8f).Within(Tolerance));
        Assert.That(result.y, Is.EqualTo(0.01f).Within(Tolerance));
        Assert.That(result.z, Is.EqualTo(0.3f).Within(Tolerance));
    }

    [Test]
    public void IsBetterFloorHit_NoBestAlwaysWins()
    {
        Assert.IsTrue(FurniturePlacementMath.IsBetterFloorHit(false, 5f, 9f, 0f, 0f));
    }

    [Test]
    public void IsBetterFloorHit_LowerWinsHigherLoses()
    {
        Assert.IsTrue(FurniturePlacementMath.IsBetterFloorHit(true, 0.5f, 9f, 1f, 1f));
        Assert.IsFalse(FurniturePlacementMath.IsBetterFloorHit(true, 1.5f, 0.1f, 1f, 1f));
    }

    [Test]
    public void IsBetterFloorHit_SameHeightNearerWins()
    {
        Assert.IsTrue(FurniturePlacementMath.IsBetterFloorHit(true, 1f, 2f, 1f, 3f));
        Assert.IsFalse(FurniturePlacementMath.IsBetterFloorHit(true, 1f, 4f, 1f, 3f));
    }

    [Test]
    public void ShouldRepeatRotation_FollowsPressHoldAndReleaseSequence()
    {
        float next = 0f;

        Assert.IsTrue(FurniturePlacementMath.ShouldRepeatRotation(true, true, 10f, 0.4f, 0.1f, ref next));
        Assert.That(next, Is.EqualTo(10.4f).Within(Tolerance));

        Assert.IsFalse(FurniturePlacementMath.ShouldRepeatRotation(false, true, 10.2f, 0.4f, 0.1f, ref next));
        Assert.That(next, Is.EqualTo(10.4f).Within(Tolerance));

        Assert.IsTrue(FurniturePlacementMath.ShouldRepeatRotation(false, true, 10.5f, 0.4f, 0.1f, ref next));
        Assert.That(next, Is.EqualTo(10.6f).Within(Tolerance));

        Assert.IsFalse(FurniturePlacementMath.ShouldRepeatRotation(false, true, 10.55f, 0.4f, 0.1f, ref next));
        Assert.IsTrue(FurniturePlacementMath.ShouldRepeatRotation(false, true, 10.7f, 0.4f, 0.1f, ref next));
        Assert.That(next, Is.EqualTo(10.8f).Within(Tolerance));

        Assert.IsFalse(FurniturePlacementMath.ShouldRepeatRotation(false, false, 10.9f, 0.4f, 0.1f, ref next));
        Assert.That(next, Is.EqualTo(0f).Within(Tolerance));
    }

    // FurnitureRoomMembership

    [Test]
    public void TryBuildFootprint_AddsOffsetToEveryVertex()
    {
        List<Vector3> results = new List<Vector3> { Vector3.zero };

        bool ok = FurnitureRoomMembership.TryBuildFootprint(Square(4f), new Vector3(1f, 0f, 2f), results);

        Assert.IsTrue(ok);
        Assert.AreEqual(4, results.Count);
        Assert.That(results[0].x, Is.EqualTo(1f).Within(Tolerance));
        Assert.That(results[0].z, Is.EqualTo(2f).Within(Tolerance));
        Assert.That(results[2].x, Is.EqualTo(5f).Within(Tolerance));
        Assert.That(results[2].z, Is.EqualTo(6f).Within(Tolerance));
    }

    [Test]
    public void TryBuildFootprint_ShortListOrNullFailsAndClearsResults()
    {
        List<Vector3> results = new List<Vector3> { Vector3.one };

        bool shortList = FurnitureRoomMembership.TryBuildFootprint(
            new List<Vector3> { Vector3.zero, Vector3.right }, Vector3.zero, results);
        Assert.IsFalse(shortList);
        Assert.AreEqual(0, results.Count);

        results.Add(Vector3.one);
        bool nullList = FurnitureRoomMembership.TryBuildFootprint(null, Vector3.zero, results);
        Assert.IsFalse(nullList);
        Assert.AreEqual(0, results.Count);
    }

    [Test]
    public void ContainsFurniture_BoundsFullyInside()
    {
        Bounds bounds = new Bounds(new Vector3(2f, 0f, 2f), new Vector3(1f, 1f, 1f));

        Assert.IsTrue(FurnitureRoomMembership.ContainsFurniture(Square(4f), bounds, new Vector3(20f, 0f, 20f)));
    }

    [Test]
    public void ContainsFurniture_BoundsOutsideButPivotInside()
    {
        Bounds bounds = new Bounds(new Vector3(4f, 0f, 2f), new Vector3(3f, 1f, 1f));

        Assert.IsTrue(FurnitureRoomMembership.ContainsFurniture(Square(4f), bounds, new Vector3(2f, 0f, 2f)));
    }

    [Test]
    public void ContainsFurniture_NeitherInsideIsFalse()
    {
        Bounds bounds = new Bounds(new Vector3(8f, 0f, 8f), new Vector3(1f, 1f, 1f));

        Assert.IsFalse(FurnitureRoomMembership.ContainsFurniture(Square(4f), bounds, new Vector3(8f, 0f, 8f)));
    }

    // LhDefectCodeModels

    [Test]
    public void ToFurnitureDefectEntry_MapsCodesAndFillsNulls()
    {
        LhDefectMaterialCode code = new LhDefectMaterialCode { mblSpceCd = "S", mblLocCd = "L", mblMtrlCd = null };

        FurnitureDefectCatalogEntry entry = code.ToFurnitureDefectEntry();

        Assert.AreEqual("S", entry.mntnCd);
        Assert.AreEqual("L", entry.locCd);
        Assert.AreEqual(string.Empty, entry.mtrlCd);
    }

    [Test]
    public void GetRoomCodes_GroupsInFirstSeenOrderWithFirstName()
    {
        LhDefectMaterialCodeList list = new LhDefectMaterialCodeList();
        list.mtrlList.Add(new LhDefectMaterialCode { mblSpceCd = "B", mblSpceCdNm = "Bed" });
        list.mtrlList.Add(new LhDefectMaterialCode { mblSpceCd = "A", mblSpceCdNm = "Alpha" });
        list.mtrlList.Add(new LhDefectMaterialCode { mblSpceCd = "B", mblSpceCdNm = "Bed2" });

        IReadOnlyList<LhRoomCodeOption> rooms = list.GetRoomCodes();

        Assert.AreEqual(2, rooms.Count);
        Assert.AreEqual("B", rooms[0].code);
        Assert.AreEqual("Bed", rooms[0].displayName);
        Assert.AreEqual("A", rooms[1].code);
    }

    [Test]
    public void GetRoomCodes_SkipsBlankAndNullEntriesAndNullNames()
    {
        LhDefectMaterialCodeList list = new LhDefectMaterialCodeList();
        list.mtrlList.Add(null);
        list.mtrlList.Add(new LhDefectMaterialCode { mblSpceCd = null, mblSpceCdNm = "x" });
        list.mtrlList.Add(new LhDefectMaterialCode { mblSpceCd = "  ", mblSpceCdNm = "y" });
        list.mtrlList.Add(new LhDefectMaterialCode { mblSpceCd = "C", mblSpceCdNm = null });

        IReadOnlyList<LhRoomCodeOption> rooms = list.GetRoomCodes();

        Assert.AreEqual(1, rooms.Count);
        Assert.AreEqual("C", rooms[0].code);
        Assert.AreEqual(string.Empty, rooms[0].displayName);
    }
}
