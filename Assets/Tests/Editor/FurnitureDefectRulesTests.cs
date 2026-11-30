using System.Collections.Generic;
using NUnit.Framework;

// Pins the furniture defect panel rules shared by the editor and the web version: which server codes an install
// location offers, what a ticked entry stores and where a piece starts before it is placed. The same file also runs
// in core/LH.Core.Tests.
public class FurnitureDefectRulesTests
{
    private static LhDefectMaterialCode Code(string space, string location, string material, string name)
    {
        return new LhDefectMaterialCode
        {
            mblSpceCd = space,
            mblSpceCdNm = "공간" + space,
            mblLocCd = location,
            mblLocCdNm = "위치" + location,
            mblMtrlCd = material,
            mblMtrlCdNm = name,
        };
    }

    private static LhDefectMaterialCodeList Codes()
    {
        return new LhDefectMaterialCodeList
        {
            mtrlList = new List<LhDefectMaterialCode>
            {
                Code("049", "2", "937", "현관키"),
                Code("050", "2", "937", "현관키(다른 공간)"),
                Code("049", "2", "105", ""),
                Code("049", "1", "418", "조명"),
                Code("049", "2", " ", "자재 없음"),
                null,
            },
        };
    }

    [Test]
    public void Options_TakeTheLocationsCodesOncePerMaterial()
    {
        List<LhDefectMaterialCode> wall = FurnitureDefectRules.Options(Codes(), "2");

        Assert.That(wall, Has.Count.EqualTo(2));
        Assert.That(wall[0].mblMtrlCd, Is.EqualTo("937"));
        Assert.That(wall[0].mblSpceCd, Is.EqualTo("049"), "the first of a material wins");
        Assert.That(wall[1].mblMtrlCd, Is.EqualTo("105"));
        Assert.That(FurnitureDefectRules.Options(Codes(), "1"), Has.Count.EqualTo(1));
        Assert.That(FurnitureDefectRules.Options(Codes(), ""), Is.Empty);
        Assert.That(FurnitureDefectRules.Options(null, "2"), Is.Empty);
    }

    [Test]
    public void Label_IsTheMaterialNameOrItsCode()
    {
        List<LhDefectMaterialCode> wall = FurnitureDefectRules.Options(Codes(), "2");

        Assert.That(FurnitureDefectRules.Label(wall[0]), Is.EqualTo("현관키"));
        Assert.That(FurnitureDefectRules.Label(wall[1]), Is.EqualTo("105"));
    }

    [Test]
    public void IsSelected_ComparesLocationAndMaterial()
    {
        var defects = new List<FurnitureDefectCatalogEntry> { FurnitureDefects.Create("999", "2", "937") };

        Assert.That(FurnitureDefectRules.IsSelected(defects, Code("049", "2", "937", "")), Is.True);
        Assert.That(FurnitureDefectRules.IsSelected(defects, Code("049", "1", "937", "")), Is.False);
        Assert.That(FurnitureDefectRules.IsSelected(null, Code("049", "2", "937", "")), Is.False);
    }

    [Test]
    public void EntryFor_FillsABlankLocationAndTakesTheRoomCode()
    {
        FurnitureDefectCatalogEntry pending = FurnitureDefectRules.EntryFor(Code("049", "", "937", ""), "3", null);
        FurnitureDefectCatalogEntry placed = FurnitureDefectRules.EntryFor(Code("049", "2", "937", ""), "2", "12");

        Assert.That(pending.mntnCd, Is.EqualTo("049"));
        Assert.That(pending.locCd, Is.EqualTo("3"));
        Assert.That(pending.mtrlCd, Is.EqualTo("937"));
        Assert.That(placed.mntnCd, Is.EqualTo("12"));
        Assert.That(placed.locCd, Is.EqualTo("2"));
    }

    [Test]
    public void PendingLocation_IsTheFirstDefaultDefectsLocationOrTheFirstOption()
    {
        var floorDefects = new List<FurnitureDefectCatalogEntry> { FurnitureDefects.Create("901", "3", "105") };

        Assert.That(FurnitureDefectRules.PendingLocation(floorDefects), Is.EqualTo("3"));
        Assert.That(FurnitureDefectRules.PendingLocation(new List<FurnitureDefectCatalogEntry>()), Is.EqualTo("2"));
        Assert.That(FurnitureDefectRules.PendingLocation(null), Is.EqualTo("2"));
    }
}
